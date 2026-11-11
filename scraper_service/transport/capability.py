"""LLM capability flags used by the router for eligibility filtering.

Mirrors the C# ``LlmModelType`` [Flags] enum so that a request tagged with
``LlmCapability.VISION`` only ever lands on a server whose
``LlmServerModelConfig`` exposes vision. Bitmask check — a single server
model config may expose multiple capabilities (e.g. text+vision).
"""

from __future__ import annotations

from enum import IntFlag


class LlmCapability(IntFlag):
    """Capability bits mirrored 1:1 from C# ``LlmModelType``.

    A request carries the single capability it needs; a server's
    ``model_configs`` entry carries a bitmask of everything that model
    supports. The router checks ``required & supported == required``
    during eligibility filtering.
    """

    NONE = 0
    TEXT_GENERATION = 1
    EMBEDDING = 2
    VISION = 4
    TOOL_CALLING = 8

    @classmethod
    def from_string(cls, value: str | None) -> "LlmCapability":
        """Parse a capability string from an HTTP header.

        Accepts ``"TextGeneration"``, ``"text_generation"``, ``"vision"``,
        ``"ToolCalling"``, ``"embedding"``. Unknown values fall back to
        ``TEXT_GENERATION`` — the safest default because every LLM server
        by definition supports text generation.
        """
        if not value:
            return cls.TEXT_GENERATION
        key = value.strip().lower().replace("_", "").replace("-", "")
        mapping = {
            "textgeneration": cls.TEXT_GENERATION,
            "text": cls.TEXT_GENERATION,
            "chat": cls.TEXT_GENERATION,
            "embedding": cls.EMBEDDING,
            "embed": cls.EMBEDDING,
            "vision": cls.VISION,
            "image": cls.VISION,
            "toolcalling": cls.TOOL_CALLING,
            "tools": cls.TOOL_CALLING,
            "tool": cls.TOOL_CALLING,
        }
        return mapping.get(key, cls.TEXT_GENERATION)


__all__ = ["LlmCapability"]
