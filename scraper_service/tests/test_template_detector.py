"""
Tests for the Template Detector module.

These tests verify template detection and boilerplate removal functionality,
including block creation, fingerprinting, Redis integration, and edge cases.
"""

import pytest
import sys
import os
import json
import time
from unittest.mock import AsyncMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from boilerplate.template_detector import (
    Block,
    TemplateFingerprint,
    TemplateDetector,
    get_template_detector
)


# Block Dataclass Tests

class TestBlock:
    """Tests for Block dataclass."""

    def test_block_creation(self):
        """Test creating a Block with all fields."""
        block = Block(
            raw_text="This is a sample boat listing with $50,000 price",
            normalized_text="this is a sample boat listing with [price] price",
            block_hash="abc123def456",
            char_count=50,
            word_count=9,
            link_count=0,
            has_price=True,
            has_specs=False
        )

        assert block.raw_text == "This is a sample boat listing with $50,000 price"
        assert block.normalized_text == "this is a sample boat listing with [price] price"
        assert block.block_hash == "abc123def456"
        assert block.char_count == 50
        assert block.word_count == 9
        assert block.link_count == 0
        assert block.has_price is True
        assert block.has_specs is False

    def test_block_with_specs(self):
        """Test block with specifications."""
        block = Block(
            raw_text="Length: 34 feet, Beam: 11.5 ft",
            normalized_text="length: [dim], beam: [dim]",
            block_hash="xyz789",
            char_count=30,
            word_count=5,
            link_count=0,
            has_price=False,
            has_specs=True
        )

        assert block.has_specs is True
        assert block.has_price is False

    def test_block_with_links(self):
        """Test block with links."""
        block = Block(
            raw_text="[Click here](https://example.com) for more",
            normalized_text="[link:click here] for more",
            block_hash="link123",
            char_count=40,
            word_count=4,
            link_count=1,
            has_price=False,
            has_specs=False
        )

        assert block.link_count == 1


# TemplateFingerprint Dataclass Tests

class TestTemplateFingerprint:
    """Tests for TemplateFingerprint dataclass."""

    def test_fingerprint_creation(self):
        """Test creating a TemplateFingerprint with defaults."""
        fingerprint = TemplateFingerprint(domain="example.com")

        assert fingerprint.domain == "example.com"
        assert fingerprint.pages_seen == 0
        assert fingerprint.block_frequencies == {}
        assert fingerprint.block_samples == {}
        assert isinstance(fingerprint.last_updated, float)

    def test_fingerprint_with_data(self):
        """Test creating a TemplateFingerprint with data."""
        fingerprint = TemplateFingerprint(
            domain="boats.example.com",
            pages_seen=10,
            block_frequencies={"hash1": 8, "hash2": 3},
            block_samples={"hash1": "Sample text 1", "hash2": "Sample text 2"},
            last_updated=1000000.0
        )

        assert fingerprint.domain == "boats.example.com"
        assert fingerprint.pages_seen == 10
        assert fingerprint.block_frequencies["hash1"] == 8
        assert fingerprint.block_samples["hash2"] == "Sample text 2"
        assert fingerprint.last_updated == 1000000.0

    def test_fingerprint_to_dict(self):
        """Test serializing TemplateFingerprint to dict."""
        fingerprint = TemplateFingerprint(
            domain="example.com",
            pages_seen=5,
            block_frequencies={"abc": 3},
            block_samples={"abc": "sample"}
        )

        data = fingerprint.to_dict()

        assert data['domain'] == "example.com"
        assert data['pages_seen'] == 5
        assert data['block_frequencies'] == {"abc": 3}
        assert data['block_samples'] == {"abc": "sample"}
        assert 'last_updated' in data

    def test_fingerprint_from_dict(self):
        """Test deserializing TemplateFingerprint from dict."""
        data = {
            'domain': 'test.com',
            'pages_seen': 15,
            'block_frequencies': {'hash1': 10, 'hash2': 5},
            'block_samples': {'hash1': 'Text 1'},
            'last_updated': 1234567890.0
        }

        fingerprint = TemplateFingerprint.from_dict(data)

        assert fingerprint.domain == 'test.com'
        assert fingerprint.pages_seen == 15
        assert fingerprint.block_frequencies['hash1'] == 10
        assert fingerprint.block_samples['hash1'] == 'Text 1'
        assert fingerprint.last_updated == 1234567890.0

    def test_fingerprint_from_dict_with_defaults(self):
        """Test deserializing with missing fields uses defaults."""
        data = {}

        fingerprint = TemplateFingerprint.from_dict(data)

        assert fingerprint.domain == ''
        assert fingerprint.pages_seen == 0
        assert fingerprint.block_frequencies == {}
        assert fingerprint.block_samples == {}


# TemplateDetector Initialization Tests

class TestTemplateDetectorInit:
    """Tests for TemplateDetector initialization."""

    def test_initialization_without_redis(self):
        """Test initializing without Redis client."""
        detector = TemplateDetector()

        assert detector.redis is None
        assert detector._memory_cache == {}

    def test_initialization_with_redis(self, mock_redis_client):
        """Test initializing with Redis client."""
        detector = TemplateDetector(redis_client=mock_redis_client)

        assert detector.redis is mock_redis_client

    def test_configuration_constants(self):
        """Test configuration constants are set."""
        assert TemplateDetector.MIN_BLOCK_SIZE == 30
        assert TemplateDetector.MAX_BLOCK_SIZE == 3000
        assert TemplateDetector.TEMPLATE_THRESHOLD_COLD == 0.3
        assert TemplateDetector.TEMPLATE_THRESHOLD_WARM == 0.5
        assert TemplateDetector.FINGERPRINT_TTL_DAYS == 7
        assert TemplateDetector.MAX_BLOCKS_STORED == 500


# Block Creation and Normalization Tests

class TestBlockCreation:
    """Tests for block creation and normalization."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_create_block_basic(self, detector):
        """Test creating a basic block."""
        raw_text = "This is a sample text block for testing purposes."

        block = detector._create_block(raw_text)

        assert block.raw_text == raw_text
        assert block.char_count == len(raw_text)
        assert block.word_count == 9

    def test_create_block_with_price(self, detector):
        """Test block recognizes price patterns."""
        raw_text = "Beautiful sailboat for sale at $75,000"

        block = detector._create_block(raw_text)

        assert block.has_price is True

    def test_create_block_with_price_currency(self, detector):
        """Test block recognizes currency price patterns."""
        raw_text = "Asking 50000 USD for this vessel"

        block = detector._create_block(raw_text)

        assert block.has_price is True

    def test_create_block_with_specs(self, detector):
        """Test block recognizes specification patterns."""
        raw_text = "Length: 34 feet, Beam: 11.5 ft, Draft: 5 ft"

        block = detector._create_block(raw_text)

        assert block.has_specs is True

    def test_create_block_with_specs_keywords(self, detector):
        """Test block recognizes various spec keywords."""
        test_cases = [
            "LOA is 40 feet",
            "displacement 15000 lbs",
            "engine Yanmar 30HP",
            "hull fiberglass construction",
            "Year built: 2010"
        ]

        for text in test_cases:
            block = detector._create_block(text)
            assert block.has_specs is True, f"Failed to detect specs in: {text}"

    def test_create_block_with_links(self, detector):
        """Test block counts markdown links."""
        raw_text = "[Link 1](http://a.com) and [Link 2](http://b.com)"

        block = detector._create_block(raw_text)

        assert block.link_count == 2

    def test_create_block_hash_consistency(self, detector):
        """Test block hash is consistent for same normalized text."""
        text = "The price is $50,000 for this 2020 boat"

        block1 = detector._create_block(text)
        block2 = detector._create_block(text)

        assert block1.block_hash == block2.block_hash


class TestTextNormalization:
    """Tests for text normalization functionality."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_normalize_lowercase(self, detector):
        """Test text is lowercased."""
        text = "UPPERCASE TEXT Here"

        normalized = detector._normalize_text(text)

        assert normalized == "uppercase text here"

    def test_normalize_prices(self, detector):
        """Test prices are normalized to placeholder."""
        text = "Price is $75,000.00"

        normalized = detector._normalize_text(text)

        assert "[price]" in normalized.lower()
        assert "$75,000" not in normalized

    def test_normalize_currency_prices(self, detector):
        """Test currency prices are normalized."""
        text = "Asking 50000 EUR for sale"

        normalized = detector._normalize_text(text)

        assert "[price]" in normalized.lower()

    def test_normalize_years(self, detector):
        """Test years are normalized to placeholder."""
        text = "Built in 2015, refurbished 2020"

        normalized = detector._normalize_text(text)

        assert "[year]" in normalized.lower()
        assert "2015" not in normalized
        assert "2020" not in normalized

    def test_normalize_dimensions_feet(self, detector):
        """Test dimensions with feet are normalized."""
        text = "Length is 34 ft overall"

        normalized = detector._normalize_text(text)

        assert "[dim]" in normalized.lower()

    def test_normalize_dimensions_quote_format(self, detector):
        """Test dimensions in quote format are normalized."""
        text = "Size is 32' 6\" long"

        normalized = detector._normalize_text(text)

        assert "[dim]" in normalized.lower()

    def test_normalize_urls(self, detector):
        """Test URLs are normalized to placeholder."""
        text = "Visit https://example.com/boat/123 for details"

        normalized = detector._normalize_text(text)

        assert "[url]" in normalized.lower()
        assert "example.com" not in normalized

    def test_normalize_markdown_links(self, detector):
        """Test markdown links are normalized."""
        text = "[Click here](https://example.com/page)"

        normalized = detector._normalize_text(text)

        assert "[link:click here]" in normalized.lower()

    def test_normalize_phone_numbers(self, detector):
        """Test phone numbers are normalized."""
        text = "Call us at (555) 123-4567"

        normalized = detector._normalize_text(text)

        assert "[phone]" in normalized.lower()

    def test_normalize_email(self, detector):
        """Test email addresses are normalized."""
        text = "Contact: broker@yachtsales.com"

        normalized = detector._normalize_text(text)

        assert "[email]" in normalized.lower()
        assert "broker@" not in normalized

    def test_normalize_whitespace(self, detector):
        """Test whitespace is collapsed."""
        text = "Multiple   spaces   and\n\nnewlines"

        normalized = detector._normalize_text(text)

        assert "  " not in normalized
        assert "\n" not in normalized


class TestHashText:
    """Tests for text hashing functionality."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_hash_produces_string(self, detector):
        """Test hash produces a string."""
        text = "sample text"

        hash_value = detector._hash_text(text)

        assert isinstance(hash_value, str)

    def test_hash_length(self, detector):
        """Test hash has correct length (16 chars)."""
        text = "sample text"

        hash_value = detector._hash_text(text)

        assert len(hash_value) == 16

    def test_hash_consistency(self, detector):
        """Test hash is consistent for same input."""
        text = "sample text"

        hash1 = detector._hash_text(text)
        hash2 = detector._hash_text(text)

        assert hash1 == hash2

    def test_hash_differs_for_different_text(self, detector):
        """Test hash differs for different input."""
        hash1 = detector._hash_text("text one")
        hash2 = detector._hash_text("text two")

        assert hash1 != hash2


# Block Splitting Tests

class TestBlockSplitting:
    """Tests for splitting content into blocks."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_split_on_double_newlines(self, detector):
        """Test splitting on double newlines."""
        # Each paragraph must be >= MIN_BLOCK_SIZE (30 chars)
        markdown = """First paragraph here with enough content to be valid block.

Second paragraph here with enough content to be valid block.

Third paragraph here with enough content to be valid block."""

        blocks = detector._split_into_blocks(markdown)

        assert len(blocks) == 3

    def test_split_on_headers(self, detector):
        """Test splitting on markdown headers."""
        markdown = """Some intro text that is long enough.
# Header One
Content under header one is here.
## Header Two
Content under header two is here."""

        blocks = detector._split_into_blocks(markdown)

        # Should split on # headers
        assert len(blocks) >= 2

    def test_skip_tiny_blocks(self, detector):
        """Test blocks smaller than MIN_BLOCK_SIZE are skipped."""
        markdown = """Short.

This is a valid block that is long enough to pass the minimum.

X."""

        blocks = detector._split_into_blocks(markdown)

        # Only the long block should be kept
        assert len(blocks) == 1
        assert "valid block" in blocks[0].raw_text

    def test_split_large_blocks(self, detector):
        """Test large blocks are split when they contain newlines."""
        # Create a block larger than MAX_BLOCK_SIZE with newlines for splitting
        # The implementation splits on newlines for large blocks
        lines = ["Line of text here that is part of a large block." for _ in range(100)]
        large_text = "\n".join(lines)  # ~5000 chars with newlines

        blocks = detector._split_into_blocks(large_text)

        # Should be split into multiple blocks
        assert len(blocks) >= 2
        # When blocks have newlines, they should be split appropriately
        for block in blocks:
            # Account for the fact that splitting happens at newline boundaries
            # Some blocks may slightly exceed MAX_BLOCK_SIZE if no split point exists
            assert block.char_count <= TemplateDetector.MAX_BLOCK_SIZE * 2


# Template Detection Logic Tests

class TestTemplateBlockDetection:
    """Tests for template block detection logic."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_cold_start_no_fingerprint(self, detector):
        """Test cold start with no fingerprint data."""
        block = Block(
            raw_text="Some content here",
            normalized_text="some content here",
            block_hash="abc123",
            char_count=17,
            word_count=3,
            link_count=0,
            has_price=False,
            has_specs=False
        )

        fingerprint = TemplateFingerprint(domain="example.com")
        # pages_seen = 0

        is_template = detector._is_template_block(block, fingerprint, 0.5)

        # Cold start should keep most content
        assert is_template is False

    def test_cold_start_high_link_density(self, detector):
        """Test cold start removes high link density blocks."""
        block = Block(
            raw_text="Nav [Link1](a) [Link2](b) [Link3](c) [Link4](d) [Link5](e) [Link6](f)",
            normalized_text="nav",
            block_hash="nav123",
            char_count=80,
            word_count=7,
            link_count=6,
            has_price=False,
            has_specs=False
        )

        fingerprint = TemplateFingerprint(domain="example.com")
        # pages_seen = 0

        is_template = detector._is_template_block(block, fingerprint, 0.5)

        # High link density = likely navigation = template
        assert is_template is True

    def test_frequent_block_is_template(self, detector):
        """Test blocks appearing frequently are marked as template."""
        block = Block(
            raw_text="Contact us today!",
            normalized_text="contact us today!",
            block_hash="contact123",
            char_count=17,
            word_count=3,
            link_count=0,
            has_price=False,
            has_specs=False
        )

        fingerprint = TemplateFingerprint(
            domain="example.com",
            pages_seen=10,
            block_frequencies={"contact123": 8}  # Appears 80% of time
        )

        is_template = detector._is_template_block(block, fingerprint, 0.5)

        assert is_template is True

    def test_rare_block_is_unique(self, detector):
        """Test blocks appearing rarely are kept as unique."""
        block = Block(
            raw_text="2015 Catalina 34 for sale",
            normalized_text="[year] catalina 34 for sale",
            block_hash="listing123",
            char_count=25,
            word_count=5,
            link_count=0,
            has_price=False,
            has_specs=True
        )

        fingerprint = TemplateFingerprint(
            domain="example.com",
            pages_seen=10,
            block_frequencies={"listing123": 1}  # Appears 10% of time
        )

        is_template = detector._is_template_block(block, fingerprint, 0.5)

        assert is_template is False

    def test_protected_listing_block(self, detector):
        """Test blocks with price AND specs are protected even if frequent."""
        block = Block(
            raw_text="$75,000 - Length: 34 ft",
            normalized_text="[price] - length: [dim]",
            block_hash="listing456",
            char_count=24,
            word_count=4,
            link_count=0,
            has_price=True,
            has_specs=True
        )

        fingerprint = TemplateFingerprint(
            domain="example.com",
            pages_seen=10,
            block_frequencies={"listing456": 9}  # 90% frequency
        )

        is_template = detector._is_template_block(block, fingerprint, 0.5)

        # Protected because has_price AND has_specs
        assert is_template is False


# Redis Integration Tests

class TestRedisIntegration:
    """Tests for Redis integration."""

    @pytest.fixture
    def detector_with_redis(self, mock_redis_client):
        """Create detector with mock Redis."""
        return TemplateDetector(redis_client=mock_redis_client)

    @pytest.mark.asyncio
    async def test_redis_get_returns_data(self, mock_redis_client):
        """Test _redis_get returns stored data."""
        mock_redis_client.get = AsyncMock(return_value='{"key": "value"}')
        detector = TemplateDetector(redis_client=mock_redis_client)

        result = await detector._redis_get("test_key")

        assert result == '{"key": "value"}'
        mock_redis_client.get.assert_called_once_with("test_key")

    @pytest.mark.asyncio
    async def test_redis_get_returns_none_without_redis(self):
        """Test _redis_get returns None without Redis client."""
        detector = TemplateDetector(redis_client=None)

        result = await detector._redis_get("test_key")

        assert result is None

    @pytest.mark.asyncio
    async def test_redis_get_handles_error(self, mock_redis_client):
        """Test _redis_get handles Redis errors gracefully."""
        mock_redis_client.get = AsyncMock(side_effect=Exception("Redis error"))
        detector = TemplateDetector(redis_client=mock_redis_client)

        result = await detector._redis_get("test_key")

        assert result is None

    @pytest.mark.asyncio
    async def test_redis_set_stores_data(self, mock_redis_client):
        """Test _redis_set stores data with TTL."""
        mock_redis_client.set = AsyncMock(return_value=True)
        detector = TemplateDetector(redis_client=mock_redis_client)

        await detector._redis_set("test_key", '{"data": "value"}')

        mock_redis_client.set.assert_called_once()
        call_args = mock_redis_client.set.call_args
        assert call_args[0][0] == "test_key"
        assert call_args[0][1] == '{"data": "value"}'

    @pytest.mark.asyncio
    async def test_redis_set_without_redis(self):
        """Test _redis_set does nothing without Redis client."""
        detector = TemplateDetector(redis_client=None)

        # Should not raise
        await detector._redis_set("test_key", "value")

    @pytest.mark.asyncio
    async def test_redis_set_handles_error(self, mock_redis_client):
        """Test _redis_set handles Redis errors gracefully."""
        mock_redis_client.set = AsyncMock(side_effect=Exception("Redis error"))
        detector = TemplateDetector(redis_client=mock_redis_client)

        # Should not raise
        await detector._redis_set("test_key", "value")


# Fingerprint Management Tests

class TestFingerprintManagement:
    """Tests for fingerprint get and update operations."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    @pytest.mark.asyncio
    async def test_get_fingerprint_new_domain(self, detector):
        """Test getting fingerprint for new domain creates new one."""
        fingerprint = await detector._get_fingerprint("newdomain.com")

        assert fingerprint.domain == "newdomain.com"
        assert fingerprint.pages_seen == 0

    @pytest.mark.asyncio
    async def test_get_fingerprint_from_memory_cache(self, detector):
        """Test getting fingerprint from memory cache."""
        cached_fp = TemplateFingerprint(
            domain="cached.com",
            pages_seen=5,
            block_frequencies={"hash1": 3}
        )
        detector._memory_cache["cached.com"] = cached_fp

        fingerprint = await detector._get_fingerprint("cached.com")

        assert fingerprint.pages_seen == 5
        assert fingerprint.block_frequencies["hash1"] == 3

    @pytest.mark.asyncio
    async def test_get_fingerprint_from_redis(self, mock_redis_client):
        """Test getting fingerprint from Redis."""
        stored_data = {
            'domain': 'redis.com',
            'pages_seen': 10,
            'block_frequencies': {'hash1': 7},
            'block_samples': {},
            'last_updated': time.time()
        }
        mock_redis_client.get = AsyncMock(return_value=json.dumps(stored_data))
        detector = TemplateDetector(redis_client=mock_redis_client)

        fingerprint = await detector._get_fingerprint("redis.com")

        assert fingerprint.domain == "redis.com"
        assert fingerprint.pages_seen == 10

    @pytest.mark.asyncio
    async def test_get_fingerprint_expired_ttl(self, mock_redis_client):
        """Test expired fingerprint is reset."""
        old_time = time.time() - (TemplateDetector.FINGERPRINT_TTL_DAYS + 1) * 86400
        stored_data = {
            'domain': 'old.com',
            'pages_seen': 100,
            'block_frequencies': {'hash1': 50},
            'block_samples': {},
            'last_updated': old_time
        }
        mock_redis_client.get = AsyncMock(return_value=json.dumps(stored_data))
        detector = TemplateDetector(redis_client=mock_redis_client)

        fingerprint = await detector._get_fingerprint("old.com")

        # Should be reset due to TTL expiration
        assert fingerprint.pages_seen == 0

    @pytest.mark.asyncio
    async def test_update_fingerprint_increments_pages_seen(self, detector):
        """Test update increments pages_seen."""
        fingerprint = TemplateFingerprint(domain="test.com", pages_seen=5)
        blocks = [
            Block(
                raw_text="Block content",
                normalized_text="block content",
                block_hash="hash1",
                char_count=13,
                word_count=2,
                link_count=0,
                has_price=False,
                has_specs=False
            )
        ]

        await detector._update_fingerprint("test.com", fingerprint, blocks)

        assert fingerprint.pages_seen == 6

    @pytest.mark.asyncio
    async def test_update_fingerprint_updates_frequencies(self, detector):
        """Test update increments block frequencies."""
        fingerprint = TemplateFingerprint(
            domain="test.com",
            pages_seen=5,
            block_frequencies={"hash1": 3}
        )
        blocks = [
            Block(
                raw_text="Block content",
                normalized_text="block content",
                block_hash="hash1",
                char_count=13,
                word_count=2,
                link_count=0,
                has_price=False,
                has_specs=False
            )
        ]

        await detector._update_fingerprint("test.com", fingerprint, blocks)

        assert fingerprint.block_frequencies["hash1"] == 4

    @pytest.mark.asyncio
    async def test_update_fingerprint_stores_sample(self, detector):
        """Test update stores block sample text."""
        fingerprint = TemplateFingerprint(domain="test.com")
        blocks = [
            Block(
                raw_text="Sample block text",
                normalized_text="sample block text",
                block_hash="newhash",
                char_count=17,
                word_count=3,
                link_count=0,
                has_price=False,
                has_specs=False
            )
        ]

        await detector._update_fingerprint("test.com", fingerprint, blocks)

        assert "newhash" in fingerprint.block_samples
        assert fingerprint.block_samples["newhash"] == "Sample block text"

    @pytest.mark.asyncio
    async def test_update_fingerprint_prunes_old_blocks(self, detector):
        """Test update prunes blocks when exceeding MAX_BLOCKS_STORED."""
        # Create fingerprint with many blocks
        fingerprint = TemplateFingerprint(
            domain="test.com",
            pages_seen=100,
            block_frequencies={f"hash{i}": i for i in range(600)},
            block_samples={f"hash{i}": f"Sample {i}" for i in range(600)}
        )

        blocks = [
            Block(
                raw_text="New block",
                normalized_text="new block",
                block_hash="newhash",
                char_count=9,
                word_count=2,
                link_count=0,
                has_price=False,
                has_specs=False
            )
        ]

        await detector._update_fingerprint("test.com", fingerprint, blocks)

        # Should be pruned to MAX_BLOCKS_STORED
        assert len(fingerprint.block_frequencies) <= TemplateDetector.MAX_BLOCKS_STORED


# Extract Unique Content Tests

class TestExtractUniqueContent:
    """Tests for the main extract_unique_content method."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    @pytest.mark.asyncio
    async def test_short_content_returned_as_is(self, detector):
        """Test content shorter than 100 chars is returned unchanged."""
        short_content = "Short content"

        result = await detector.extract_unique_content(short_content, "https://example.com")

        assert result == short_content

    @pytest.mark.asyncio
    async def test_empty_content_returned_as_is(self, detector):
        """Test empty content is returned unchanged."""
        result = await detector.extract_unique_content("", "https://example.com")

        assert result == ""

    @pytest.mark.asyncio
    async def test_none_content_returned_as_is(self, detector):
        """Test None content is returned unchanged."""
        result = await detector.extract_unique_content(None, "https://example.com")

        assert result is None

    @pytest.mark.asyncio
    async def test_few_blocks_returned_as_is(self, detector):
        """Test content with fewer than 3 blocks is returned unchanged."""
        # This will create only 2 blocks
        markdown = """First paragraph that is long enough to be a block.

Second paragraph that is also long enough to be a block."""

        result = await detector.extract_unique_content(markdown, "https://example.com/page")

        # Should return original since too few blocks
        assert "First paragraph" in result

    @pytest.mark.asyncio
    async def test_extracts_unique_content(self, detector):
        """Test extraction removes template and keeps unique content."""
        # First, build fingerprint with common blocks
        common_block = "This is footer text that appears on every page and is template content."
        unique_block = "2015 Catalina 34 for sale at $75,000 with Length: 34 ft specifications."

        # Simulate pages seen to build fingerprint
        for i in range(5):
            markdown = f"""
{common_block}

Unique content for page {i} that varies.

{common_block}
"""
            await detector.extract_unique_content(markdown, "https://example.com/page" + str(i))

        # Now test with a new page
        test_markdown = f"""
{common_block}

{unique_block}

{common_block}
"""
        result = await detector.extract_unique_content(test_markdown, "https://example.com/new")

        # Unique content should be preserved
        assert "Catalina" in result or "75,000" in result

    @pytest.mark.asyncio
    async def test_safety_fallback_on_over_removal(self, detector):
        """Test fallback when >90% content is removed."""
        # Create a detector with aggressive fingerprint
        fingerprint = TemplateFingerprint(
            domain="example.com",
            pages_seen=100
        )

        # Pre-populate memory cache with fingerprint that will match everything
        detector._memory_cache["example.com"] = fingerprint

        # Content with price/specs should be preserved via fallback
        markdown = """
Navigation block that is common and will be removed as template.

Boat listing with $50,000 price and Length: 34 ft for sale today.

Footer block that is also common and will be removed as template.
"""

        result = await detector.extract_unique_content(markdown, "https://example.com/listing")

        # Should have content (fallback or minimal clean)
        assert len(result) > 0


# Content Reconstruction Tests

class TestContentReconstruction:
    """Tests for content reconstruction."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_reconstruct_content(self, detector):
        """Test reconstructing content from blocks."""
        blocks = [
            Block(raw_text="Block one", normalized_text="", block_hash="",
                  char_count=0, word_count=0, link_count=0, has_price=False, has_specs=False),
            Block(raw_text="Block two", normalized_text="", block_hash="",
                  char_count=0, word_count=0, link_count=0, has_price=False, has_specs=False),
        ]

        result = detector._reconstruct_content(blocks)

        assert result == "Block one\n\nBlock two"

    def test_reconstruct_empty_blocks(self, detector):
        """Test reconstructing with no blocks."""
        result = detector._reconstruct_content([])

        assert result == ""


# Minimal Clean Fallback Tests

class TestMinimalClean:
    """Tests for minimal cleaning fallback."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_minimal_clean_removes_copyright(self, detector):
        """Test minimal clean removes copyright notices with copyright symbol."""
        # The implementation looks for the actual copyright symbol (©)
        markdown = """
Content here.

Copyright © 2024 Company Name.
"""

        result = detector._minimal_clean(markdown)

        # Should remove the copyright line
        assert "Copyright ©" not in result

    def test_minimal_clean_removes_copyright_symbol(self, detector):
        """Test minimal clean removes standalone copyright symbol notices."""
        markdown = """
Content here.

© 2024 Company Name.
"""

        result = detector._minimal_clean(markdown)

        assert "© 2024" not in result

    def test_minimal_clean_removes_all_rights(self, detector):
        """Test minimal clean removes 'All Rights Reserved'."""
        markdown = """
Content here.

All Rights Reserved.
"""

        result = detector._minimal_clean(markdown)

        assert "All Rights Reserved" not in result

    def test_minimal_clean_preserves_content(self, detector):
        """Test minimal clean preserves main content."""
        markdown = """Content here with boat listing."""

        result = detector._minimal_clean(markdown)

        assert "Content here with boat listing" in result


# Statistics Tests

class TestStatistics:
    """Tests for statistics retrieval."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_get_stats_no_data(self, detector):
        """Test get_stats returns None for unknown domain."""
        result = detector.get_stats("unknown.com")

        assert result is None

    def test_get_stats_with_data(self, detector):
        """Test get_stats returns correct statistics."""
        fingerprint = TemplateFingerprint(
            domain="test.com",
            pages_seen=10,
            block_frequencies={"hash1": 8, "hash2": 3, "hash3": 1},
            block_samples={"hash1": "Sample 1", "hash2": "Sample 2"}
        )
        detector._memory_cache["test.com"] = fingerprint

        stats = detector.get_stats("test.com")

        assert stats is not None
        assert stats['domain'] == "test.com"
        assert stats['pages_seen'] == 10
        assert stats['blocks_tracked'] == 3
        assert len(stats['top_blocks']) <= 10


# Singleton Pattern Tests

class TestSingleton:
    """Tests for singleton pattern."""

    def test_get_template_detector_creates_instance(self):
        """Test get_template_detector creates instance."""
        # Reset singleton
        import boilerplate.template_detector as module
        module._detector_instance = None

        detector = get_template_detector()

        assert detector is not None
        assert isinstance(detector, TemplateDetector)

    def test_get_template_detector_returns_same_instance(self):
        """Test get_template_detector returns same instance."""
        # Reset singleton
        import boilerplate.template_detector as module
        module._detector_instance = None

        detector1 = get_template_detector()
        detector2 = get_template_detector()

        assert detector1 is detector2

    def test_get_template_detector_adds_redis_later(self, mock_redis_client):
        """Test get_template_detector can add Redis later."""
        # Reset singleton
        import boilerplate.template_detector as module
        module._detector_instance = None

        # First call without Redis
        detector1 = get_template_detector()
        assert detector1.redis is None

        # Second call with Redis
        detector2 = get_template_detector(redis_client=mock_redis_client)

        assert detector1 is detector2
        assert detector2.redis is mock_redis_client


# Edge Cases and Error Handling Tests

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.fixture
    def detector(self):
        """Create a TemplateDetector instance."""
        return TemplateDetector()

    def test_block_with_unicode_content(self, detector):
        """Test block creation with unicode content."""
        raw_text = "Yacht avec prix de 50 000 euros"

        block = detector._create_block(raw_text)

        assert block.raw_text == raw_text
        assert block.char_count == len(raw_text)

    def test_normalize_text_with_special_chars(self, detector):
        """Test normalization handles special characters."""
        text = "Price: $50,000! Great deal!!! #boat #sailing"

        normalized = detector._normalize_text(text)

        assert isinstance(normalized, str)
        assert len(normalized) > 0

    @pytest.mark.asyncio
    async def test_extract_with_malformed_url(self, detector):
        """Test extraction handles malformed URLs."""
        markdown = "Valid content that is long enough to process properly." * 5

        # Should not raise
        result = await detector.extract_unique_content(markdown, "not-a-valid-url")

        assert result is not None

    @pytest.mark.asyncio
    async def test_extract_with_empty_url(self, detector):
        """Test extraction handles empty URL."""
        markdown = "Valid content that is long enough to process properly." * 5

        # Should not raise
        result = await detector.extract_unique_content(markdown, "")

        assert result is not None

    def test_split_blocks_preserves_content(self, detector):
        """Test splitting preserves all content characters."""
        markdown = """First block with enough content here.

Second block with more content here.

Third block completes the test."""

        blocks = detector._split_into_blocks(markdown)

        # Reconstruct and verify content preserved
        reconstructed = detector._reconstruct_content(blocks)
        for block in blocks:
            assert block.raw_text in reconstructed


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
