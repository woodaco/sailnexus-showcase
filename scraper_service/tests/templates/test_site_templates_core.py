"""Site template resolution core: matches_domain, detect_page_type,
FieldTemplate validation, PaginationConfig.
"""
from __future__ import annotations

import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from templates.site_templates import (
    FieldTemplate,
    FieldType,
    PageType,
    PaginationConfig,
    PaginationType,
    SiteTemplate,
)


def test_matches_domain_exact():
    tpl = SiteTemplate(domain="yachtworld.com", name="YachtWorld")
    assert tpl.matches_domain("https://yachtworld.com/boat/123") is True


def test_matches_domain_with_www_prefix():
    tpl = SiteTemplate(domain="yachtworld.com", name="YW")
    assert tpl.matches_domain("https://www.yachtworld.com/boat/123") is True


def test_matches_domain_with_subdomain():
    tpl = SiteTemplate(domain="yachtworld.com", name="YW")
    assert tpl.matches_domain("https://api.yachtworld.com/") is True


def test_matches_domain_false_on_other_domain():
    tpl = SiteTemplate(domain="yachtworld.com", name="YW")
    assert tpl.matches_domain("https://boats.com/listing") is False


def test_matches_domain_alt_domain():
    tpl = SiteTemplate(
        domain="yachtworld.com", name="YW",
        alt_domains=["yachtworld.co.uk", "yachtworld.eu"],
    )
    assert tpl.matches_domain("https://yachtworld.co.uk/") is True
    assert tpl.matches_domain("https://yachtworld.eu/") is True


def test_matches_domain_on_garbage_url():
    tpl = SiteTemplate(domain="yachtworld.com", name="YW")
    assert tpl.matches_domain("not a url") is False


def test_matches_domain_empty_url():
    tpl = SiteTemplate(domain="yachtworld.com", name="YW")
    assert tpl.matches_domain("") is False


def test_detect_page_type_uses_specs_pattern_first():
    tpl = SiteTemplate(
        domain="sailboatdata.com", name="SBD",
        specs_url_patterns=[r"/sailboat/[^/]+/?$"],
        detail_url_patterns=[r"/view/"],
        listing_url_patterns=[r"/search"],
    )
    assert tpl.detect_page_type("https://sailboatdata.com/sailboat/westsail-32") == PageType.SPECS


def test_detect_page_type_detail_patterns():
    tpl = SiteTemplate(
        domain="example.com", name="X",
        detail_url_patterns=[r"/boat/\d+", r"/yacht/\d+"],
    )
    assert tpl.detect_page_type("https://example.com/boat/12345") == PageType.DETAIL


def test_detect_page_type_listing_patterns():
    tpl = SiteTemplate(
        domain="example.com", name="X",
        listing_url_patterns=[r"/search", r"\?page="],
    )
    assert tpl.detect_page_type("https://example.com/search?q=hunter") == PageType.LISTING


def test_detect_page_type_falls_back_to_detail_when_no_match():
    tpl = SiteTemplate(domain="example.com", name="X")
    assert tpl.detect_page_type("https://example.com/random") == PageType.DETAIL


def test_detect_page_type_case_insensitive():
    tpl = SiteTemplate(
        domain="example.com", name="X",
        detail_url_patterns=[r"/boat/"],
    )
    assert tpl.detect_page_type("https://EXAMPLE.COM/BOAT/123") == PageType.DETAIL


def test_field_template_rejects_missing_selector_and_xpath():
    with pytest.raises(ValueError) as exc_info:
        FieldTemplate(name="title", selector="", field_type=FieldType.TEXT)
    assert "title" in str(exc_info.value)


def test_field_template_accepts_selector_only():
    ft = FieldTemplate(name="title", selector="h1.listing-title")
    assert ft.selector == "h1.listing-title"


def test_field_template_accepts_xpath_only():
    ft = FieldTemplate(name="title", selector="", xpath="//h1[@class='t']")
    assert ft.xpath == "//h1[@class='t']"


def test_field_template_defaults_to_text_type():
    ft = FieldTemplate(name="title", selector=".t")
    assert ft.field_type == FieldType.TEXT
    assert ft.required is False
    assert ft.default is None


def test_pagination_config_defaults():
    pg = PaginationConfig()
    assert pg.type == PaginationType.QUERY_PARAM
    assert pg.param_name == "page"
    assert pg.start_value == 1
    assert pg.increment == 1
    assert pg.max_pages == 50


def test_pagination_config_custom():
    pg = PaginationConfig(
        type=PaginationType.PATH, param_name="p", start_value=0, increment=10,
    )
    assert pg.type == PaginationType.PATH
    assert pg.start_value == 0


def test_site_template_defaults_include_common_noise_selectors():
    tpl = SiteTemplate(domain="x.com", name="X")
    exclude = " ".join(tpl.exclude_selectors)
    assert "nav" in exclude
    assert "footer" in exclude
    assert "advertisement" in exclude
    assert "share" in exclude
    assert "related" in exclude


def test_site_template_defaults_exclude_scripts_and_styles():
    tpl = SiteTemplate(domain="x.com", name="X")
    assert "script" in tpl.exclude_selectors
    assert "style" in tpl.exclude_selectors
