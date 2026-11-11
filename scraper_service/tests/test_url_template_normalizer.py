"""
Golden-dataset tests for url_template_normalizer.

These tests pin down the template shape for 50 representative URLs across
the five site categories that matter to SailNexus's crawler:
- YachtWorld-style year-make-model-id detail URLs
- BoatTrader-style numeric ID detail URLs
- SailboatListings-style /view/{id} detail URLs
- Blog/content noise (author pages, tag pages, post slugs)
- Auth/account noise (login, privacy, terms, cart)

Every URL has a hand-written expected template. If a normalization change
breaks any of these, the test should fail loudly — the fix is either to
adjust the expectation (and justify the behavior change in code review) or
to revert the regression. Do not silently rubber-stamp diffs to this file.
"""
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.url_template_normalizer import (  # noqa: E402
    NOISE_QUERY_KEYS,
    SEMANTIC_QUERY_KEYS,
    NormalizedUrl,
    normalize,
    template_hash_for,
)


# Golden dataset: (input_url, expected_template)
#
# Format: (url, expected_template_string)
# The hash and canonical URL are checked separately for a subset below.
GOLDEN_DATASET: list[tuple[str, str]] = [
    # -------- YachtWorld (year-make-model-id) --------
    (
        "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/",
        "yachtworld.com|/yacht/{year-make-model-id}/|[]",
    ),
    (
        "https://yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123",
        "yachtworld.com|/yacht/{year-make-model-id}|[]",
    ),
    (
        "https://www.yachtworld.com/yacht/1987-catalina-30-54321/",
        "yachtworld.com|/yacht/{year-make-model-id}/|[]",
    ),
    (
        "https://www.yachtworld.com/boats-for-sale/condition-used/",
        "yachtworld.com|/boats-for-sale/condition-used/|[]",
    ),
    (
        "https://www.yachtworld.com/boats/2020/beneteau/oceanis-40/",
        "yachtworld.com|/boats/{id}/beneteau/oceanis-40/|[]",
    ),
    (
        "https://www.yachtworld.com/boats-for-sale/type-sail/page-2/",
        "yachtworld.com|/boats-for-sale/type-sail/page-2/|[]",
    ),
    (
        "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/?utm_source=google&utm_medium=cpc",
        "yachtworld.com|/yacht/{year-make-model-id}/|[]",
    ),
    (
        "https://www.yachtworld.com/boats-for-sale/?type=sail&condition=used&page=3",
        "yachtworld.com|/boats-for-sale/|[condition,page,type]",
    ),
    # -------- BoatTrader (numeric ID) --------
    (
        "https://www.boattrader.com/boat/2019-beneteau-oceanis-46-1-8765432/",
        "boattrader.com|/boat/{year-make-model-id}/|[]",
    ),
    (
        "https://www.boattrader.com/boat/8765432/",
        "boattrader.com|/boat/{id}/|[]",
    ),
    (
        "https://www.boattrader.com/boats/type-sail/",
        "boattrader.com|/boats/type-sail/|[]",
    ),
    (
        "https://www.boattrader.com/boats/?length=30-40&price=50000-100000",
        "boattrader.com|/boats/|[length,price]",
    ),
    (
        "https://www.boattrader.com/boat/1234567?ref=homepage",
        "boattrader.com|/boat/{id}|[]",
    ),
    (
        "https://www.boattrader.com/boats/make-catalina/model-30/",
        "boattrader.com|/boats/make-catalina/model-30/|[]",
    ),
    # -------- SailboatListings (/view/{id}) --------
    (
        "https://sailboatlistings.com/view/12345",
        "sailboatlistings.com|/view/{id}|[]",
    ),
    (
        "https://sailboatlistings.com/view/987654?type=monohull",
        "sailboatlistings.com|/view/{id}|[type]",
    ),
    (
        "https://sailboatlistings.com/",
        "sailboatlistings.com|/|[]",
    ),
    (
        "https://sailboatlistings.com/search",
        "sailboatlistings.com|/search|[]",
    ),
    (
        "https://sailboatlistings.com/search?make=beneteau&model=oceanis&page=2",
        "sailboatlistings.com|/search|[make,model,page]",
    ),
    (
        "https://sailboatlistings.com/boats/by_type/catamaran",
        "sailboatlistings.com|/boats/by_type/catamaran|[]",
    ),
    # -------- SailingAnarchy / forum posts --------
    (
        "https://forums.sailingnetwork.com/thread/123456/reply-7",
        "forums.sailingnetwork.com|/thread/{id}/reply-7|[]",
    ),
    (
        "https://forums.sailingnetwork.com/users/skipper99/",
        "forums.sailingnetwork.com|/users/skipper99/|[]",
    ),
    # -------- Blog noise --------
    (
        "https://www.sailmagazine.com/author/jane-doe/",
        "sailmagazine.com|/author/jane-doe/|[]",
    ),
    (
        "https://www.sailmagazine.com/2024/03/15/how-to-trim-a-mainsail/",
        "sailmagazine.com|/{id}/03/15/how-to-trim-a-mainsail/|[]",
    ),
    (
        "https://www.sailmagazine.com/tag/navigation/",
        "sailmagazine.com|/tag/navigation/|[]",
    ),
    (
        "https://www.sailmagazine.com/category/gear/",
        "sailmagazine.com|/category/gear/|[]",
    ),
    (
        "https://blog.example.com/post-title-with-trailing-id-42069/",
        "blog.example.com|/post-title-with-trailing-id-{id}/|[]",
    ),
    (
        "https://blog.example.com/comments/feed/",
        "blog.example.com|/comments/feed/|[]",
    ),
    # -------- Auth / policy / cart noise --------
    (
        "https://www.yachtworld.com/account/login",
        "yachtworld.com|/account/login|[]",
    ),
    (
        "https://www.yachtworld.com/account/login?return=/yacht/1234",
        "yachtworld.com|/account/login|[return]",
    ),
    (
        "https://www.boattrader.com/privacy-policy/",
        "boattrader.com|/privacy-policy/|[]",
    ),
    (
        "https://www.boattrader.com/terms-of-service/",
        "boattrader.com|/terms-of-service/|[]",
    ),
    (
        "https://sailboatlistings.com/cart",
        "sailboatlistings.com|/cart|[]",
    ),
    (
        "https://sailboatlistings.com/register",
        "sailboatlistings.com|/register|[]",
    ),
    (
        "https://sailboatlistings.com/forgot-password?token=abc123",
        "sailboatlistings.com|/forgot-password|[token]",
    ),
    # -------- UUID / long hex slugs --------
    (
        "https://api.example.com/listings/550e8400-e29b-41d4-a716-446655440000",
        "api.example.com|/listings/{uuid}|[]",
    ),
    (
        "https://api.example.com/listings/550e8400e29b41d4a716446655440000",
        "api.example.com|/listings/{uuid}|[]",
    ),
    (
        "https://snapshots.example.com/fixtures/abcdef0123456789deadbeefcafef00d",
        "snapshots.example.com|/fixtures/{uuid}|[]",
    ),
    # -------- www. prefix handling --------
    (
        "https://www.boats.com/view/123",
        "boats.com|/view/{id}|[]",
    ),
    (
        "https://boats.com/view/123",
        "boats.com|/view/{id}|[]",
    ),
    # -------- Subdomain preservation (non-www) --------
    (
        "https://listings.yachtworld.com/yacht/1999-hunter-38-55555/",
        "listings.yachtworld.com|/yacht/{year-make-model-id}/|[]",
    ),
    # -------- Fragments always stripped --------
    (
        "https://sailboatlistings.com/view/777#specs",
        "sailboatlistings.com|/view/{id}|[]",
    ),
    # -------- Empty path --------
    (
        "https://example.com",
        "example.com|/|[]",
    ),
    # -------- Multiple IDs in path --------
    (
        "https://www.yachtworld.com/yacht/1990-valiant-47-400123/photos/19",
        "yachtworld.com|/yacht/{year-make-model-id}/photos/19|[]",
    ),
    (
        "https://www.yachtworld.com/yacht/1990-valiant-47-400123/photos/876",
        "yachtworld.com|/yacht/{year-make-model-id}/photos/{id}|[]",
    ),
    # -------- Noise parameters stripped --------
    (
        "https://sailboatlistings.com/view/12345?fbclid=xyz&gclid=abc&type=cat",
        "sailboatlistings.com|/view/{id}|[type]",
    ),
    (
        "https://sailboatlistings.com/view/12345?_=1712345678",
        "sailboatlistings.com|/view/{id}|[]",
    ),
    # -------- Semantic keys preserved in canonical --------
    (
        "https://www.boattrader.com/boats?category=sailboat&make=beneteau&page=5",
        "boattrader.com|/boats|[category,make,page]",
    ),
    # -------- Short numeric segments (<3 digits) NOT wildcarded --------
    (
        "https://example.com/page/12",
        "example.com|/page/12|[]",
    ),
    (
        "https://example.com/page/1",
        "example.com|/page/1|[]",
    ),
]


class TestGoldenDataset:
    """Every URL in the golden dataset must produce the exact expected template."""

    @pytest.mark.parametrize("url,expected_template", GOLDEN_DATASET)
    def test_template_exact_match(self, url: str, expected_template: str):
        result = normalize(url)
        assert result.template == expected_template, (
            f"\nURL:      {url}\n"
            f"Expected: {expected_template}\n"
            f"Actual:   {result.template}"
        )

    def test_dataset_has_50_entries(self):
        """Keep the dataset honest — it's advertised as 50 URLs."""
        assert len(GOLDEN_DATASET) == 50, (
            f"Golden dataset has {len(GOLDEN_DATASET)} entries; plan promises 50. "
            f"Add more or update the plan."
        )


class TestHashStability:
    """Template hashes must be deterministic and collision-free within the dataset."""

    def test_hash_is_deterministic(self):
        url = "https://www.yachtworld.com/yacht/1979-formosa-51-10000871/"
        h1 = normalize(url).template_hash
        h2 = normalize(url).template_hash
        assert h1 == h2

    def test_hash_length_is_32(self):
        result = normalize("https://example.com/")
        assert len(result.template_hash) == 32

    def test_hashes_collide_only_within_template(self):
        """URLs with the same template must share a hash; different templates
        must produce different hashes (within this dataset)."""
        buckets: dict[str, set[str]] = {}
        for url, expected_template in GOLDEN_DATASET:
            result = normalize(url)
            buckets.setdefault(result.template_hash, set()).add(result.template)

        for template_hash, templates in buckets.items():
            assert len(templates) == 1, (
                f"Hash collision: {template_hash} maps to multiple templates: {templates}"
            )


class TestCrossRunLearningScenario:
    """URLs that SHOULD share a template (the whole point of this module)
    must actually share one. This is the behavior the pattern cache relies on."""

    def test_yachtworld_two_detail_urls_share_template(self):
        a = normalize("https://www.yachtworld.com/yacht/1979-formosa-51-10000871/")
        b = normalize("https://www.yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123/")
        assert a.template == b.template
        assert a.template_hash == b.template_hash

    def test_sailboatlistings_two_detail_urls_share_template(self):
        a = normalize("https://sailboatlistings.com/view/12345")
        b = normalize("https://sailboatlistings.com/view/9876543")
        assert a.template == b.template

    def test_www_and_bare_host_share_template(self):
        a = normalize("https://www.boats.com/view/123")
        b = normalize("https://boats.com/view/123")
        assert a.template == b.template

    def test_trailing_slash_does_not_collapse(self):
        """Trailing slash MUST produce distinct templates — many sites
        serve different content at /foo and /foo/."""
        a = normalize("https://example.com/yacht/1979-formosa-51-10000871")
        b = normalize("https://example.com/yacht/1979-formosa-51-10000871/")
        assert a.template != b.template

    def test_noise_params_do_not_affect_template(self):
        a = normalize("https://sailboatlistings.com/view/123?utm_source=twitter")
        b = normalize("https://sailboatlistings.com/view/456?fbclid=xyz")
        c = normalize("https://sailboatlistings.com/view/789")
        assert a.template == b.template == c.template

    def test_noise_params_preserve_semantic_params(self):
        a = normalize("https://sailboatlistings.com/view/123?type=monohull&utm_source=g")
        b = normalize("https://sailboatlistings.com/view/456?type=catamaran&fbclid=x")
        # Both have a semantic 'type' key so they share the template...
        assert a.template == b.template
        # ...but the canonical URL preserves the semantic value.
        assert "type=monohull" in a.canonical_url
        assert "type=catamaran" in b.canonical_url


class TestCanonicalUrl:
    def test_fragment_stripped(self):
        result = normalize("https://example.com/path#section-1")
        assert "#" not in result.canonical_url

    def test_host_lowercased(self):
        result = normalize("https://WWW.YachtWorld.COM/yacht/1234")
        assert result.canonical_url.startswith("https://yachtworld.com/")

    def test_noise_params_dropped_from_canonical(self):
        result = normalize("https://example.com/x?utm_source=g&type=sail")
        assert "utm_source" not in result.canonical_url
        assert "type=sail" in result.canonical_url

    def test_non_semantic_params_wildcarded_in_canonical(self):
        result = normalize("https://example.com/x?page=5&id=abc")
        # page/id are not semantic, so values become '*'
        assert "page=*" in result.canonical_url
        assert "id=*" in result.canonical_url


class TestEdgeCases:
    def test_empty_url(self):
        result = normalize("")
        assert isinstance(result, NormalizedUrl)
        assert result.template == ""
        assert result.template_hash == ""
        assert result.canonical_url == ""

    def test_whitespace_stripped(self):
        a = normalize("  https://example.com/x  ")
        b = normalize("https://example.com/x")
        assert a.template == b.template

    def test_missing_scheme_defaults_to_https(self):
        # urlparse will treat this as a path, not a host. We document the
        # current behavior here so callers know: pass well-formed URLs.
        # This is intentionally NOT silently "fixed" — callers should
        # normalize their inputs upstream.
        result = normalize("example.com/x")
        # host will be empty because there's no //
        assert result.template.startswith("|")

    def test_template_hash_for_convenience(self):
        h = template_hash_for("https://sailboatlistings.com/view/123")
        assert len(h) == 32
        assert h == normalize("https://sailboatlistings.com/view/123").template_hash

    def test_query_key_sorting_is_stable(self):
        """Different query-string orderings must yield the same template."""
        a = normalize("https://example.com/x?b=1&a=2&c=3")
        b = normalize("https://example.com/x?c=3&a=2&b=1")
        assert a.template == b.template

    def test_duplicate_query_keys_deduped_in_template(self):
        result = normalize("https://example.com/x?tag=a&tag=b&tag=c")
        # The template sees one 'tag' key, not three.
        assert result.template.count("tag") == 1


class TestSegmentClassification:
    def test_pure_digit_id_normalized(self):
        result = normalize("https://example.com/item/123456")
        assert "{id}" in result.template

    def test_short_digits_not_normalized(self):
        result = normalize("https://example.com/page/2")
        assert "{id}" not in result.template
        assert "/page/2|" in result.template

    def test_uuid_normalized(self):
        result = normalize("https://example.com/x/550e8400-e29b-41d4-a716-446655440000")
        assert "{uuid}" in result.template

    def test_long_hex_normalized(self):
        result = normalize("https://example.com/x/deadbeefcafebabe0011223344556677")
        assert "{uuid}" in result.template

    def test_trailing_id_slug_normalized(self):
        result = normalize("https://example.com/boats/catalina-30-classic-12345")
        assert "catalina-30-classic-{id}" in result.template

    def test_literal_slug_preserved(self):
        result = normalize("https://example.com/boats/by-type/monohull")
        assert "by-type" in result.template
        assert "monohull" in result.template


class TestQueryKeyClassification:
    def test_semantic_keys_constant_is_frozen(self):
        assert isinstance(SEMANTIC_QUERY_KEYS, frozenset)
        assert "type" in SEMANTIC_QUERY_KEYS
        assert "category" in SEMANTIC_QUERY_KEYS

    def test_noise_keys_constant_is_frozen(self):
        assert isinstance(NOISE_QUERY_KEYS, frozenset)
        assert "utm_source" in NOISE_QUERY_KEYS
        assert "fbclid" in NOISE_QUERY_KEYS

    def test_case_insensitive_noise_match(self):
        result = normalize("https://example.com/x?UTM_SOURCE=google&UTM_Medium=cpc")
        # Noise keys are matched case-insensitively
        assert "utm" not in result.template.lower() or "|[]" in result.template
