"""
Boat Knowledge Tools for LLM Tool Calling

Specialized tools for searching boat-specific knowledge sources:
- Sailing forums (CruisersForum, SailNet, Sailing Anarchy)
- Boat reviews (Practical Sailor, Sail Magazine, Good Old Boat)
- Manufacturer information
- Historical boat data
"""

import asyncio
import logging
from dataclasses import dataclass
from typing import List, Dict, Any, Optional
from datetime import datetime

from .web_search import get_web_search_tool

logger = logging.getLogger(__name__)


@dataclass
class ForumPost:
    """A sailing forum post result"""
    title: str
    url: str
    snippet: str
    forum_name: str
    date: Optional[str] = None
    author: Optional[str] = None
    reply_count: Optional[int] = None


@dataclass
class BoatReview:
    """A boat review result"""
    title: str
    url: str
    snippet: str
    publication: str
    review_type: str
    date: Optional[str] = None
    rating: Optional[float] = None


class SailingForumsSearchTool:
    """
    Search tool for sailing community forums.

    Targets popular sailing forums:
    - CruisersForum.com - Blue water cruising community
    - SailNet.com - General sailing discussion
    - SailingAnarchy.com - Performance sailing and racing
    - GoodOldBoat.com - Classic boats and restoration
    """

    FORUMS = {
        "cruisersforum": {
            "name": "Cruisers Forum",
            "domain": "cruisersforum.com",
            "focus": "blue water cruising, liveaboard, long-distance sailing"
        },
        "sailnet": {
            "name": "SailNet",
            "domain": "sailnet.com",
            "focus": "general sailing, boat ownership, technical discussions"
        },
        "sailinganarchy": {
            "name": "Sailing Anarchy",
            "domain": "sailinganarchy.com",
            "focus": "racing, performance sailing, boat design"
        },
        "goodoldboat": {
            "name": "Good Old Boat",
            "domain": "goodoldboat.com",
            "focus": "classic boats, restoration, older sailboats"
        }
    }

    def __init__(self):
        self.web_search = get_web_search_tool()

    async def search(
        self,
        boat_make: str,
        boat_model: str,
        topic: Optional[str] = None,
        forums: Optional[List[str]] = None,
        num_results: int = 8
    ) -> Dict[str, Any]:
        """
        Search sailing forums for boat discussions.

        Args:
        boat_make: Boat manufacturer
        boat_model: Boat model
        topic: Optional topic focus (e.g., 'problems', 'upgrades', 'blue water')
        forums: List of forum keys to search (default: all)
        num_results: Total results across all forums

        Returns:
        Dict with forum search results
        """
        start_time = datetime.now()
        target_forums = forums or list(self.FORUMS.keys())
        all_results = []

        # Build search query
        base_query = f"{boat_make} {boat_model}"
        if topic:
            base_query += f" {topic}"

        # Search each forum
        results_per_forum = max(2, num_results // len(target_forums))

        tasks = []
        for forum_key in target_forums:
            if forum_key in self.FORUMS:
                forum_info = self.FORUMS[forum_key]
                tasks.append(self._search_forum(base_query, forum_info, results_per_forum))

        forum_results = await asyncio.gather(*tasks, return_exceptions=True)

        # Collect and sort results
        for result in forum_results:
            if isinstance(result, Exception):
                logger.error(f"Forum search error: {result}")
                continue
            if result:
                all_results.extend(result)

        # Sort by relevance and limit
        all_results.sort(key=lambda x: x.get('relevance_score', 0), reverse=True)
        all_results = all_results[:num_results]

        search_time = (datetime.now() - start_time).total_seconds() * 1000

        return {
            "success": len(all_results) > 0,
            "query": base_query,
            "topic": topic,
            "forums_searched": [self.FORUMS[f]["name"] for f in target_forums if f in self.FORUMS],
            "results": all_results,
            "total_results": len(all_results),
            "search_time_ms": search_time
        }

    async def _search_forum(
        self,
        query: str,
        forum_info: Dict[str, str],
        num_results: int
    ) -> List[Dict[str, Any]]:
        """Search a single forum"""
        try:
            response = await self.web_search.search(
                query=query,
                num_results=num_results,
                site_filter=forum_info["domain"]
            )

            results = []
            for r in response.results:
                results.append({
                    "title": r.title,
                    "url": r.url,
                    "snippet": r.snippet,
                    "forum_name": forum_info["name"],
                    "forum_focus": forum_info["focus"],
                    "relevance_score": r.relevance_score
                })

            return results

        except Exception as e:
            logger.error(f"Error searching {forum_info['name']}: {e}")
            return []


class BoatReviewsSearchTool:
    """
    Search tool for professional boat reviews.

    Targets sailing publications:
    - Practical Sailor - Technical reviews and boat tests
    - Sail Magazine - General sailing content and reviews
    - Cruising World - Cruising boat reviews
    - Yachting World - International coverage
    - Good Old Boat - Used boat reviews
    """

    PUBLICATIONS = {
        "practical_sailor": {
            "name": "Practical Sailor",
            "domain": "practical-sailor.com",
            "focus": "technical reviews, gear tests, used boat analysis"
        },
        "sail_magazine": {
            "name": "Sail Magazine",
            "domain": "sailmagazine.com",
            "focus": "new boat reviews, sailing lifestyle"
        },
        "cruising_world": {
            "name": "Cruising World",
            "domain": "cruisingworld.com",
            "focus": "cruising boats, bluewater sailing"
        },
        "yachting_world": {
            "name": "Yachting World",
            "domain": "yachtingworld.com",
            "focus": "international reviews, racing and cruising"
        },
        "good_old_boat": {
            "name": "Good Old Boat",
            "domain": "goodoldboat.com",
            "focus": "classic boats, used boat buyer's guide"
        },
        "sailing_today": {
            "name": "Sailing Today",
            "domain": "sailingtoday.co.uk",
            "focus": "UK market, practical sailing"
        }
    }

    REVIEW_TYPES = {
        "full_review": "full review test sail",
        "comparison": "comparison comparo vs versus",
        "used_boat": "used boat buyers guide secondhand",
        "sea_trial": "sea trial test sail performance",
        "owner_survey": "owner survey feedback experience"
    }

    def __init__(self):
        self.web_search = get_web_search_tool()

    async def search(
        self,
        boat_make: str,
        boat_model: str,
        review_type: Optional[str] = None,
        publications: Optional[List[str]] = None,
        num_results: int = 5
    ) -> Dict[str, Any]:
        """
        Search for professional boat reviews.

        Args:
        boat_make: Boat manufacturer
        boat_model: Boat model
        review_type: Type of review (full_review, comparison, used_boat, sea_trial, owner_survey)
        publications: List of publication keys (default: all)
        num_results: Number of results

        Returns:
        Dict with review search results
        """
        start_time = datetime.now()
        target_pubs = publications or list(self.PUBLICATIONS.keys())
        all_results = []

        # Build search query
        base_query = f"{boat_make} {boat_model} review"
        if review_type and review_type in self.REVIEW_TYPES:
            base_query += f" {self.REVIEW_TYPES[review_type]}"

        # Search each publication
        results_per_pub = max(1, num_results // len(target_pubs))

        tasks = []
        for pub_key in target_pubs:
            if pub_key in self.PUBLICATIONS:
                pub_info = self.PUBLICATIONS[pub_key]
                tasks.append(self._search_publication(base_query, pub_info, results_per_pub, review_type))

        pub_results = await asyncio.gather(*tasks, return_exceptions=True)

        # Collect results
        for result in pub_results:
            if isinstance(result, Exception):
                logger.error(f"Publication search error: {result}")
                continue
            if result:
                all_results.extend(result)

        # Sort by relevance
        all_results.sort(key=lambda x: x.get('relevance_score', 0), reverse=True)
        all_results = all_results[:num_results]

        search_time = (datetime.now() - start_time).total_seconds() * 1000

        return {
            "success": len(all_results) > 0,
            "query": base_query,
            "review_type": review_type,
            "publications_searched": [self.PUBLICATIONS[p]["name"] for p in target_pubs if p in self.PUBLICATIONS],
            "results": all_results,
            "total_results": len(all_results),
            "search_time_ms": search_time
        }

    async def _search_publication(
        self,
        query: str,
        pub_info: Dict[str, str],
        num_results: int,
        review_type: Optional[str]
    ) -> List[Dict[str, Any]]:
        """Search a single publication"""
        try:
            response = await self.web_search.search(
                query=query,
                num_results=num_results,
                site_filter=pub_info["domain"]
            )

            results = []
            for r in response.results:
                results.append({
                    "title": r.title,
                    "url": r.url,
                    "snippet": r.snippet,
                    "publication": pub_info["name"],
                    "publication_focus": pub_info["focus"],
                    "review_type": review_type or "general",
                    "relevance_score": r.relevance_score
                })

            return results

        except Exception as e:
            logger.error(f"Error searching {pub_info['name']}: {e}")
            return []


class ManufacturerInfoTool:
    """
    Search tool for manufacturer information.

    Finds official specifications, brochures, and documentation from:
    - Manufacturer websites
    - Dealer networks
    - Archived brochures and documentation
    """

    # Major sailboat manufacturers and their domains
    MANUFACTURERS = {
        "beneteau": ["beneteau.com", "beneteauamerica.com"],
        "catalina": ["catalinayachts.com"],
        "hunter": ["marinemax.com/hunteryachts", "huntermarine.com"],
        "jeanneau": ["jeanneau.com", "jeanneauamerica.com"],
        "bavaria": ["bavariayachts.com"],
        "dufour": ["dufour-yachts.com"],
        "hanse": ["hanseyachts.com"],
        "lagoon": ["cata-lagoon.com"],
        "fountaine pajot": ["fountaine-pajot.com"],
        "island packet": ["ipy.com"],
        "tartan": ["tartanyachts.com"],
        "sabre": ["sabreyachts.com"],
        "hylas": ["hylasyachts.com"],
        "hallberg-rassy": ["hallberg-rassy.com"],
        "oyster": ["oysteryachts.com"],
        "swan": ["nautorswan.com"],
        "x-yachts": ["x-yachts.com"],
        "j boats": ["jboats.com"],
        "c&c": ["c-cyachts.com"]
    }

    INFO_TYPES = {
        "specifications": "specifications specs technical data",
        "brochure": "brochure pdf catalog",
        "options": "options equipment packages",
        "history": "history production years built",
        "dealer": "dealer authorized sales network"
    }

    def __init__(self):
        self.web_search = get_web_search_tool()

    async def search(
        self,
        boat_make: str,
        boat_model: str,
        info_type: Optional[str] = None,
        num_results: int = 5
    ) -> Dict[str, Any]:
        """
        Search for manufacturer information.

        Args:
        boat_make: Boat manufacturer
        boat_model: Boat model
        info_type: Type of info (specifications, brochure, options, history, dealer)
        num_results: Number of results

        Returns:
        Dict with manufacturer info search results
        """
        start_time = datetime.now()
        all_results = []

        # Build search query
        base_query = f"{boat_make} {boat_model}"
        if info_type and info_type in self.INFO_TYPES:
            base_query += f" {self.INFO_TYPES[info_type]}"
        else:
            base_query += " specifications official"

        # Try manufacturer-specific search first
        make_lower = boat_make.lower()
        manufacturer_domains = None
        for mfr_key, domains in self.MANUFACTURERS.items():
            if mfr_key in make_lower or make_lower in mfr_key:
                manufacturer_domains = domains
                break

        # Search manufacturer sites if known
        if manufacturer_domains:
            for domain in manufacturer_domains[:2]:  # Limit to 2 domains
                response = await self.web_search.search(
                    query=f"{boat_model} {self.INFO_TYPES.get(info_type, 'specifications')}",
                    num_results=2,
                    site_filter=domain
                )
                for r in response.results:
                    all_results.append({
                        "title": r.title,
                        "url": r.url,
                        "snippet": r.snippet,
                        "source_type": "manufacturer_official",
                        "info_type": info_type or "general",
                        "relevance_score": r.relevance_score + 0.2  # Boost official sources
                    })

        # Also search general web for additional sources
        response = await self.web_search.search(
            query=base_query,
            num_results=num_results
        )
        for r in response.results:
            # Check if this is a known manufacturer domain
            is_official = any(
                domain in r.url
                for domains in self.MANUFACTURERS.values()
                for domain in domains
            )
            all_results.append({
                "title": r.title,
                "url": r.url,
                "snippet": r.snippet,
                "source_type": "manufacturer_official" if is_official else "third_party",
                "info_type": info_type or "general",
                "relevance_score": r.relevance_score + (0.1 if is_official else 0)
            })

        # Sort and deduplicate
        seen_urls = set()
        unique_results = []
        for r in sorted(all_results, key=lambda x: x.get('relevance_score', 0), reverse=True):
            if r['url'] not in seen_urls:
                seen_urls.add(r['url'])
                unique_results.append(r)

        unique_results = unique_results[:num_results]

        search_time = (datetime.now() - start_time).total_seconds() * 1000

        return {
            "success": len(unique_results) > 0,
            "query": base_query,
            "boat_make": boat_make,
            "boat_model": boat_model,
            "info_type": info_type,
            "manufacturer_identified": manufacturer_domains is not None,
            "results": unique_results,
            "total_results": len(unique_results),
            "search_time_ms": search_time
        }


class BoatHistoryTool:
    """
    Search tool for boat historical information.

    Finds production history, design evolution, and notable achievements.
    """

    def __init__(self):
        self.web_search = get_web_search_tool()

    async def search(
        self,
        boat_make: str,
        boat_model: str,
        year: Optional[int] = None,
        num_results: int = 5
    ) -> Dict[str, Any]:
        """
        Search for boat historical information.

        Args:
        boat_make: Boat manufacturer
        boat_model: Boat model
        year: Optional specific year to focus on
        num_results: Number of results

        Returns:
        Dict with historical search results
        """
        start_time = datetime.now()

        # Build search queries for different aspects
        queries = [
            f"{boat_make} {boat_model} history production years built",
            f"{boat_make} {boat_model} designer design philosophy",
            f"{boat_make} {boat_model} changes evolution versions"
        ]

        if year:
            queries.append(f"{boat_make} {boat_model} {year} model year changes")

        all_results = []

        for query in queries:
            response = await self.web_search.search(
                query=query,
                num_results=max(2, num_results // len(queries))
            )
            for r in response.results:
                all_results.append({
                    "title": r.title,
                    "url": r.url,
                    "snippet": r.snippet,
                    "source": r.source,
                    "relevance_score": r.relevance_score
                })

        # Deduplicate
        seen_urls = set()
        unique_results = []
        for r in sorted(all_results, key=lambda x: x.get('relevance_score', 0), reverse=True):
            if r['url'] not in seen_urls:
                seen_urls.add(r['url'])
                unique_results.append(r)

        unique_results = unique_results[:num_results]

        search_time = (datetime.now() - start_time).total_seconds() * 1000

        return {
            "success": len(unique_results) > 0,
            "boat_make": boat_make,
            "boat_model": boat_model,
            "year": year,
            "results": unique_results,
            "total_results": len(unique_results),
            "search_time_ms": search_time
        }


class MarketDataTool:
    """
    Search tool for boat market data and pricing information.
    """

    MARKET_SOURCES = [
        "yachtworld.com",
        "boats.com",
        "sailboatlistings.com",
        "boattrader.com"
    ]

    def __init__(self):
        self.web_search = get_web_search_tool()

    async def search(
        self,
        boat_make: str,
        boat_model: str,
        year_range: Optional[str] = None,
        num_results: int = 5
    ) -> Dict[str, Any]:
        """
        Search for boat market data and pricing trends.

        Args:
        boat_make: Boat manufacturer
        boat_model: Boat model
        year_range: Optional year range (e.g., '2010-2020')
        num_results: Number of results

        Returns:
        Dict with market data search results
        """
        start_time = datetime.now()

        # Build search query
        query = f"{boat_make} {boat_model} for sale price"
        if year_range:
            query += f" {year_range}"

        all_results = []

        # Search market sites
        for source in self.MARKET_SOURCES:
            response = await self.web_search.search(
                query=f"{boat_make} {boat_model}",
                num_results=2,
                site_filter=source
            )
            for r in response.results:
                all_results.append({
                    "title": r.title,
                    "url": r.url,
                    "snippet": r.snippet,
                    "market_source": source,
                    "relevance_score": r.relevance_score
                })

        # Also search for pricing guides and market analysis
        analysis_response = await self.web_search.search(
            query=f"{boat_make} {boat_model} price guide market value",
            num_results=3
        )
        for r in analysis_response.results:
            all_results.append({
                "title": r.title,
                "url": r.url,
                "snippet": r.snippet,
                "market_source": "analysis",
                "relevance_score": r.relevance_score
            })

        # Sort and limit
        all_results.sort(key=lambda x: x.get('relevance_score', 0), reverse=True)
        all_results = all_results[:num_results]

        search_time = (datetime.now() - start_time).total_seconds() * 1000

        return {
            "success": len(all_results) > 0,
            "boat_make": boat_make,
            "boat_model": boat_model,
            "year_range": year_range,
            "results": all_results,
            "total_results": len(all_results),
            "search_time_ms": search_time
        }


# Global tool instances
_forums_tool: Optional[SailingForumsSearchTool] = None
_reviews_tool: Optional[BoatReviewsSearchTool] = None
_manufacturer_tool: Optional[ManufacturerInfoTool] = None
_history_tool: Optional[BoatHistoryTool] = None
_market_tool: Optional[MarketDataTool] = None


def get_forums_tool() -> SailingForumsSearchTool:
    global _forums_tool
    if _forums_tool is None:
        _forums_tool = SailingForumsSearchTool()
    return _forums_tool


def get_reviews_tool() -> BoatReviewsSearchTool:
    global _reviews_tool
    if _reviews_tool is None:
        _reviews_tool = BoatReviewsSearchTool()
    return _reviews_tool


def get_manufacturer_tool() -> ManufacturerInfoTool:
    global _manufacturer_tool
    if _manufacturer_tool is None:
        _manufacturer_tool = ManufacturerInfoTool()
    return _manufacturer_tool


def get_history_tool() -> BoatHistoryTool:
    global _history_tool
    if _history_tool is None:
        _history_tool = BoatHistoryTool()
    return _history_tool


def get_market_tool() -> MarketDataTool:
    global _market_tool
    if _market_tool is None:
        _market_tool = MarketDataTool()
    return _market_tool
