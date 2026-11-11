#!/usr/bin/env python3
"""
Script to Index Existing Boat Data into Qdrant Vector Database

This script fetches existing boat listings from the ASP.NET backend API
and indexes them into Qdrant using the VectorService. It supports:
- Batch processing for efficiency
- Parallel embedding generation via local LLM server
- Progress tracking with console output
- Error handling and retry logic
- Command line arguments for flexibility

Usage:
 python scripts/index_existing_data.py
 python scripts/index_existing_data.py --batch-size 50 --limit 1000
 python scripts/index_existing_data.py --skip-listings # Index only specs
 python scripts/index_existing_data.py --skip-specs # Index only listings
"""

import asyncio
import argparse
import os
import sys
import logging
from pathlib import Path
from typing import List, Dict, Any, Optional
from datetime import datetime, timezone
import httpx

# Add parent directory to path for imports
sys.path.insert(0, str(Path(__file__).parent.parent))


def _get_ssl_verify_setting() -> bool:
    """
    Get SSL verification setting based on environment.

    SECURITY: SSL verification is ENABLED by default in production.
    Only disable in development environments for self-signed certificates.
    """
    environment = os.environ.get('ENVIRONMENT', 'development').lower()
    is_development = environment in ('development', 'dev', 'local')

    if not is_development:
        return True

    ssl_verify_override = os.environ.get('SSL_VERIFY', '').lower()
    if ssl_verify_override in ('true', '1', 'yes'):
        return True

    return False

from services.vector_service import get_vector_service, initialize_vector_service
from config import config

# Setup logging
logging.basicConfig(
    level=logging.INFO,
    format='%(asctime)s - %(name)s - %(levelname)s - %(message)s'
)
logger = logging.getLogger(__name__)


class IndexingStats:
    """Track indexing statistics"""

    def __init__(self):
        self.listings_total = 0
        self.listings_indexed = 0
        self.listings_failed = 0
        self.specs_total = 0
        self.specs_indexed = 0
        self.specs_failed = 0
        self.start_time = datetime.now(timezone.utc)
        self.errors: List[str] = []

    def add_listing_success(self):
        self.listings_indexed += 1

    def add_listing_failure(self, error: str):
        self.listings_failed += 1
        self.errors.append(f"Listing error: {error}")

    def add_spec_success(self):
        self.specs_indexed += 1

    def add_spec_failure(self, error: str):
        self.specs_failed += 1
        self.errors.append(f"Spec error: {error}")

    def print_summary(self):
        """Log final statistics summary"""
        elapsed = (datetime.now(timezone.utc) - self.start_time).total_seconds()

        logger.info("=" * 80)
        logger.info("INDEXING SUMMARY")
        logger.info("=" * 80)
        logger.info(f"Duration: {elapsed:.2f} seconds")
        logger.info("Boat Listings:")
        logger.info(f"  Total:   {self.listings_total}")
        logger.info(f"  Indexed: {self.listings_indexed}")
        logger.info(f"  Failed:  {self.listings_failed}")

        logger.info("Boat Specifications:")
        logger.info(f"  Total:   {self.specs_total}")
        logger.info(f"  Indexed: {self.specs_indexed}")
        logger.info(f"  Failed:  {self.specs_failed}")

        total_indexed = self.listings_indexed + self.specs_indexed
        total_items = self.listings_total + self.specs_total

        if total_items > 0:
            success_rate = (total_indexed / total_items) * 100
            logger.info(f"Overall Success Rate: {success_rate:.1f}%")

        if elapsed > 0:
            items_per_second = total_indexed / elapsed
            logger.info(f"Indexing Rate: {items_per_second:.2f} items/second")

        if self.errors:
            logger.warning(f"Errors ({len(self.errors)} total):")
            # Show first 10 errors
            for error in self.errors[:10]:
                logger.warning(f"  - {error}")
            if len(self.errors) > 10:
                logger.warning(f"  ... and {len(self.errors) - 10} more errors")

        logger.info("=" * 80)


class DataIndexer:
    """Main indexer class for boat data"""

    def __init__(
        self,
        batch_size: int = 100,
        limit: Optional[int] = None,
        skip_listings: bool = False,
        skip_specs: bool = False,
        max_parallel_embeddings: int = 10
    ):
        self.batch_size = batch_size
        self.limit = limit
        self.skip_listings = skip_listings
        self.skip_specs = skip_specs
        self.max_parallel_embeddings = max_parallel_embeddings

        self.vector_service = None
        self.aspnet_base_url = config.get('ASPNET_BASE_URL')
        self.api_key = config.get('PYTHON_SCRAPER_API_KEY')

        self.stats = IndexingStats()

        # HTTP client for ASP.NET API
        self.http_client: Optional[httpx.AsyncClient] = None

    async def initialize(self):
        """Initialize services"""
        logger.info("Initializing services...")

        # Initialize vector service
        success = await initialize_vector_service()
        if not success:
            logger.error("Failed to initialize vector service")
            raise Exception("Vector service initialization failed")

        self.vector_service = get_vector_service()

        # Log vector service mode
        logger.info(f"Vector service running in {self.vector_service.mode.upper()} mode")

        # Initialize HTTP client for ASP.NET API
        # SECURITY: Use environment-based SSL verification
        self.http_client = httpx.AsyncClient(
            verify=_get_ssl_verify_setting(),
            timeout=httpx.Timeout(connect=5.0, read=30.0, write=10.0, pool=10.0),
            headers={
                "X-API-Key": self.api_key,
                "Accept": "application/json"
            }
        )

        logger.info("Services initialized successfully")

    async def cleanup(self):
        """Cleanup resources"""
        if self.http_client:
            await self.http_client.aclose()

        if self.vector_service:
            await self.vector_service.cleanup()

    async def fetch_boat_listings(self, offset: int = 0, limit: int = 100) -> List[Dict[str, Any]]:
        """
        Fetch boat listings from ASP.NET backend API

        Args:
        offset: Starting offset for pagination
        limit: Number of items to fetch

        Returns:
        List of boat listing dictionaries
        """
        try:
            # Construct API endpoint URL
            url = f"{self.aspnet_base_url}/api/boats"
            params = {
                "offset": offset,
                "limit": limit
            }

            logger.debug(f"Fetching boat listings: offset={offset}, limit={limit}")

            response = await self.http_client.get(url, params=params)
            response.raise_for_status()

            data = response.json()

            # Handle different response formats
            if isinstance(data, list):
                listings = data
            elif isinstance(data, dict) and 'items' in data:
                listings = data['items']
            elif isinstance(data, dict) and 'data' in data:
                listings = data['data']
            else:
                listings = [data]

            logger.info(f"Fetched {len(listings)} boat listings")
            return listings

        except httpx.HTTPStatusError as e:
            logger.error(f"HTTP error fetching boat listings: {e.response.status_code}")
            if e.response.status_code == 404:
                logger.warning("Boat listings endpoint not found - API may not be available")
            return []
        except Exception as e:
            logger.error(f"Error fetching boat listings: {e}")
            return []

    async def fetch_boat_specs(self, offset: int = 0, limit: int = 100) -> List[Dict[str, Any]]:
        """
        Fetch boat specifications from ASP.NET backend API

        Args:
        offset: Starting offset for pagination
        limit: Number of items to fetch

        Returns:
        List of boat specification dictionaries
        """
        try:
            # Construct API endpoint URL
            url = f"{self.aspnet_base_url}/api/boats/specifications"
            params = {
                "offset": offset,
                "limit": limit
            }

            logger.debug(f"Fetching boat specs: offset={offset}, limit={limit}")

            response = await self.http_client.get(url, params=params)
            response.raise_for_status()

            data = response.json()

            # Handle different response formats
            if isinstance(data, list):
                specs = data
            elif isinstance(data, dict) and 'items' in data:
                specs = data['items']
            elif isinstance(data, dict) and 'data' in data:
                specs = data['data']
            else:
                specs = [data]

            logger.info(f"Fetched {len(specs)} boat specifications")
            return specs

        except httpx.HTTPStatusError as e:
            logger.error(f"HTTP error fetching boat specs: {e.response.status_code}")
            if e.response.status_code == 404:
                logger.warning("Boat specs endpoint not found - API may not be available")
            return []
        except Exception as e:
            logger.error(f"Error fetching boat specs: {e}")
            return []

    async def index_listing_batch(self, listings: List[Dict[str, Any]]):
        """
        Index a batch of boat listings with parallel embedding generation

        Args:
        listings: List of boat listing dictionaries
        """
        # Create tasks for parallel processing
        tasks = []
        semaphore = asyncio.Semaphore(self.max_parallel_embeddings)

        async def index_single_listing(listing: Dict[str, Any]):
            async with semaphore:
                try:
                    # Extract URL (required field)
                    url = listing.get('url') or listing.get('source_url') or listing.get('listingUrl', '')

                    if not url:
                        logger.warning(f"Skipping listing without URL: {listing.get('id', 'unknown')}")
                        self.stats.add_listing_failure("Missing URL")
                        return

                    # Index the listing
                    success = await self.vector_service.store_listing_embedding(
                        listing_data=listing,
                        url=url
                    )

                    if success:
                        self.stats.add_listing_success()
                        logger.debug(f"Indexed listing: {url}")
                    else:
                        self.stats.add_listing_failure(f"Failed to index: {url}")

                except Exception as e:
                    logger.error(f"Error indexing listing: {e}")
                    self.stats.add_listing_failure(str(e))

        # Create tasks for all listings
        for listing in listings:
            tasks.append(index_single_listing(listing))

        # Execute in parallel with controlled concurrency
        await asyncio.gather(*tasks, return_exceptions=True)

    async def index_spec_batch(self, specs: List[Dict[str, Any]]):
        """
        Index a batch of boat specifications with parallel embedding generation

        Args:
        specs: List of boat specification dictionaries
        """
        # Create tasks for parallel processing
        tasks = []
        semaphore = asyncio.Semaphore(self.max_parallel_embeddings)

        async def index_single_spec(spec: Dict[str, Any]):
            async with semaphore:
                try:
                    # Extract boat_id (required field)
                    boat_id = spec.get('boat_id') or spec.get('id') or spec.get('boatId', '')

                    if not boat_id:
                        logger.warning(f"Skipping spec without boat_id: {spec.get('make', '')} {spec.get('model', '')}")
                        self.stats.add_spec_failure("Missing boat_id")
                        return

                    # Convert to string if numeric
                    boat_id = str(boat_id)

                    # Index the specification
                    success = await self.vector_service.store_boat_spec_embedding(
                        spec_data=spec,
                        boat_id=boat_id
                    )

                    if success:
                        self.stats.add_spec_success()
                        logger.debug(f"Indexed spec: {spec.get('make', '')} {spec.get('model', '')} ({boat_id})")
                    else:
                        self.stats.add_spec_failure(f"Failed to index: {boat_id}")

                except Exception as e:
                    logger.error(f"Error indexing spec: {e}")
                    self.stats.add_spec_failure(str(e))

        # Create tasks for all specs
        for spec in specs:
            tasks.append(index_single_spec(spec))

        # Execute in parallel with controlled concurrency
        await asyncio.gather(*tasks, return_exceptions=True)

    async def index_all_listings(self):
        """Index all boat listings from ASP.NET backend"""
        if self.skip_listings:
            logger.info("Skipping boat listings (--skip-listings flag set)")
            return

        logger.info("Starting boat listings indexing...")

        offset = 0
        total_fetched = 0

        while True:
            # Check if we've reached the limit
            if self.limit and total_fetched >= self.limit:
                logger.info(f"Reached limit of {self.limit} listings")
                break

            # Calculate batch size (don't exceed limit)
            batch_size = self.batch_size
            if self.limit:
                remaining = self.limit - total_fetched
                batch_size = min(batch_size, remaining)

            # Fetch batch
            listings = await self.fetch_boat_listings(offset, batch_size)

            if not listings:
                logger.info("No more listings to fetch")
                break

            self.stats.listings_total += len(listings)
            total_fetched += len(listings)

            # Index batch
            logger.info(f"Indexing batch of {len(listings)} listings (offset: {offset}, total: {total_fetched})")
            await self.index_listing_batch(listings)

            # Progress update
            logger.info(f"Progress: {self.stats.listings_indexed}/{self.stats.listings_total} indexed, {self.stats.listings_failed} failed")

            # Check if we got fewer results than requested (last page)
            if len(listings) < batch_size:
                logger.info("Reached last page of listings")
                break

            offset += batch_size

        logger.info(f"Finished indexing boat listings: {self.stats.listings_indexed} indexed, {self.stats.listings_failed} failed")

    async def index_all_specs(self):
        """Index all boat specifications from ASP.NET backend"""
        if self.skip_specs:
            logger.info("Skipping boat specifications (--skip-specs flag set)")
            return

        logger.info("Starting boat specifications indexing...")

        offset = 0
        total_fetched = 0

        while True:
            # Check if we've reached the limit
            if self.limit and total_fetched >= self.limit:
                logger.info(f"Reached limit of {self.limit} specifications")
                break

            # Calculate batch size (don't exceed limit)
            batch_size = self.batch_size
            if self.limit:
                remaining = self.limit - total_fetched
                batch_size = min(batch_size, remaining)

            # Fetch batch
            specs = await self.fetch_boat_specs(offset, batch_size)

            if not specs:
                logger.info("No more specifications to fetch")
                break

            self.stats.specs_total += len(specs)
            total_fetched += len(specs)

            # Index batch
            logger.info(f"Indexing batch of {len(specs)} specs (offset: {offset}, total: {total_fetched})")
            await self.index_spec_batch(specs)

            # Progress update
            logger.info(f"Progress: {self.stats.specs_indexed}/{self.stats.specs_total} indexed, {self.stats.specs_failed} failed")

            # Check if we got fewer results than requested (last page)
            if len(specs) < batch_size:
                logger.info("Reached last page of specifications")
                break

            offset += batch_size

        logger.info(f"Finished indexing boat specs: {self.stats.specs_indexed} indexed, {self.stats.specs_failed} failed")

    async def run(self):
        """Main execution method"""
        try:
            logger.info("=" * 80)
            logger.info("BOAT DATA INDEXING SCRIPT")
            logger.info("=" * 80)
            logger.info("Configuration:")
            logger.info(f"  Batch size: {self.batch_size}")
            logger.info(f"  Limit: {self.limit or 'No limit'}")
            logger.info(f"  Max parallel embeddings: {self.max_parallel_embeddings}")
            logger.info(f"  ASP.NET API: {self.aspnet_base_url}")
            logger.info(f"  Skip listings: {self.skip_listings}")
            logger.info(f"  Skip specs: {self.skip_specs}")
            logger.info("=" * 80)

            # Initialize services
            await self.initialize()

            # Index listings
            await self.index_all_listings()

            # Index specifications
            await self.index_all_specs()

            # Print summary
            self.stats.print_summary()

        except KeyboardInterrupt:
            logger.info("\nIndexing interrupted by user")
            self.stats.print_summary()
        except Exception as e:
            logger.error(f"Fatal error during indexing: {e}", exc_info=True)
            self.stats.print_summary()
            raise
        finally:
            await self.cleanup()


def parse_args():
    """Parse command line arguments"""
    parser = argparse.ArgumentParser(
        description="Index existing boat data into Qdrant vector database",
        formatter_class=argparse.RawDescriptionHelpFormatter,
 epilog="""
 Examples:
 # Index all data with default settings
 python scripts/index_existing_data.py

 # Index with custom batch size
 python scripts/index_existing_data.py --batch-size 50

 # Index only first 1000 items
 python scripts/index_existing_data.py --limit 1000

 # Index only listings (skip specifications)
 python scripts/index_existing_data.py --skip-specs

 # Index only specifications (skip listings)
 python scripts/index_existing_data.py --skip-listings

 # Increase parallelism for faster indexing
 python scripts/index_existing_data.py --max-parallel 20
 """
    )

    parser.add_argument(
        '--batch-size',
        type=int,
        default=100,
        help='Number of items to fetch per batch (default: 100)'
    )

    parser.add_argument(
        '--limit',
        type=int,
        default=None,
        help='Maximum number of items to index (default: no limit)'
    )

    parser.add_argument(
        '--skip-listings',
        action='store_true',
        help='Skip indexing boat listings'
    )

    parser.add_argument(
        '--skip-specs',
        action='store_true',
        help='Skip indexing boat specifications'
    )

    parser.add_argument(
        '--max-parallel',
        type=int,
        default=10,
        help='Maximum parallel embedding generations (default: 10)'
    )

    parser.add_argument(
        '--verbose',
        action='store_true',
        help='Enable verbose debug logging'
    )

    return parser.parse_args()


async def main():
    """Main entry point"""
    args = parse_args()

    # Set log level based on verbose flag
    if args.verbose:
        logging.getLogger().setLevel(logging.DEBUG)
        logger.setLevel(logging.DEBUG)

    # Validate arguments
    if args.skip_listings and args.skip_specs:
        logger.error("Cannot skip both listings and specs - nothing to index!")
        sys.exit(1)

    # Create and run indexer
    indexer = DataIndexer(
        batch_size=args.batch_size,
        limit=args.limit,
        skip_listings=args.skip_listings,
        skip_specs=args.skip_specs,
        max_parallel_embeddings=args.max_parallel
    )

    await indexer.run()


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        logger.info("\nScript terminated by user")
        sys.exit(0)
    except Exception as e:
        logger.error(f"Script failed: {e}", exc_info=True)
        sys.exit(1)
