"""
Template Detector - Intelligent Boilerplate Removal via Page Comparison

This module learns what content is "template" (appears on every page of a site)
vs "unique" (different per page - the actual boat listing content).

Algorithm:
1. Split page content into blocks (paragraphs/sections)
2. Normalize and hash each block (removing numbers, URLs that vary per listing)
3. Track block frequency per domain in Redis
4. Blocks appearing on 50%+ of pages = template (remove)
5. Blocks appearing rarely = unique content (keep for LLM extraction)

This approach:
- Works for ANY website without site-specific configuration
- Self-learns and improves as more pages are scraped
- Gracefully handles cold start (first pages of new domain)
"""

import hashlib
import json
import re
import time
from dataclasses import dataclass, field
from typing import Dict, List, Optional
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
@dataclass
class Block:
    """Represents a content block from the page"""
    raw_text: str
    normalized_text: str
    block_hash: str
    char_count: int
    word_count: int
    link_count: int
    has_price: bool
    has_specs: bool


@dataclass
class TemplateFingerprint:
    """Template data for a domain"""
    domain: str
    pages_seen: int = 0
    block_frequencies: Dict[str, int] = field(default_factory=dict)
    block_samples: Dict[str, str] = field(default_factory=dict)  # hash -> sample text
    last_updated: float = field(default_factory=time.time)

    def to_dict(self) -> dict:
        return {
            'domain': self.domain,
            'pages_seen': self.pages_seen,
            'block_frequencies': self.block_frequencies,
            'block_samples': self.block_samples,
            'last_updated': self.last_updated
        }

    @classmethod
    def from_dict(cls, data: dict) -> 'TemplateFingerprint':
        return cls(
            domain=data.get('domain', ''),
            pages_seen=data.get('pages_seen', 0),
            block_frequencies=data.get('block_frequencies', {}),
            block_samples=data.get('block_samples', {}),
            last_updated=data.get('last_updated', time.time())
        )


class TemplateDetector:
    """
    Detects and removes template/boilerplate content from web pages
    by learning what's common across multiple pages of a domain.
    """

    # Configuration
    MIN_BLOCK_SIZE = 30  # Minimum chars for a block to be considered
    MAX_BLOCK_SIZE = 3000  # Maximum chars before splitting
    TEMPLATE_THRESHOLD_COLD = 0.3  # 30% frequency = template when < 5 pages seen
    TEMPLATE_THRESHOLD_WARM = 0.5  # 50% frequency = template when >= 5 pages seen
    FINGERPRINT_TTL_DAYS = 7  # Expire fingerprints after 7 days
    MAX_BLOCKS_STORED = 500  # Maximum blocks to track per domain

    def __init__(self, redis_client=None):
        """
        Initialize template detector.

        Args:
        redis_client: Redis client for storing template fingerprints.
        If None, uses in-memory storage (lost on restart).
        """
        self.redis = redis_client
        self._memory_cache: Dict[str, TemplateFingerprint] = {}

    async def extract_unique_content(self, markdown: str, url: str) -> str:
        """
        Main entry point. Extracts unique content from a page by removing template.

        Args:
        markdown: The page content in markdown format
        url: The page URL (used to determine domain)

        Returns:
        Markdown with template content removed, keeping only unique content
        """
        if not markdown or len(markdown) < 100:
            logger.debug("Content too short for template detection, returning as-is")
            return markdown

        domain = urlparse(url).netloc
        original_length = len(markdown)

        # Split into blocks
        blocks = self._split_into_blocks(markdown)

        if len(blocks) < 3:
            logger.debug(f"Only {len(blocks)} blocks, too few for template detection")
            return markdown

        # Get template fingerprint for this domain
        fingerprint = await self._get_fingerprint(domain)

        # Determine threshold based on how many pages we've seen
        threshold = self.TEMPLATE_THRESHOLD_COLD if fingerprint.pages_seen < 5 else self.TEMPLATE_THRESHOLD_WARM

        # Classify blocks as template or unique
        unique_blocks = []
        template_count = 0

        for block in blocks:
            is_template = self._is_template_block(block, fingerprint, threshold)

            if is_template:
                template_count += 1
                logger.debug(f"Template block removed: {block.raw_text[:50]}...")
            else:
                unique_blocks.append(block)

        # Update fingerprint with blocks from this page
        await self._update_fingerprint(domain, fingerprint, blocks)

        # Reconstruct content from unique blocks
        unique_content = self._reconstruct_content(unique_blocks)

        # Safety check: if we removed too much, return more content
        if len(unique_content) < original_length * 0.1:
            logger.warning("Template detection removed >90% content, using fallback")
            # Fallback: keep blocks that look like listings (have price/specs)
            listing_blocks = [b for b in blocks if b.has_price or b.has_specs]
            if listing_blocks:
                unique_content = self._reconstruct_content(listing_blocks)
            else:
                # Last resort: return original with minimal cleaning
                unique_content = self._minimal_clean(markdown)

        logger.info(
            f"Template detection: {domain} - "
            f"pages_seen={fingerprint.pages_seen + 1}, "
            f"blocks={len(blocks)}, template={template_count}, unique={len(unique_blocks)}, "
            f"original={original_length}, final={len(unique_content)}"
        )

        return unique_content

    def _split_into_blocks(self, markdown: str) -> List[Block]:
        """Split markdown into content blocks for comparison."""
        blocks = []

        # Split on double newlines (paragraph boundaries) and headers
        raw_blocks = re.split(r'\n\n+|\n(?=#{1,3}\s)', markdown)

        for raw_text in raw_blocks:
            raw_text = raw_text.strip()

            # Skip tiny blocks
            if len(raw_text) < self.MIN_BLOCK_SIZE:
                continue

            # Split large blocks
            if len(raw_text) > self.MAX_BLOCK_SIZE:
                # Split on single newlines for large blocks
                sub_blocks = raw_text.split('\n')
                current_chunk = []
                current_size = 0

                for line in sub_blocks:
                    if current_size + len(line) > self.MAX_BLOCK_SIZE and current_chunk:
                        blocks.append(self._create_block('\n'.join(current_chunk)))
                        current_chunk = [line]
                        current_size = len(line)
                    else:
                        current_chunk.append(line)
                        current_size += len(line)

                if current_chunk:
                    blocks.append(self._create_block('\n'.join(current_chunk)))
            else:
                blocks.append(self._create_block(raw_text))

        return blocks

    def _create_block(self, raw_text: str) -> Block:
        """Create a Block object with normalized text and hash."""
        normalized = self._normalize_text(raw_text)
        block_hash = self._hash_text(normalized)

        return Block(
            raw_text=raw_text,
            normalized_text=normalized,
            block_hash=block_hash,
            char_count=len(raw_text),
            word_count=len(raw_text.split()),
            link_count=len(re.findall(r'\[([^\]]+)\]\(([^\)]+)\)', raw_text)),
            has_price=bool(re.search(r'\$[\d,]+|\d+[,.]?\d*\s*(?:USD|EUR|GBP)', raw_text)),
            has_specs=bool(re.search(
                r'\b(?:length|beam|draft|LOA|displacement|engine|hull|sail|year|feet|ft)\b',
                raw_text, re.IGNORECASE
            ))
        )

    def _normalize_text(self, text: str) -> str:
        """
        Normalize text for comparison.
        Removes elements that vary per listing (numbers, URLs, specific values)
        so that template blocks match across pages.
        """
        normalized = text.lower()

        # Remove prices (vary per listing)
        normalized = re.sub(r'\$[\d,]+(?:\.\d{2})?', '[PRICE]', normalized)
        normalized = re.sub(r'[\d,]+\s*(?:usd|eur|gbp)', '[PRICE]', normalized, flags=re.IGNORECASE)

        # Remove years (vary per listing)
        normalized = re.sub(r'\b(19|20)\d{2}\b', '[YEAR]', normalized)

        # Remove dimensions (vary per listing)
        normalized = re.sub(r'\b\d+[\'"]\s*\d*[\'"]?', '[DIM]', normalized)  # 32' 6"
        normalized = re.sub(r'\b\d+(?:\.\d+)?\s*(?:ft|feet|meters?|m)\b', '[DIM]', normalized, flags=re.IGNORECASE)

        # Remove URLs (vary per listing)
        normalized = re.sub(r'https?://[^\s\)]+', '[URL]', normalized)
        normalized = re.sub(r'\[([^\]]+)\]\([^\)]+\)', r'[LINK:\1]', normalized)

        # Remove phone numbers
        normalized = re.sub(r'[\d\-\.\(\)\s]{10,}', '[PHONE]', normalized)

        # Remove email addresses
        normalized = re.sub(r'[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}', '[EMAIL]', normalized)

        # Collapse whitespace
        normalized = re.sub(r'\s+', ' ', normalized).strip()

        return normalized

    def _hash_text(self, text: str) -> str:
        """Create a hash of normalized text."""
        return hashlib.md5(text.encode('utf-8')).hexdigest()[:16]

    def _is_template_block(self, block: Block, fingerprint: TemplateFingerprint, threshold: float) -> bool:
        """
        Determine if a block is template content.

        Template blocks:
        - Appear on many pages (high frequency)
        - Are link-heavy (navigation)
        - Don't contain listing-specific info (price, specs)
        """
        # Cold start: no fingerprint data yet, can't determine template
        if fingerprint.pages_seen == 0:
            # Use heuristics for cold start
            # High link density = likely navigation
            if block.link_count >= 5 and block.link_count > block.word_count / 10:
                return True
            # Otherwise keep everything
            return False

        # Check frequency in fingerprint
        freq = fingerprint.block_frequencies.get(block.block_hash, 0) / fingerprint.pages_seen

        if freq >= threshold:
            # High frequency = template
            # BUT: protect blocks with listing content even if common structure
            if block.has_price and block.has_specs:
                # This looks like a real listing, keep it even if structure is common
                return False
            if block.has_specs:
                # Spec tables (displacement, beam, draft, etc.) share the same label
                # structure across pages but contain unique values - keep them
                return False
            return True

        return False

    async def _get_fingerprint(self, domain: str) -> TemplateFingerprint:
        """Get or create template fingerprint for domain."""
        # Try Redis first
        if self.redis:
            try:
                key = f"template:{domain}"
                data = await self._redis_get(key)
                if data:
                    fingerprint = TemplateFingerprint.from_dict(json.loads(data))

                    # Check TTL
                    age_days = (time.time() - fingerprint.last_updated) / 86400
                    if age_days > self.FINGERPRINT_TTL_DAYS:
                        logger.info(f"Fingerprint for {domain} expired, resetting")
                        return TemplateFingerprint(domain=domain)

                    return fingerprint
            except Exception as e:
                logger.warning(f"Redis error getting fingerprint: {e}")

        # Try memory cache
        if domain in self._memory_cache:
            return self._memory_cache[domain]

        # New domain
        return TemplateFingerprint(domain=domain)

    async def _update_fingerprint(self, domain: str, fingerprint: TemplateFingerprint, blocks: List[Block]) -> None:
        """Update fingerprint with blocks from current page."""
        fingerprint.pages_seen += 1
        fingerprint.last_updated = time.time()

        for block in blocks:
            # Update frequency
            current_count = fingerprint.block_frequencies.get(block.block_hash, 0)
            fingerprint.block_frequencies[block.block_hash] = current_count + 1

            # Store sample text (first 100 chars) for debugging
            if block.block_hash not in fingerprint.block_samples:
                fingerprint.block_samples[block.block_hash] = block.raw_text[:100]

        # Prune old/rare blocks if we have too many
        if len(fingerprint.block_frequencies) > self.MAX_BLOCKS_STORED:
            # Keep only the most frequent blocks
            sorted_blocks = sorted(
                fingerprint.block_frequencies.items(),
                key=lambda x: x[1],
                reverse=True
            )[:self.MAX_BLOCKS_STORED]
            fingerprint.block_frequencies = dict(sorted_blocks)
            fingerprint.block_samples = {
                h: fingerprint.block_samples[h]
                for h in fingerprint.block_frequencies
                if h in fingerprint.block_samples
            }

        # Store in Redis
        if self.redis:
            try:
                key = f"template:{domain}"
                await self._redis_set(key, json.dumps(fingerprint.to_dict()))
            except Exception as e:
                logger.warning(f"Redis error storing fingerprint: {e}")

        # Always update memory cache
        self._memory_cache[domain] = fingerprint

    async def _redis_get(self, key: str) -> Optional[str]:
        """Get value from Redis, handling both sync and async clients."""
        if not self.redis:
            return None
        try:
            if hasattr(self.redis, 'get'):
                result = self.redis.get(key)
                # Handle coroutine if async
                if hasattr(result, '__await__'):
                    result = await result
                return result
        except Exception as e:
            logger.warning(f"Redis get error: {e}")
        return None

    async def _redis_set(self, key: str, value: str) -> None:
        """Set value in Redis, handling both sync and async clients."""
        if not self.redis:
            return
        try:
            if hasattr(self.redis, 'set'):
                result = self.redis.set(key, value, ex=self.FINGERPRINT_TTL_DAYS * 86400)
                # Handle coroutine if async
                if hasattr(result, '__await__'):
                    await result
        except Exception as e:
            logger.warning(f"Redis set error: {e}")

    def _reconstruct_content(self, blocks: List[Block]) -> str:
        """Reconstruct markdown from blocks."""
        return '\n\n'.join(block.raw_text for block in blocks)

    def _minimal_clean(self, markdown: str) -> str:
        """Minimal fallback cleaning when template detection can't be used."""
        # Just remove obvious footer markers
        footer_markers = [
            r'\n\s*Copyright\s+©\s*\d{4}.*',
            r'\n\s*©\s*\d{4}.*',
            r'\n\s*All [Rr]ights [Rr]eserved.*',
        ]
        for marker in footer_markers:
            markdown = re.sub(marker, '', markdown, flags=re.IGNORECASE | re.DOTALL)

        return markdown.strip()

    def get_stats(self, domain: str) -> Optional[Dict]:
        """Get template statistics for a domain (for debugging)."""
        if domain in self._memory_cache:
            fp = self._memory_cache[domain]
            return {
                'domain': domain,
                'pages_seen': fp.pages_seen,
                'blocks_tracked': len(fp.block_frequencies),
                'last_updated': fp.last_updated,
                'top_blocks': sorted(
                    [(h, c, fp.block_samples.get(h, '')[:50])
                     for h, c in fp.block_frequencies.items()],
                    key=lambda x: x[1],
                    reverse=True
                )[:10]
            }
        return None


# Singleton instance
_detector_instance: Optional[TemplateDetector] = None


def get_template_detector(redis_client=None) -> TemplateDetector:
    """Get or create singleton TemplateDetector instance."""
    global _detector_instance

    if _detector_instance is None:
        _detector_instance = TemplateDetector(redis_client)
    elif redis_client and _detector_instance.redis is None:
        # Update with Redis client if provided later
        _detector_instance.redis = redis_client

    return _detector_instance
