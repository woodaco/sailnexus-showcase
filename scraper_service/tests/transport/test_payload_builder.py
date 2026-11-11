"""transport.payload_builder pure functions: every is_ollama branch and
every response-shape branch, verified without network.
"""
from __future__ import annotations

import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from transport.payload_builder import (
    build_chat_payload,
    build_embed_payload,
    build_vision_payload,
    is_ollama_server,
    parse_chat_response,
    parse_embed_response,
)
from transport.protocol import (
    ChatRequest,
    EmbedRequest,
    VisionRequest,
)
from transport.token_budget import TokenBudget


def _budget():
    return TokenBudget.derive(context_window=32768, response_tokens=2048, prompt_overhead=100)


def _chat_req(**overrides):
    defaults = dict(
        messages=[{"role": "user", "content": "hi"}],
        model="test-model",
        budget=_budget(),
    )
    defaults.update(overrides)
    return ChatRequest(**defaults)


def test_is_ollama_exact_match():
    assert is_ollama_server("ollama") is True
    assert is_ollama_server("OLLAMA") is True
    assert is_ollama_server("Ollama") is True


def test_is_ollama_strips_whitespace():
    assert is_ollama_server("  ollama  ") is True


def test_is_ollama_rejects_other_types():
    assert is_ollama_server("LlamaServer") is False
    assert is_ollama_server("OpenAICompatible") is False
    assert is_ollama_server("vllm") is False


def test_is_ollama_handles_none_or_empty():
    assert is_ollama_server("") is False
    assert is_ollama_server(None) is False  # type: ignore[arg-type]


def test_chat_payload_ollama_puts_sampling_in_options():
    req = _chat_req(temperature=0.5, top_p=0.9, top_k=20)
    payload = build_chat_payload(req, server_type="ollama",
                                  context_window_size=8192, num_predict=512)
    assert payload["model"] == "test-model"
    assert payload["messages"] == [{"role": "user", "content": "hi"}]
    assert payload["options"]["temperature"] == 0.5
    assert payload["options"]["top_p"] == 0.9
    assert payload["options"]["top_k"] == 20
    assert payload["options"]["num_ctx"] == 8192
    assert payload["options"]["num_predict"] == 512
    assert "think" in payload
    assert payload["think"] is False


def test_chat_payload_ollama_response_format_as_format_json():
    req = _chat_req(response_format={"type": "json_object"})
    payload = build_chat_payload(req, server_type="ollama")
    assert payload["format"] == "json"


def test_chat_payload_ollama_json_mode_legacy_flag():
    req = _chat_req(json_mode=True)
    payload = build_chat_payload(req, server_type="ollama")
    assert payload["format"] == "json"


def test_chat_payload_ollama_enable_thinking_passes_through():
    req = _chat_req(enable_thinking=True)
    payload = build_chat_payload(req, server_type="ollama")
    assert payload["think"] is True


def test_chat_payload_openai_puts_sampling_at_top_level():
    req = _chat_req(temperature=0.7, top_p=0.95, max_tokens=4096)
    payload = build_chat_payload(req, server_type="OpenAICompatible")
    assert payload["temperature"] == 0.7
    assert payload["top_p"] == 0.95
    assert payload["max_tokens"] == 4096
    assert "options" not in payload


def test_chat_payload_openai_response_format_forwarded():
    req = _chat_req(response_format={"type": "json_schema", "schema": {}})
    payload = build_chat_payload(req, server_type="llamaserver")
    assert payload["response_format"] == {"type": "json_schema", "schema": {}}


def test_chat_payload_openai_chat_template_kwargs_always_set():
    req = _chat_req(enable_thinking=False)
    payload = build_chat_payload(req, server_type="llamaserver")
    assert payload["chat_template_kwargs"] == {"enable_thinking": False}


def test_chat_payload_openai_json_mode_fallback():
    req = _chat_req(json_mode=True)
    payload = build_chat_payload(req, server_type="vllm")
    assert payload["response_format"] == {"type": "json_object"}


def test_chat_payload_with_tools_drops_response_format_openai():
    req = _chat_req(response_format={"type": "json_object"})
    payload = build_chat_payload(req, server_type="openai",
                                  tools=[{"name": "search"}])
    assert "response_format" not in payload
    assert payload["tools"] == [{"name": "search"}]
    assert payload["tool_choice"] == "auto"


def test_chat_payload_with_tools_drops_format_json_ollama():
    req = _chat_req(json_mode=True)
    payload = build_chat_payload(req, server_type="ollama",
                                  tools=[{"name": "search"}])
    assert "format" not in payload
    assert payload["tools"] == [{"name": "search"}]


def test_embed_payload_ollama():
    req = EmbedRequest(texts=["hello", "world"], model="bge", budget=_budget())
    payload = build_embed_payload(req, server_type="ollama")
    assert payload == {"model": "bge", "input": ["hello", "world"]}


def test_embed_payload_openai():
    req = EmbedRequest(texts=["a"], model="text-embedding-3", budget=_budget())
    payload = build_embed_payload(req, server_type="openai")
    assert payload == {"model": "text-embedding-3", "input": ["a"]}


def test_parse_embed_openai_shape():
    body = {"data": [{"embedding": [0.1, 0.2, 0.3]},
                      {"embedding": [0.4, 0.5, 0.6]}]}
    vectors = parse_embed_response(body, server_type="openai")
    assert vectors == [[0.1, 0.2, 0.3], [0.4, 0.5, 0.6]]


def test_parse_embed_ollama_batch_shape():
    body = {"embeddings": [[0.1, 0.2], [0.3, 0.4]]}
    vectors = parse_embed_response(body, server_type="ollama")
    assert vectors == [[0.1, 0.2], [0.3, 0.4]]


def test_parse_embed_ollama_single_shape():
    body = {"embedding": [0.7, 0.8, 0.9]}
    vectors = parse_embed_response(body, server_type="ollama")
    assert vectors == [[0.7, 0.8, 0.9]]


def test_parse_embed_empty_body_returns_empty_list():
    assert parse_embed_response({}, server_type="any") == []


def test_parse_embed_coerces_ints_to_floats():
    body = {"data": [{"embedding": [1, 2, 3]}]}
    vectors = parse_embed_response(body, server_type="openai")
    assert vectors == [[1.0, 2.0, 3.0]]
    assert all(isinstance(v, float) for v in vectors[0])


def test_vision_payload_ollama_shape():
    req = VisionRequest(
        image_source="base64blob", model="llava", budget=_budget(),
        operation_type="v", prompt="describe", system_prompt="you are",
        max_tokens=500, temperature=0.1,
    )
    payload = build_vision_payload(req, server_type="ollama")
    assert payload["format"] == "json"
    assert payload["messages"][0]["role"] == "system"
    user_msg = payload["messages"][1]
    assert user_msg["role"] == "user"
    assert user_msg["images"] == ["base64blob"]
    assert user_msg["content"] == "describe"


def test_vision_payload_ollama_strips_data_uri_prefix():
    req = VisionRequest(
        image_source="data:image/png;base64,ABC123", model="llava",
        budget=_budget(), operation_type="v", prompt="p", max_tokens=100,
    )
    payload = build_vision_payload(req, server_type="ollama")
    assert payload["messages"][0]["images"] == ["ABC123"]


def test_vision_payload_openai_content_array():
    req = VisionRequest(
        image_source="https://cdn.example/boat.jpg", model="gpt-4o",
        budget=_budget(), operation_type="v", prompt="describe",
        system_prompt="you are", max_tokens=500,
    )
    payload = build_vision_payload(req, server_type="openai")
    assert payload["response_format"] == {"type": "json_object"}
    user_content = payload["messages"][1]["content"]
    assert isinstance(user_content, list)
    assert user_content[0]["type"] == "text"
    assert user_content[0]["text"] == "describe"
    assert user_content[1]["type"] == "image_url"
    assert user_content[1]["image_url"]["url"] == "https://cdn.example/boat.jpg"


def test_vision_payload_openai_wraps_bare_base64_as_data_uri():
    req = VisionRequest(
        image_source="RAW_BASE64", model="gpt-4o", budget=_budget(),
        operation_type="v", prompt="p", max_tokens=100,
    )
    payload = build_vision_payload(req, server_type="openai")
    url = payload["messages"][0]["content"][1]["image_url"]["url"]
    assert url.startswith("data:image/jpeg;base64,")


def test_parse_chat_openai_shape():
    body = {
        "choices": [{
            "message": {"content": "hello", "tool_calls": None},
            "finish_reason": "stop",
        }],
        "usage": {"prompt_tokens": 10, "completion_tokens": 5},
    }
    resp = parse_chat_response(body, server_type="openai",
                                model="m1", server_url="u")
    assert resp.content == "hello"
    assert resp.prompt_tokens == 10
    assert resp.completion_tokens == 5
    assert resp.finish_reason == "stop"


def test_parse_chat_ollama_newer_message_shape():
    body = {
        "message": {"content": "world"},
        "done": True,
        "prompt_eval_count": 7,
        "eval_count": 3,
    }
    resp = parse_chat_response(body, server_type="ollama",
                                model="m1", server_url="u")
    assert resp.content == "world"
    assert resp.prompt_tokens == 7
    assert resp.completion_tokens == 3


def test_parse_chat_ollama_legacy_response_shape():
    body = {
        "response": "legacy reply",
        "done": True,
        "prompt_eval_count": 12,
        "eval_count": 4,
    }
    resp = parse_chat_response(body, server_type="ollama",
                                model="m1", server_url="u")
    assert resp.content == "legacy reply"


def test_parse_chat_tool_calls_passed_through():
    body = {
        "choices": [{
            "message": {
                "content": "",
                "tool_calls": [{"id": "c1", "function": {"name": "search"}}],
            },
            "finish_reason": "tool_calls",
        }],
    }
    resp = parse_chat_response(body, server_type="openai",
                                model="m1", server_url="u")
    assert resp.tool_calls is not None
    assert len(resp.tool_calls) == 1


def test_parse_chat_empty_body_returns_empty_content():
    resp = parse_chat_response({}, server_type="any", model="m", server_url="u")
    assert resp.content == ""
    assert resp.prompt_tokens == 0
    assert resp.completion_tokens == 0


def test_parse_chat_finish_reason_defaults_to_stop():
    body = {"choices": [{"message": {"content": "x"}}]}
    resp = parse_chat_response(body, server_type="openai",
                                model="m", server_url="u")
    assert resp.finish_reason == "stop"
