"""LLM endpoints orchestrator.

This file used to be a 2342-line monolith. Split into:
    api/llm/prompt_templates.py    - URL safety, request/response models,
                                     system prompts, _chat_simple, validators,
                                     _generate_structured_with_tools, etc.
    api/llm/inference_handler.py   - inference route handlers (generate-text,
                                     extract-data, analyze-boat-condition,
                                     market-prediction, estimate-market-value,
                                     market-context-narrative, negotiation-
                                     strategy, verify-listing-authenticity,
                                     natural-language-search, research-boat,
                                     generate-with-tools, /tools/*).
    api/llm/server_management.py   - /models, /health, /analyze-website,
                                     /fetch-html, /router/*, /load-balancer/*,
                                     /discover-servers.

The public `router` keeps its original import path, so external code
(main.py: `from api.llm_endpoints import router as llm_router`) needs no
changes.
"""
from fastapi import APIRouter

from .llm.inference_handler import router as _inference_router
from .llm.server_management import router as _server_router

router = APIRouter(tags=["LLM"])
router.include_router(_inference_router)
router.include_router(_server_router)

__all__ = ["router"]
