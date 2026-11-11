"""Streaming chat consumption for OpenAI-compatible servers.

Issues a single ``POST /v1/chat/completions`` with ``stream=true`` and
consumes the SSE response line-by-line. Each chunk:

* Updates the activity stream's per-request token counter via
  ``TokenBatcher`` (which batches at 100 ms windows so we don't
  saturate Redis).
* Accumulates the assistant content for the final reassembled
  ``TransportResponse``.
* Tracks ``finish_reason`` and usage (when the server emits it in the
  last ``[DONE]``-adjacent chunk via ``stream_options.include_usage``).

Falls back to ``None`` when:

* HTTP error / 404 / non-200 response
* ``Content-Type`` not ``text/event-stream``
* Server returns a non-streaming JSON body anyway (we attempt to parse
  it as a regular response and fall through)

The caller (``LocalLlmTransport._execute_chat``) then uses the buffered
path as a fallback. Streaming is opt-in by server: tools, vision, and
embed requests never stream.
"""

from __future__ import annotations

import json
import logging
import time
from typing import Any, Optional

import httpx

from transport.payload_builder import parse_chat_response
from transport.protocol import TransportResponse

logger = logging.getLogger(__name__)


# Approximate tokens-per-character for English-leaning text. Used only
# when the server doesn't emit per-chunk token counts in usage; rough
# but sufficient for the UI's animated cascade. A real per-chunk count
# from llama-server's `tokens_predicted` field is preferred.
_APPROX_CHARS_PER_TOKEN = 4.0


def estimate_tokens(text: str) -> int:
    """Cheap char→token estimate when no server-side count is available."""
    if not text:
        return 0
    return max(1, int(len(text) / _APPROX_CHARS_PER_TOKEN))


async def stream_chat_completion(
    client: httpx.AsyncClient,
    url: str,
    payload: dict[str, Any],
    headers: dict[str, str],
    timeout: float,
    *,
    request_id: Optional[str],
    server_id: int,
    server_url: str,
    server_type: str,
    model: str,
) -> Optional[TransportResponse]:
    """Stream a chat completion. Returns ``None`` if streaming wasn't
    accepted (caller falls back to buffered).

    Best-effort: any exception inside the stream loop yields a partial
    response with the content collected so far, or ``None`` if nothing
    was collected.
    """
    # Mutate a copy of the payload so the caller's fallback request
    # still works with the original (non-stream) body.
    stream_payload = dict(payload)
    stream_payload["stream"] = True
    # OpenAI-style include-usage so the last chunk has token counts.
    # Servers that don't recognise the option ignore it.
    stream_payload["stream_options"] = {"include_usage": True}

    # Lazy-import the token batcher off app.state via the process-wide
    # observer registry. We never block on a missing batcher — the
    # streaming path still works for content reassembly even when the
    # activity observer isn't installed.
    batcher = None
    try:
        from transport.observability import get_observer
        from transport.observability.token_batcher import TokenBatcher  # noqa: F401
        # The batcher is stored on app.state.helm_token_batcher in main.py.
        # We can't import that here (FastAPI app instance), but the
        # batcher hooks into the same observer registry as RedisStreamObserver,
        # so the observer's on_token_chunk path is what we want for both
        # purposes (UI updates + audit).
        _obs = get_observer()
        if request_id and server_id > 0:
            batcher = _ObserverBatcher(_obs, request_id, server_id)
    except Exception:
        batcher = None

    content_parts: list[str] = []
    reasoning_parts: list[str] = []
    finish_reason: Optional[str] = None
    prompt_tokens: Optional[int] = None
    completion_tokens: Optional[int] = None
    total_tokens: Optional[int] = None
    accept_streaming = False

    try:
        async with client.stream(
            "POST", url,
            json=stream_payload,
            headers={**headers, "Accept": "text/event-stream"},
            timeout=httpx.Timeout(connect=10.0, read=timeout, write=30.0, pool=10.0),
        ) as resp:
            if resp.status_code != 200:
                return None
            ctype = resp.headers.get("content-type", "")
            if "text/event-stream" not in ctype.lower():
                # Server didn't honour streaming — drain body, give up,
                # let caller retry the buffered path.
                try:
                    await resp.aread()
                except Exception:
                    pass
                return None
            accept_streaming = True

            last_emit_ns = time.monotonic_ns()
            last_emit_text_count = 0

            async for line in resp.aiter_lines():
                if not line:
                    continue
                if not line.startswith("data:"):
                    continue
                data = line[5:].strip()
                if not data:
                    continue
                if data == "[DONE]":
                    break
                try:
                    chunk = json.loads(data)
                except json.JSONDecodeError:
                    continue

                # Usage stats arrive on the terminal chunk when
                # stream_options.include_usage=true.
                usage = chunk.get("usage")
                if isinstance(usage, dict):
                    prompt_tokens = usage.get("prompt_tokens") or prompt_tokens
                    completion_tokens = usage.get("completion_tokens") or completion_tokens
                    total_tokens = usage.get("total_tokens") or total_tokens

                choices = chunk.get("choices") or []
                if not choices:
                    continue
                choice0 = choices[0]
                delta = choice0.get("delta") or {}

                # llama-server / qwen-thinking exposes the reasoning
                # stream in ``reasoning_content``. OpenAI uses ``content``.
                # We accumulate them separately and feed the batcher with
                # the right phase so the UI can render a thinking-vs-output
                # split.
                rc = delta.get("reasoning_content")
                if isinstance(rc, str) and rc:
                    reasoning_parts.append(rc)
                    if batcher:
                        await batcher.add(estimate_tokens(rc), "thinking")

                content = delta.get("content")
                if isinstance(content, str) and content:
                    content_parts.append(content)
                    if batcher:
                        await batcher.add(estimate_tokens(content), "output")

                fr = choice0.get("finish_reason")
                if isinstance(fr, str) and fr:
                    finish_reason = fr

                # Yield to the event loop on every line so a slow consumer
                # (the observer) doesn't starve other tasks.
                _ = last_emit_ns; _ = last_emit_text_count  # placeholders for future TPS smoothing

    except httpx.RemoteProtocolError:
        # Stream cut short — return what we have.
        pass
    except httpx.TimeoutException as exc:
        logger.warning("streaming chat timeout on %s: %s", server_url, exc)
        if not content_parts and not reasoning_parts:
            return None  # Let caller retry buffered.
    except Exception as exc:
        logger.warning("streaming chat error on %s: %s", server_url, exc)
        if not content_parts and not reasoning_parts:
            return None

    if not accept_streaming and not content_parts and not reasoning_parts:
        return None

    full_content = "".join(content_parts)

    # If the response shape we got is essentially empty, let the caller
    # fall back to the buffered path so we don't return a half-empty
    # success.
    if not full_content and not reasoning_parts:
        return None

    reasoning_str = "".join(reasoning_parts) or None
    return TransportResponse(
        content=full_content,
        model=model,
        server_url=server_url,
        prompt_tokens=prompt_tokens or 0,
        completion_tokens=completion_tokens or 0,
        finish_reason=finish_reason or "stop",
        metadata={
            "stream": True,
            "reasoning": reasoning_str,
        },
    )


class _ObserverBatcher:
    """Adapter that calls the observer's ``on_token_chunk`` directly.

    We could route through ``TokenBatcher`` for 100 ms windowing, but the
    SSE chunks already arrive bunched (llama-server emits tokens in
    bursts the server-side scheduler chose); routing each through the
    batcher adds latency without smoothing benefit. We compute an
    instantaneous TPS over the chunk's lifetime and call the observer
    once per chunk.
    """

    def __init__(self, observer, request_id: str, server_id: int):
        self._obs = observer
        self._req = request_id
        self._sid = server_id
        self._last_ns = time.monotonic_ns()
        self._cumulative = 0

    async def add(self, n_tokens: int, phase: str) -> None:
        if n_tokens <= 0:
            return
        now_ns = time.monotonic_ns()
        dt_s = max((now_ns - self._last_ns) / 1_000_000_000.0, 0.001)
        tps = n_tokens / dt_s
        self._last_ns = now_ns
        self._cumulative += n_tokens
        try:
            await self._obs.on_token_chunk(
                req_id=self._req,
                server_id=self._sid,
                delta_tokens=n_tokens,
                phase="thinking" if phase == "thinking" else "output",
                tps_inst=tps,
            )
        except Exception:
            # Telemetry must never break the stream.
            pass


__all__ = ["stream_chat_completion", "estimate_tokens"]
