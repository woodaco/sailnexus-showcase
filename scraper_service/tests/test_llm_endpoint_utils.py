"""Tests for LLM endpoint routing utilities."""
import sys
import os

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from integrations.llm_endpoint_utils import get_chat_url, get_chat_urls


class TestGetChatUrl:
    """Tests for get_chat_url helper."""

    def test_ollama_returns_api_chat(self):
        assert get_chat_url("http://192.168.10.5:11434", "Ollama") == "http://192.168.10.5:11434/api/chat"

    def test_ollama_case_insensitive(self):
        assert get_chat_url("http://localhost:11434", "ollama") == "http://localhost:11434/api/chat"

    def test_openai_compatible_returns_v1(self):
        assert get_chat_url("http://localhost:1234", "OpenAICompatible") == "http://localhost:1234/v1/chat/completions"

    def test_lmstudio_returns_v1(self):
        assert get_chat_url("http://localhost:1234", "LMStudio") == "http://localhost:1234/v1/chat/completions"

    def test_default_server_type_returns_v1(self):
        assert get_chat_url("http://localhost:1234", "") == "http://localhost:1234/v1/chat/completions"

    def test_trailing_slash_stripped(self):
        assert get_chat_url("http://localhost:11434/", "Ollama") == "http://localhost:11434/api/chat"

    def test_none_server_type_returns_v1(self):
        assert get_chat_url("http://localhost:1234", None) == "http://localhost:1234/v1/chat/completions"


class TestGetChatUrls:
    """Tests for get_chat_urls fallback list."""

    def test_ollama_tries_api_chat_first(self):
        urls = get_chat_urls("http://localhost:11434", "Ollama")
        assert urls[0] == "http://localhost:11434/api/chat"
        assert urls[1] == "http://localhost:11434/v1/chat/completions"

    def test_openai_tries_v1_first(self):
        urls = get_chat_urls("http://localhost:1234", "OpenAICompatible")
        assert urls[0] == "http://localhost:1234/v1/chat/completions"
        assert urls[1] == "http://localhost:1234/api/chat"

    def test_returns_two_urls(self):
        assert len(get_chat_urls("http://localhost:1234", "Ollama")) == 2
        assert len(get_chat_urls("http://localhost:1234", None)) == 2
