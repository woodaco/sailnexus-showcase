"""DB-driven extraction pipeline schemas (content types, prompts, fields, cleaning, site profiles)."""
from __future__ import annotations

from typing import Optional

from pydantic import Field

from .helpers import StrictCamelModel


class ContentTypeSchema(StrictCamelModel):
    """A content type / vertical (boat_listing, sailboat_specs, etc.)."""

    id: int
    name: str
    description: Optional[str] = None


class TruncationPolicySchema(StrictCamelModel):
    """Content-truncation policy for the extraction pipeline."""

    id: int
    name: str
    description: Optional[str] = None
    preserve_beginning: bool
    preserve_ending: bool
    beginning_ratio: float
    ending_ratio: float
    safety_margin_tokens: int
    truncation_marker: str


class PromptTemplateSchema(StrictCamelModel):
    """LLM prompt template with Jinja2 placeholders."""

    id: int
    name: str
    description: Optional[str] = None
    content_type_id: int
    system_prompt: str
    user_prompt_template: str
    schema_text: Optional[str] = None
    measured_overhead_tokens: int
    is_active: bool


class FieldSchemaSchema(StrictCamelModel):
    """A single field definition inside an extraction template."""

    id: int
    field_name: str
    data_type: str
    required: bool
    description: Optional[str] = None
    min_value: Optional[float] = None
    max_value: Optional[float] = None
    enum_mapping_group_id: Optional[int] = None
    aliases_json: Optional[str] = None
    display_order: int


class EnumMappingSchema(StrictCamelModel):
    """A raw→canonical value mapping for an enum field."""

    id: int
    raw_value: str
    canonical_value: str
    confidence: float


class EnumMappingGroupSchema(StrictCamelModel):
    """A named group of value-normalization mappings."""

    id: int
    name: str
    description: Optional[str] = None
    canonical_values_json: str
    mappings: list[EnumMappingSchema] = Field(default_factory=list)


class CleaningRuleSchema(StrictCamelModel):
    """A content-cleaning rule (regex/selector/text) applied before extraction."""

    id: int
    name: str
    description: Optional[str] = None
    pattern: str
    pattern_type: str
    action: str
    replacement_text: Optional[str] = None
    priority: int
    extraction_template_id: Optional[int] = None
    is_active: bool


class ExtractionTemplateSchema(StrictCamelModel):
    """The top-level extraction recipe: prompt + fields + cleaning + truncation."""

    id: int
    key: str
    display_name: str
    description: Optional[str] = None
    content_type_id: int
    prompt_template_id: int
    truncation_policy_id: int
    quality_weights_json: Optional[str] = None
    quality_thresholds_json: Optional[str] = None
    is_active: bool
    field_schemas: list[FieldSchemaSchema] = Field(default_factory=list)
    cleaning_rules: list[CleaningRuleSchema] = Field(default_factory=list)


class SiteProfileSchema(StrictCamelModel):
    """Per-domain extraction override (pre_extraction_hook, etc.)."""

    id: int
    domain: str
    description: Optional[str] = None
    extraction_template_id: int
    override_prompt_template_id: Optional[int] = None
    override_cleaning_rule_ids_json: Optional[str] = None
    override_llm_config_json: Optional[str] = None
    pre_extraction_hook: Optional[str] = None
    content_selector_override: Optional[str] = None
    is_active: bool


class ExtractionSetSchema(StrictCamelModel):
    """The full set of extraction-pipeline rows delivered by the bootstrap endpoint."""

    content_types: list[ContentTypeSchema] = Field(default_factory=list)
    truncation_policies: list[TruncationPolicySchema] = Field(default_factory=list)
    prompt_templates: list[PromptTemplateSchema] = Field(default_factory=list)
    extraction_templates: list[ExtractionTemplateSchema] = Field(default_factory=list)
    enum_mapping_groups: list[EnumMappingGroupSchema] = Field(default_factory=list)
    global_cleaning_rules: list[CleaningRuleSchema] = Field(default_factory=list)
    site_profiles: list[SiteProfileSchema] = Field(default_factory=list)

    def get_template_by_key(self, key: str) -> Optional[ExtractionTemplateSchema]:
        """Look up an active extraction template by its key (e.g. 'boat_listing')."""
        for tpl in self.extraction_templates:
            if tpl.key == key and tpl.is_active:
                return tpl
        return None

    def get_site_profile_for_domain(self, domain: str) -> Optional[SiteProfileSchema]:
        """Match a domain against site profiles (exact or suffix match)."""
        domain_lower = domain.lower().lstrip("www.")
        for profile in self.site_profiles:
            if not profile.is_active:
                continue
            profile_domain = profile.domain.lower()
            if domain_lower == profile_domain or domain_lower.endswith("." + profile_domain):
                return profile
        return None

    def get_enum_group(self, group_id: int) -> Optional[EnumMappingGroupSchema]:
        for group in self.enum_mapping_groups:
            if group.id == group_id:
                return group
        return None

    def get_prompt_template(self, template_id: int) -> Optional[PromptTemplateSchema]:
        for tpl in self.prompt_templates:
            if tpl.id == template_id:
                return tpl
        return None

    def get_truncation_policy(self, policy_id: int) -> Optional[TruncationPolicySchema]:
        for policy in self.truncation_policies:
            if policy.id == policy_id:
                return policy
        return None
