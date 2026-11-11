"""
LLMExtractionConfig class from models.py
"""
from typing import Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .ExtractionSchema import ExtractionSchema


def _get_llm_config_safe():
    """Get LLM config from typed provider, falling back to flat config if not loaded."""
    try:
        from config import get_config
        return get_config().llm
    except Exception:
        return None


def _get_model():
    cfg = _get_llm_config_safe()
    if cfg and cfg.model_name:
        return cfg.model_name
    from config import config
    return config.get('LLM_MODEL', '')


def _get_temperature():
    cfg = _get_llm_config_safe()
    if cfg is not None:
        return cfg.temperature
    from config import config
    return config.get_float('LLM_TEMPERATURE', 0.0)


def _get_num_predict():
    cfg = _get_llm_config_safe()
    if cfg and cfg.num_predict:
        return cfg.num_predict
    from config import config
    return config.get_int('LLM_NUM_PREDICT', 32768)


def _get_base_url():
    cfg = _get_llm_config_safe()
    if cfg and cfg.llm_url:
        return cfg.llm_url
    from config import config
    return config.get('LLM_URL', '')


class LLMExtractionConfig(BaseScraperModel):
    """LLM extraction configuration"""
    provider: str = "openai"  # crawl4ai provider name for OpenAI-compatible APIs
    model: str = Field(default_factory=_get_model)
    extraction_schema: ExtractionSchema
    instruction: str
    temperature: float = Field(default_factory=_get_temperature)
    max_tokens: int = Field(default_factory=_get_num_predict)
    api_key: Optional[str] = None
    base_url: str = Field(default_factory=_get_base_url)
