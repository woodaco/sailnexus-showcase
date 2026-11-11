"""Prompt assembler — renders DB ``PromptTemplate`` rows into chat messages.

Replaces:

- ``scraper_service/extraction/prompt_builder.py`` (~600 lines) — the
 hardcoded prompt strings, schema text builders, and field-list
 formatters that pinned every prompt edit to a Python deploy.
- ``scraper_service/extraction/llm_processor.py:401-414`` — the
 ``_build_intelligent_prompt`` and ``_build_schema_text`` helpers that
 reached straight into Python constants.

Templates are now rendered via straight ``str.replace()`` substitution of
``{{placeholder}}`` markers — no Jinja2 dependency. The supported markers
are ``{{content}}``, ``{{url}}``, ``{{field_list}}``, ``{{schema_text}}``,
and ``{{learned_rules}}``. Any marker not present in the template is
silently ignored, and any extra markers in the template that we don't
recognize are passed through verbatim (so seed data can introduce new
markers without breaking the renderer — the missed substitution will be
visible to the LLM and easy to spot).
"""

from __future__ import annotations

import json
from typing import Optional

import structlog

logger = structlog.get_logger(__name__)
from config import get_config
from config.schema import (
    ExtractionTemplateSchema,
    FieldSchemaSchema,
    PromptTemplateSchema,
)
from utils.token_counter import count_tokens


class PromptAssemblyError(RuntimeError):
 """Raised when the prompt template can't be resolved or rendered."""


class PromptAssembler:
    """Render an ``ExtractionTemplate``'s prompt into chat messages.

    The class is stateless. Instantiate once at startup and call
    :meth:`build_messages` per extraction.
    """

    def build_messages(
        self,
        template: ExtractionTemplateSchema,
        content: str,
        url: str,
        learned_rules: Optional[list[dict]] = None,
    ) -> tuple[list[dict], int]:
        """Render the prompt template and return chat messages + overhead.

        Args:
        template: The active extraction template (already resolved by
        ``TemplateLoader``).
        content: The (already-cleaned, already-truncated) page content.
        url: The source URL — exposed via the ``{{url}}`` placeholder so
        prompts can reference the origin if they want.
        learned_rules: Optional list of learned-rule dicts the prompt
        template can reference via ``{{learned_rules}}``.

        Returns:
        ``(messages, prompt_overhead_tokens)`` where ``messages`` is the
        OpenAI-format chat list and ``prompt_overhead_tokens`` is the
        measured token count of the rendered system + user prompts
        *excluding* the content body itself. The transport layer can use
        this number to refine its budget on subsequent calls.
        """
        prompt_template = self._resolve_prompt_template(template)
        field_list = self.build_field_list(template)
        schema_text = self.build_schema_text(template)
        learned_rules_text = self._format_learned_rules(learned_rules)

        system_prompt = self._render(
            prompt_template.system_prompt,
            content=content,
            url=url,
            field_list=field_list,
            schema_text=schema_text,
            learned_rules=learned_rules_text,
        )
        user_prompt = self._render(
            prompt_template.user_prompt_template,
            content=content,
            url=url,
            field_list=field_list,
            schema_text=schema_text,
            learned_rules=learned_rules_text,
        )

        # Compute the overhead by re-rendering with empty content and counting
        # the tokens. This is the same number that ``measure_overhead`` would
        # produce; we recompute here so the caller doesn't have to keep state.
        overhead_tokens = self._compute_overhead(
            prompt_template=prompt_template,
            field_list=field_list,
            schema_text=schema_text,
            learned_rules_text=learned_rules_text,
            url=url,
        )

        messages = [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_prompt},
        ]
        return messages, overhead_tokens

    def build_field_list(self, template: ExtractionTemplateSchema) -> str:
        """Render the field schemas as a markdown bullet list.

        Each line is one of:

        - ``- "field_name" (type, required): description``
        - ``- "field_name" (enum, required): MUST be exactly one of: A, B, C``

        For enum fields the canonical values come from the ``EnumMappingGroup``
        referenced by ``FieldSchema.enum_mapping_group_id``. Required fields
        are marked so the LLM knows which ones it must produce.
        """
        if not template.field_schemas:
            return "(no fields defined)"

        lines: list[str] = []
        ordered_fields = sorted(
            template.field_schemas, key=lambda f: (f.display_order, f.field_name)
        )
        for field in ordered_fields:
            lines.append(self._format_field_bullet(field))
        return "\n".join(lines)

    def build_schema_text(self, template: ExtractionTemplateSchema) -> str:
        """Build the JSON output schema text the LLM should follow.

        If the ``PromptTemplate`` row already carries a non-empty
        ``schema_text`` column, that authored text wins (it's the operator's
        explicit override). Otherwise we synthesize a JSON-shaped block from
        the field schemas: every field becomes a key with its data type and
        a one-line comment indicating whether it's required.
        """
        prompt_template = self._resolve_prompt_template(template)
        if prompt_template.schema_text:
            return prompt_template.schema_text

        lines: list[str] = ["{"]
        ordered_fields = sorted(
            template.field_schemas, key=lambda f: (f.display_order, f.field_name)
        )
        for i, field in enumerate(ordered_fields):
            placeholder = self._json_placeholder_for(field)
            comma = "," if i < len(ordered_fields) - 1 else ""
            required_note = " // required" if field.required else ""
            lines.append(f'  "{field.field_name}": {placeholder}{comma}{required_note}')
        lines.append("}")
        return "\n".join(lines)

    def measure_overhead(self, template: ExtractionTemplateSchema) -> int:
        """Compute the prompt overhead with empty content.

        Used at startup to populate ``PromptTemplate.MeasuredOverheadTokens``
        so the ``TokenBudget`` derive() call can size the content slot
        accurately.
        """
        prompt_template = self._resolve_prompt_template(template)
        field_list = self.build_field_list(template)
        schema_text = self.build_schema_text(template)
        return self._compute_overhead(
            prompt_template=prompt_template,
            field_list=field_list,
            schema_text=schema_text,
            learned_rules_text="",
            url="",
        )

    # ── private ─────────────────────────────────────────────────────

    @staticmethod
    def _resolve_prompt_template(
        template: ExtractionTemplateSchema,
    ) -> PromptTemplateSchema:
        cfg = get_config()
        prompt_template = cfg.extraction.get_prompt_template(template.prompt_template_id)
        if prompt_template is None:
            raise PromptAssemblyError(
                f"ExtractionTemplate {template.key!r} (id={template.id}) references "
                f"prompt_template_id={template.prompt_template_id} which has no "
                "matching PromptTemplate row."
            )
        if not prompt_template.is_active:
            raise PromptAssemblyError(
                f"PromptTemplate id={prompt_template.id} ({prompt_template.name!r}) "
                f"is referenced by ExtractionTemplate {template.key!r} but is marked "
                "inactive."
            )
        return prompt_template

    @staticmethod
    def _render(
        text: str,
        *,
        content: str,
        url: str,
        field_list: str,
        schema_text: str,
        learned_rules: str,
    ) -> str:
        """Substitute the supported placeholders. Pure string ops, no Jinja."""
        if not text:
            return text
        return (
            text.replace("{{content}}", content)
            .replace("{{url}}", url)
            .replace("{{field_list}}", field_list)
            .replace("{{schema_text}}", schema_text)
            .replace("{{learned_rules}}", learned_rules)
        )

    @staticmethod
    def _compute_overhead(
        *,
        prompt_template: PromptTemplateSchema,
        field_list: str,
        schema_text: str,
        learned_rules_text: str,
        url: str,
    ) -> int:
        """Render with empty content and tally tokens for system + user."""
        rendered_system = PromptAssembler._render(
            prompt_template.system_prompt,
            content="",
            url=url,
            field_list=field_list,
            schema_text=schema_text,
            learned_rules=learned_rules_text,
        )
        rendered_user = PromptAssembler._render(
            prompt_template.user_prompt_template,
            content="",
            url=url,
            field_list=field_list,
            schema_text=schema_text,
            learned_rules=learned_rules_text,
        )
        return count_tokens(rendered_system) + count_tokens(rendered_user)

    @staticmethod
    def _format_field_bullet(field: FieldSchemaSchema) -> str:
        required_marker = "required" if field.required else "optional"
        description = field.description or ""

        if field.enum_mapping_group_id is not None:
            canonical_values = PromptAssembler._lookup_canonical_values(
                field.enum_mapping_group_id
            )
            if canonical_values:
                joined = ", ".join(canonical_values)
                base = (
                    f'- "{field.field_name}" (enum, {required_marker}): MUST be '
                    f"exactly one of: {joined}"
                )
                if description:
                    base += f". {description}"
                return base

        base = f'- "{field.field_name}" ({field.data_type}, {required_marker})'
        if description:
            base += f": {description}"
        return base

    @staticmethod
    def _lookup_canonical_values(group_id: int) -> list[str]:
        cfg = get_config()
        group = cfg.extraction.get_enum_group(group_id)
        if group is None or not group.canonical_values_json:
            return []
        try:
            parsed = json.loads(group.canonical_values_json)
        except json.JSONDecodeError as exc:
            logger.warning(
                "PromptAssembler: enum group canonical_values_json is not valid JSON",
                group_id=group_id,
                error=str(exc),
            )
            return []
        if not isinstance(parsed, list):
            logger.warning(
                "PromptAssembler: enum group canonical_values_json must be a JSON array",
                group_id=group_id,
            )
            return []
        return [str(v) for v in parsed]

    @staticmethod
    def _json_placeholder_for(field: FieldSchemaSchema) -> str:
        """Pick a JSON placeholder shape based on the data type."""
        data_type = (field.data_type or "").lower()
        if data_type in ("int", "integer", "long"):
            return "0"
        if data_type in ("float", "decimal", "double", "number"):
            return "0.0"
        if data_type in ("bool", "boolean"):
            return "false"
        if data_type in ("array", "list"):
            return "[]"
        if data_type in ("object", "dict"):
            return "{}"
        return '""'

    @staticmethod
    def _format_learned_rules(rules: Optional[list[dict]]) -> str:
        if not rules:
            return ""
        lines = []
        for rule in rules:
            try:
                lines.append(f"- {json.dumps(rule, separators=(',', ':'))}")
            except (TypeError, ValueError):
                lines.append(f"- {rule!r}")
        return "\n".join(lines)
