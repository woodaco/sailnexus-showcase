"""Client-side chunking + aggregation for embedding requests.

Embedding models have a hard token ceiling per input (``n_ctx_train`` —
8192 for Nomic v1.5). Any input over that limit gets rejected by the
server with HTTP 500 "input (X tokens) is too large to process". The
router's hard-error classifier (see ``router._is_hard_error``) then
short-circuits the request without pointlessly retrying on every server
in the chain. But the caller still loses the embedding — atlas entries
above the ceiling simply never get indexed.

This middleware fixes that at the source. Before every embed call:

1. Count tokens per input text using the existing ``token_counter``
   (tiktoken-backed, cl100k_base encoding).
2. Any text over ``max_tokens = embedding_context_size - safety_margin``
   gets split into chunks that each fit under the limit. Splitting is
   recursive: paragraphs (``\\n\\n``), then sentences, then fixed-size
   character windows as a last resort.
3. Call the inner transport ONCE with the flattened chunk list so the
   network round-trip count stays at one regardless of how many chunks
   any input produced.
4. Aggregate the chunk vectors back to one vector per original input
   using token-weighted mean pooling — the standard RAG approach.

The middleware sits between ``LoggingMiddleware`` and
``CachingMiddleware`` so logs reflect the caller's original request
(no synthetic per-chunk entries) and cache keys reflect the original
input (one cache hit = one caller input, not N chunks).
"""

from __future__ import annotations

import dataclasses
import logging
import re
from typing import Any, AsyncIterator

from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    LlmTransport,
    StreamChunk,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)
from utils.token_counter import count_tokens

logger = logging.getLogger(__name__)

# Leave a small gap below n_ctx_train for special tokens / BOS / EOS /
# pooling overhead that tiktoken doesn't account for. 64 tokens on an
# 8192 ceiling is <1% — immaterial to retrieval quality and protects
# against off-by-one rejection.
_SAFETY_MARGIN_TOKENS = 64

# Sentence-end heuristic. Kept deliberately simple (no nltk dependency
# in the transport layer) — embedding similarity is robust to rough
# chunk boundaries.
_SENTENCE_SPLIT = re.compile(r"(?<=[.!?])\s+(?=[A-Z])")

# Chars-per-token estimate used by ``_hard_slice``. English averages ~4
# chars per token in cl100k_base; we use 3 (smaller window) so the
# slice is guaranteed to fit under the token limit even on dense text.
_CHARS_PER_TOKEN_CONSERVATIVE = 3

# Floor for the hard-slice character window — prevents pathologically
# small windows when ``max_tokens`` itself is tiny.
_HARD_SLICE_MIN_WINDOW = 256


class EmbeddingPreprocessor:
    """Pre-chunk oversized embedding inputs; aggregate chunk vectors."""

    def __init__(self, inner: LlmTransport, embedding_context_size: int = 8192) -> None:
        self._inner = inner
        self._ctx_size = embedding_context_size
        self._max_tokens = max(128, embedding_context_size - _SAFETY_MARGIN_TOKENS)

    # ── LlmTransport protocol ────────────────────────────────────────

    async def chat(self, req: ChatRequest) -> TransportResponse:
        return await self._inner.chat(req)

    async def chat_stream(self, req: ChatRequest) -> AsyncIterator[StreamChunk]:
        async for chunk in self._inner.chat_stream(req):
            yield chunk

    async def describe_image(self, req: VisionRequest) -> TransportResponse:
        return await self._inner.describe_image(req)

    async def generate_with_tools(self, req: ToolRequest) -> TransportResponse:
        return await self._inner.generate_with_tools(req)

    async def _chat_with_tools(
        self, req: ChatRequest, tools: list[dict[str, Any]]
    ) -> TransportResponse:
        inner_hook = getattr(self._inner, "_chat_with_tools", None)
        if inner_hook is not None:
            return await inner_hook(req, tools)
        return await self._inner.chat(req)

    async def list_models(self) -> list[dict[str, Any]]:
        return await self._inner.list_models()

    async def health_check(self, quick: bool = False) -> bool:
        return await self._inner.health_check(quick=quick)

    async def reload_config(self) -> None:
        await self._inner.reload_config()

    async def embed(self, req: EmbedRequest) -> list[list[float]]:
        # Per-input chunking: remember which original input each chunk
        # came from so we can stitch the chunk vectors back together.
        all_chunks: list[str] = []
        # chunk_ranges[i] = (chunk_start_idx, chunk_count, token_counts) for input i
        chunk_ranges: list[tuple[int, int, list[int]]] = []

        any_split = False
        for text in req.texts:
            toks = count_tokens(text)
            if toks <= self._max_tokens:
                chunk_ranges.append((len(all_chunks), 1, [max(1, toks)]))
                all_chunks.append(text)
                continue

            any_split = True
            pieces = _chunk_text(text, self._max_tokens)
            piece_tokens = [max(1, count_tokens(p)) for p in pieces]
            start = len(all_chunks)
            chunk_ranges.append((start, len(pieces), piece_tokens))
            all_chunks.extend(pieces)
            logger.info(
                "embed: input exceeded %d tokens (%d) — split into %d chunks",
                self._max_tokens, toks, len(pieces),
            )

        if not any_split:
            # Fast path — no chunking needed, inner request unchanged.
            return await self._inner.embed(req)

        # Build a single request with all chunks flattened. Re-use the
        # original request's model/budget/metadata so inner middleware
        # (caching, logging, router) behaves exactly as it would for a
        # raw batched embed.
        chunked_req = dataclasses.replace(req, texts=all_chunks)
        chunk_vectors = await self._inner.embed(chunked_req)

        if len(chunk_vectors) != len(all_chunks):
            # Server returned a different count — something is broken
            # upstream. Fail hard rather than return malformed vectors.
            raise RuntimeError(
                f"embed: chunk-vector count mismatch "
                f"(sent={len(all_chunks)}, got={len(chunk_vectors)})"
            )

        out: list[list[float]] = []
        for start, count, weights in chunk_ranges:
            vecs = chunk_vectors[start:start + count]
            if count == 1:
                out.append(vecs[0])
            else:
                out.append(_weighted_mean_pool(vecs, weights))
        return out


# ── Helpers ──────────────────────────────────────────────────────────


def _chunk_text(text: str, max_tokens: int) -> list[str]:
    """Split ``text`` into pieces that each fit under ``max_tokens``.

    Strategy:
    1. Split by blank-line paragraphs. Merge adjacent paragraphs that
       still fit; drop in a new chunk when adding the next would exceed.
    2. Any paragraph still over the limit is split by sentence.
    3. Any sentence still over the limit gets hard-sliced by character
       window (estimated from tokens via a 4-char-per-token heuristic).
    """
    if count_tokens(text) <= max_tokens:
        return [text]

    chunks: list[str] = []
    current = ""
    current_tokens = 0

    paragraphs = re.split(r"\n\s*\n", text)
    for para in paragraphs:
        para = para.strip()
        if not para:
            continue
        para_tokens = count_tokens(para)
        if para_tokens > max_tokens:
            # Paragraph alone exceeds — flush pending and split this one.
            if current:
                chunks.append(current)
                current, current_tokens = "", 0
            for sub in _split_paragraph(para, max_tokens):
                chunks.append(sub)
            continue

        if current_tokens + para_tokens > max_tokens and current:
            chunks.append(current)
            current, current_tokens = para, para_tokens
        else:
            current = f"{current}\n\n{para}" if current else para
            current_tokens += para_tokens

    if current:
        chunks.append(current)
    return chunks


def _split_paragraph(para: str, max_tokens: int) -> list[str]:
    """Sentence-level split for paragraphs over the limit."""
    sentences = _SENTENCE_SPLIT.split(para)
    out: list[str] = []
    current = ""
    current_tokens = 0
    for sent in sentences:
        sent = sent.strip()
        if not sent:
            continue
        sent_tokens = count_tokens(sent)
        if sent_tokens > max_tokens:
            # Single sentence over the limit — fall back to character slice.
            if current:
                out.append(current)
                current, current_tokens = "", 0
            out.extend(_hard_slice(sent, max_tokens))
            continue

        if current_tokens + sent_tokens > max_tokens and current:
            out.append(current)
            current, current_tokens = sent, sent_tokens
        else:
            current = f"{current} {sent}" if current else sent
            current_tokens += sent_tokens

    if current:
        out.append(current)
    return out


def _hard_slice(text: str, max_tokens: int) -> list[str]:
    """Last-resort fixed-window slice for pathologically long sentences."""
    # ~4 chars per token for English; err small so we never exceed limit.
    window = max(_HARD_SLICE_MIN_WINDOW, max_tokens * _CHARS_PER_TOKEN_CONSERVATIVE)
    return [text[i:i + window] for i in range(0, len(text), window)]


def _weighted_mean_pool(vectors: list[list[float]], weights: list[int]) -> list[float]:
    """Token-weighted mean pool of chunk vectors.

    Mean pooling preserves the "center of mass" of the embedding
    distribution. Weighting by token count prevents a 100-token tail
    chunk from counting the same as a 4000-token head chunk.
    """
    if not vectors:
        return []
    dim = len(vectors[0])
    total_weight = float(sum(weights)) or 1.0
    out = [0.0] * dim
    for vec, w in zip(vectors, weights):
        scale = w / total_weight
        for i in range(dim):
            out[i] += vec[i] * scale
    return out
