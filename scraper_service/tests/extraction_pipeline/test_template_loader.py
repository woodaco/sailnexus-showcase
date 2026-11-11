"""Template loader: missing key, corrupted bootstrap, URL-host edge cases
(trailing slash, IDN, uppercase), profile-override vs. default fallback.
"""
from __future__ import annotations

import os
import sys
from dataclasses import dataclass
from typing import Optional
from unittest.mock import patch

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction_pipeline.template_loader import TemplateLoader, TemplateNotFoundError


@dataclass
class _FieldSchema:
    id: int
    field_name: str
    data_type: str = "string"
    required: bool = False
    aliases_json: Optional[str] = None
    min_value: Optional[float] = None
    max_value: Optional[float] = None
    enum_mapping_group_id: Optional[int] = None
    description: Optional[str] = None
    display_order: int = 0


@dataclass
class _Template:
    id: int
    key: str
    is_active: bool
    prompt_template_id: int
    truncation_policy_id: int
    field_schemas: list


@dataclass
class _SiteProfile:
    id: int
    domain: str
    extraction_template_id: int
    pre_extraction_hook: Optional[str] = None


class _FakeExtractionSet:
    def __init__(self, templates, site_profiles=None):
        self.extraction_templates = templates
        self._site_profiles = site_profiles or []

    def get_template_by_key(self, key):
        for t in self.extraction_templates:
            if t.key == key and t.is_active:
                return t
        return None

    def get_site_profile_for_domain(self, domain):
        for p in self._site_profiles:
            if domain == p.domain or domain.endswith("." + p.domain):
                return p
        return None


class _FakeConfig:
    def __init__(self, extraction_set):
        self.extraction = extraction_set


def _make_config(templates, site_profiles=None):
    return _FakeConfig(_FakeExtractionSet(templates, site_profiles))


@pytest.fixture
def bl_template():
    return _Template(
        id=1, key="boat_listing", is_active=True,
        prompt_template_id=1, truncation_policy_id=1,
        field_schemas=[_FieldSchema(id=1, field_name="title", required=True)],
    )


@pytest.fixture
def specs_template():
    return _Template(
        id=2, key="sailboat_specs", is_active=True,
        prompt_template_id=2, truncation_policy_id=1,
        field_schemas=[],
    )


def test_get_returns_active_template(bl_template):
    loader = TemplateLoader()
    with patch("extraction_pipeline.template_loader.get_config", return_value=_make_config([bl_template])):
        result = loader.get("boat_listing")
    assert result is bl_template


def test_get_raises_when_key_missing(bl_template):
    loader = TemplateLoader()
    with patch("extraction_pipeline.template_loader.get_config", return_value=_make_config([bl_template])):
        with pytest.raises(TemplateNotFoundError) as exc_info:
            loader.get("does_not_exist")
    assert "does_not_exist" in str(exc_info.value)
    assert "ExtractionTemplates" in str(exc_info.value)


def test_get_raises_when_only_inactive_matches(bl_template):
    bl_template.is_active = False
    loader = TemplateLoader()
    with patch("extraction_pipeline.template_loader.get_config", return_value=_make_config([bl_template])):
        with pytest.raises(TemplateNotFoundError) as exc_info:
            loader.get("boat_listing")
    assert "IsActive" in str(exc_info.value)


def test_get_for_url_falls_back_to_default_when_no_profile(bl_template):
    loader = TemplateLoader()
    with patch("extraction_pipeline.template_loader.get_config", return_value=_make_config([bl_template])):
        template, profile = loader.get_for_url("https://example.com/boat/123")
    assert template is bl_template
    assert profile is None


def test_get_for_url_uses_profile_template_over_default(bl_template, specs_template):
    profile = _SiteProfile(id=1, domain="sailboatdata.com", extraction_template_id=2)
    loader = TemplateLoader()
    cfg = _make_config([bl_template, specs_template], [profile])
    with patch("extraction_pipeline.template_loader.get_config", return_value=cfg):
        template, matched = loader.get_for_url("https://www.sailboatdata.com/sailboat/westsail-32")
    assert template is specs_template
    assert matched is profile


def test_get_for_url_profile_suffix_matches_subdomains(bl_template, specs_template):
    profile = _SiteProfile(id=1, domain="sailboatdata.com", extraction_template_id=2)
    loader = TemplateLoader()
    cfg = _make_config([bl_template, specs_template], [profile])
    with patch("extraction_pipeline.template_loader.get_config", return_value=cfg):
        template, matched = loader.get_for_url("https://m.sailboatdata.com/foo")
    assert matched is profile
    assert template is specs_template


def test_get_for_url_profile_pointing_at_missing_template_raises(bl_template):
    profile = _SiteProfile(id=1, domain="broken.example", extraction_template_id=999)
    loader = TemplateLoader()
    cfg = _make_config([bl_template], [profile])
    with patch("extraction_pipeline.template_loader.get_config", return_value=cfg):
        with pytest.raises(TemplateNotFoundError) as exc_info:
            loader.get_for_url("https://broken.example/whatever")
    msg = str(exc_info.value)
    assert "extraction_template_id=999" in msg
    assert "broken.example" in msg


def test_get_for_url_profile_pointing_at_inactive_template_raises(bl_template, specs_template):
    specs_template.is_active = False
    profile = _SiteProfile(id=1, domain="sailboatdata.com", extraction_template_id=2)
    loader = TemplateLoader()
    cfg = _make_config([bl_template, specs_template], [profile])
    with patch("extraction_pipeline.template_loader.get_config", return_value=cfg):
        with pytest.raises(TemplateNotFoundError):
            loader.get_for_url("https://sailboatdata.com/")


def test_extract_domain_lowercases():
    assert TemplateLoader._extract_domain("https://YachtWorld.com/boat") == "yachtworld.com"


def test_extract_domain_handles_trailing_slash():
    assert (
        TemplateLoader._extract_domain("https://boats.com/boat/123")
        == TemplateLoader._extract_domain("https://boats.com/boat/123/")
    )


def test_extract_domain_handles_malformed_url():
    assert TemplateLoader._extract_domain("not-a-url") == ""


def test_extract_domain_handles_none_like_input():
    assert TemplateLoader._extract_domain("") == ""


def test_extract_domain_punycoded_idn_stays_ascii():
    host = TemplateLoader._extract_domain("https://xn--ls8h.example/")
    assert host == "xn--ls8h.example"


def test_get_for_url_respects_default_key_parameter(bl_template, specs_template):
    loader = TemplateLoader()
    with patch("extraction_pipeline.template_loader.get_config", return_value=_make_config([bl_template, specs_template])):
        template, profile = loader.get_for_url(
            "https://unknown.example/page", default_key="sailboat_specs",
        )
    assert template is specs_template
    assert profile is None
