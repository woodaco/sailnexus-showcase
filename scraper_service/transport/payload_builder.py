"""Single canonical place for LLM HTTP payload construction.

Before Phase 3c, the ``is_ollama = server_type.lower() == "ollama"`` branch
lived in four different places inside ``llm_client.py`` plus a duplicate
inside ``api/vision_endpoints.py``. Each copy had slightly different rules
for where ``temperature`` lived, how ``json_mode`` was encoded, and whether
``response_format`` was forwarded. That was a bug farm.

Phase 3c extracts every payload-building concern into pure functions that
live here. ``llm_client`` and ``vision_endpoints`` both delegate to these
functions; they do not roll their own payloads anymore.

The module has exactly one ``is_ollama`` branch per payload type — chat,
embed, vision, and tool — and no shared mutable state. Any future
provider quirks are added as new branches here, not scattered back into
the call sites.
"""

from __future__ import annotations

from typing import Any, Optional

from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    ToolRequest,
    TransportResponse,
    VisionRequest,
)


OLLAMA_SERVER_TYPE = "ollama"


def is_ollama_server(server_type: str) -> bool:
    """The one canonical Ollama detection check.

    Every ``is_ollama`` question in the scraper eventually routes through
    here. If the check needs to be expanded (e.g., to accept ``"Ollama"``
    with trailing whitespace), it's a single-line edit in one file.
    """
    return (server_type or "").strip().lower() == OLLAMA_SERVER_TYPE


# Chat payloads (text completion, optionally with tools)


def build_chat_payload(
    req: ChatRequest,
    server_type: str,
    context_window_size: Optional[int] = None,
    num_predict: Optional[int] = None,
    tools: Optional[list[dict[str, Any]]] = None,
    tool_choice: Optional[str] = None,
) -> dict[str, Any]:
    """Build the HTTP POST body for a chat completion.

    ``req.temperature``, ``req.top_p``, ``req.top_k``, ``req.max_tokens``,
    ``req.stop`` and ``req.response_format`` are threaded through as-is.
    For Ollama, sampling params land inside an ``options`` sub-dict along
    with ``num_ctx`` and ``num_predict``. For OpenAI-compatible servers
    they sit at the top level.

    ``tools`` and ``tool_choice`` are optional because plain chat requests
    don't set them; the tool-calling loop in ``tool_loop.py`` builds the
    same payload with tools included.

    ``response_format`` / ``json_mode`` are intentionally suppressed when
    ``tools`` is non-empty. Most providers reject that combination.
    """
    payload: dict[str, Any] = {
        "model": req.model,
        "messages": req.messages,
        "stream": req.stream,
    }

    if tools:
        payload["tools"] = tools
        payload["tool_choice"] = tool_choice or "auto"

    if is_ollama_server(server_type):
        options: dict[str, Any] = {}
        if req.temperature is not None:
            options["temperature"] = req.temperature
        if req.top_k is not None:
            options["top_k"] = req.top_k
        if req.top_p is not None:
            options["top_p"] = req.top_p
        effective_num_predict = req.max_tokens if req.max_tokens is not None else num_predict
        if effective_num_predict is not None and effective_num_predict > 0:
            options["num_predict"] = effective_num_predict
        if context_window_size is not None and context_window_size > 0:
            options["num_ctx"] = context_window_size
        if req.stop:
            options["stop"] = list(req.stop)
        if options:
            payload["options"] = options
        # Ollama: either an explicit response_format or legacy json_mode
        # lands on the permissive `format: json` flag. Skip when tools are
        # active — Ollama rejects `format: json` combined with tool calling.
        if not tools and (req.response_format is not None or req.json_mode):
            payload["format"] = "json"
        # Ollama 0.3+ accepts a top-level ``think`` flag that the
        # Qwen3 / DeepSeek-R1 / QwQ chat templates honor by suppressing
        # the ``<think>…</think>`` reasoning block entirely. Always send
        # it so extraction / tool-calling responses are deterministic
        # and never arrive with truncated reasoning inline.
        payload["think"] = bool(req.enable_thinking)
    else:
        # OpenAI-compatible servers: params sit at the top level.
        if req.temperature is not None:
            payload["temperature"] = req.temperature
        if req.top_p is not None:
            payload["top_p"] = req.top_p
        if req.top_k is not None:
            payload["top_k"] = req.top_k
        effective_max_tokens = req.max_tokens if req.max_tokens is not None else num_predict
        if effective_max_tokens is not None and effective_max_tokens > 0:
            payload["max_tokens"] = effective_max_tokens
        if req.stop:
            payload["stop"] = list(req.stop)
        # Skip response_format when tools are active — vLLM, LM Studio, and
        # llama-server all reject the combination.
        if not tools:
            if req.response_format is not None:
                # Explicit response_format wins — this is the stricter path
                # used for grammar-constrained JSON Schema output.
                payload["response_format"] = req.response_format
            elif req.json_mode:
                payload["response_format"] = {"type": "json_object"}
        # llama-server / vLLM / LM Studio pass ``chat_template_kwargs``
        # straight to the jinja chat template. Qwen3's template reads
        # ``enable_thinking`` and suppresses the inline ``<think>…</think>``
        # block when False. Providers that don't recognize the key ignore
        # it silently (unknown kwargs are tolerated).
        payload["chat_template_kwargs"] = {"enable_thinking": bool(req.enable_thinking)}

    return payload


def build_tool_payload(
    req: ToolRequest,
    server_type: str,
    context_window_size: Optional[int] = None,
    num_predict: Optional[int] = None,
) -> dict[str, Any]:
    """Build the HTTP POST body for a single tool-calling iteration.

    This is a thin wrapper that translates ``ToolRequest`` into a
    ``ChatRequest`` and delegates to ``build_chat_payload`` with the tools
    slot populated. The loop itself (iteration cap, tool execution,
    result injection) lives in ``transport/tool_loop.py``.
    """
    chat_req = ChatRequest(
        messages=req.messages,
        model=req.model,
        budget=req.budget,
        temperature=req.temperature,
        operation_type=req.operation_type,
        stream=False,
        enable_thinking=req.enable_thinking,
    )
    return build_chat_payload(
        chat_req,
        server_type=server_type,
        context_window_size=context_window_size,
        num_predict=num_predict,
        tools=req.tools,
        tool_choice="auto",
    )


# Embedding payloads


def build_embed_payload(req: EmbedRequest, server_type: str) -> dict[str, Any]:
    """Build the HTTP POST body for an embedding request.

    Ollama uses ``{model, prompt}`` (or ``input`` on newer versions);
    OpenAI-compatible servers use ``{model, input}`` where ``input`` is a
    string or an array of strings.

    Ollama (recent versions) also accepts the ``input`` field and returns
    the OpenAI-shaped ``data`` array, so the payload is identical for
    both server types. ``server_type`` is kept on the signature for
    parity with the other ``build_*_payload`` helpers and to allow
    future provider-specific divergence without churning every call site.
    """
    del server_type  # Reserved for future provider-specific shapes.
    return {"model": req.model, "input": req.texts}


def parse_embed_response(body: dict[str, Any], server_type: str) -> list[list[float]]:
    """Extract the list-of-vectors from an embedding response body.

    OpenAI-compatible: ``{"data": [{"embedding": [...]},...]}``
    Ollama: ``{"embeddings": [[...],...]}`` or single
    ``{"embedding": [...]}``.
    """
    # Try the OpenAI shape first — Ollama recent versions also return it.
    data_list = body.get("data")
    if isinstance(data_list, list):
        vectors: list[list[float]] = []
        for entry in data_list:
            if isinstance(entry, dict):
                emb = entry.get("embedding")
                if isinstance(emb, list):
                    vectors.append([float(x) for x in emb])
        if vectors:
            return vectors

    # Ollama batch shape
    embeddings = body.get("embeddings")
    if isinstance(embeddings, list) and embeddings and isinstance(embeddings[0], list):
        return [[float(x) for x in row] for row in embeddings]

    # Ollama single-embed shape
    single = body.get("embedding")
    if isinstance(single, list):
        return [[float(x) for x in single]]

    return []


# Vision payloads


def build_vision_payload(req: VisionRequest, server_type: str) -> dict[str, Any]:
    """Build the HTTP POST body for a single vision/image-analysis call.

    Ollama format: ``images: [base64]`` on the user message plus
    ``format: json`` at the top level.

    OpenAI-compatible format: content array with an ``image_url`` entry
    and ``response_format: {"type": "json_object"}`` for structured output.

    ``req.image_source`` may already be a ``data:image/jpeg;base64,...``
    URI, a bare base64 string, or an http(s) URL. For Ollama we extract
    just the base64 payload; for OpenAI-compatible servers we forward
    whatever form produces a valid ``image_url``.
    """
    system_prompt = req.system_prompt or ""
    messages: list[dict[str, Any]] = []
    if system_prompt:
        messages.append({"role": "system", "content": system_prompt})

    if is_ollama_server(server_type):
        # Ollama: the user message carries both the text prompt AND a
        # flat list of base64-encoded images.
        image_b64 = _strip_data_uri_prefix(req.image_source)
        messages.append({
            "role": "user",
            "content": req.prompt,
            "images": [image_b64],
        })
        return {
            "model": req.model,
            "messages": messages,
            "stream": False,
            "format": "json",
            "temperature": req.temperature,
            "max_tokens": req.max_tokens,
            "think": bool(req.enable_thinking),
        }

    # OpenAI-compatible (LM Studio, vLLM, llama-server multimodal):
    # content is an array mixing text and image_url objects.
    image_url = req.image_source
    if not image_url.startswith(("http://", "https://", "data:")):
        # Assume raw base64 — wrap as a data URI so the server accepts it.
        image_url = f"data:image/jpeg;base64,{image_url}"

    messages.append({
        "role": "user",
        "content": [
            {"type": "text", "text": req.prompt},
            {
                "type": "image_url",
                "image_url": {"url": image_url},
            },
        ],
    })
    return {
        "model": req.model,
        "messages": messages,
        "stream": False,
        "response_format": {"type": "json_object"},
        "temperature": req.temperature,
        "max_tokens": req.max_tokens,
        "chat_template_kwargs": {"enable_thinking": bool(req.enable_thinking)},
    }


def _strip_data_uri_prefix(image_source: str) -> str:
    """Return just the base64 payload from a value that might be a data URI."""
    if image_source.startswith("data:"):
        comma = image_source.find(",")
        if comma != -1:
            return image_source[comma + 1:]
    return image_source


# Response parsing (chat)


def parse_chat_response(
    body: dict[str, Any],
    server_type: str,
    model: str,
    server_url: str,
) -> TransportResponse:
    """Extract a ``TransportResponse`` from a chat completion response body.

    Handles the three shapes the scraper has seen in the wild:

    1. OpenAI: ``{choices: [{message: {content, tool_calls}, finish_reason}]}``
    2. Ollama newer: ``{message: {content, tool_calls}, done}``
    3. Ollama legacy: ``{response: "...", done}``
    """
    content = ""
    finish_reason = "stop"
    tool_calls: Optional[list[dict[str, Any]]] = None
    prompt_tokens = 0
    completion_tokens = 0

    choices = body.get("choices")
    if isinstance(choices, list) and choices:
        first = choices[0] or {}
        message = first.get("message") or {}
        content = message.get("content") or ""
        raw_tool_calls = message.get("tool_calls")
        if isinstance(raw_tool_calls, list) and raw_tool_calls:
            tool_calls = raw_tool_calls
        finish_reason = first.get("finish_reason") or "stop"
        usage = body.get("usage") or {}
        prompt_tokens = int(usage.get("prompt_tokens") or 0)
        completion_tokens = int(usage.get("completion_tokens") or 0)
    elif isinstance(body.get("message"), dict):
        message = body["message"]
        content = message.get("content") or ""
        raw_tool_calls = message.get("tool_calls")
        if isinstance(raw_tool_calls, list) and raw_tool_calls:
            tool_calls = raw_tool_calls
        finish_reason = "stop" if body.get("done", True) else "length"
        prompt_tokens = int(body.get("prompt_eval_count") or 0)
        completion_tokens = int(body.get("eval_count") or 0)
    elif isinstance(body.get("response"), str):
        content = body["response"]
        finish_reason = "stop" if body.get("done", True) else "length"
        prompt_tokens = int(body.get("prompt_eval_count") or 0)
        completion_tokens = int(body.get("eval_count") or 0)

    return TransportResponse(
        content=content,
        model=model,
        server_url=server_url,
        prompt_tokens=prompt_tokens,
        completion_tokens=completion_tokens,
        finish_reason=finish_reason,
        tool_calls=tool_calls,
        raw=body,
    )


__all__ = [
    "OLLAMA_SERVER_TYPE",
    "is_ollama_server",
    "build_chat_payload",
    "build_tool_payload",
    "build_embed_payload",
    "parse_embed_response",
    "build_vision_payload",
    "parse_chat_response",
]
