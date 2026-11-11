# Crawl4AI Documentation

## Table of Contents

1. [**Simple Crawling**](#simple-crawling) - Basic web crawling setup
2. [**`run_many()` Reference**](#run_many-reference) - Concurrent crawling
3. [**Deep Crawling**](#deep-crawling) - Multi-page crawling strategies
4. [**Page Interaction**](#page-interaction) - JavaScript execution and dynamic content
5. [**Adaptive Web Crawling**](#adaptive-web-crawling) - Intelligent crawling with stopping conditions
6. [**URL Seeding**](#url-seeding) - Bulk URL discovery and filtering
7. [**Link & Media Extraction**](#link--media-extraction) - Extracting and filtering content
8. [**Crawl Result and Output**](#crawl-result-and-output) - Understanding results
9. [**Configuration**](#configuration) - Browser, Crawler & LLM configuration

---

## Simple Crawling

### Basic Usage

```python
import asyncio
from crawl4ai import AsyncWebCrawler
from crawl4ai.async_configs import BrowserConfig, CrawlerRunConfig

async def main():
    browser_config = BrowserConfig()  # Default browser configuration
    run_config = CrawlerRunConfig()   # Default crawl run configuration

    async with AsyncWebCrawler(config=browser_config) as crawler:
        result = await crawler.arun(
            url="https://example.com",
            config=run_config
        )
        print(result.markdown)  # Print clean markdown content

if __name__ == "__main__":
    asyncio.run(main())
```

### Understanding the Response

```python
config = CrawlerRunConfig(
    markdown_generator=DefaultMarkdownGenerator(
        content_filter=PruningContentFilter(threshold=0.6),
        options={"ignore_links": True}
    )
)

result = await crawler.arun(url="https://example.com", config=config)

# Different content formats
print(result.html)         # Raw HTML
print(result.cleaned_html) # Cleaned HTML
print(result.markdown.raw_markdown) # Raw markdown from cleaned html
print(result.markdown.fit_markdown) # Most relevant content in markdown

# Check success status
print(result.success)      # True if crawl succeeded
print(result.status_code)  # HTTP status code (e.g., 200, 404)

# Access extracted media and links
print(result.media)        # Dictionary of found media (images, videos, audio)
print(result.links)        # Dictionary of internal and external links
```

### Adding Basic Options

```python
run_config = CrawlerRunConfig(
    word_count_threshold=10,        # Minimum words per content block
    exclude_external_links=True,    # Remove external links
    remove_overlay_elements=True,   # Remove popups/modals
    process_iframes=True           # Process iframe content
)

result = await crawler.arun(url="https://example.com", config=run_config)
```

### Error Handling

```python
result = await crawler.arun(url="https://example.com", config=run_config)

if not result.success:
    print(f"Crawl failed: {result.error_message}")
    print(f"Status code: {result.status_code}")
```

---

## `run_many()` Reference

### Function Signature

```python
async def arun_many(
    urls: Union[List[str], List[Any]],
    config: Optional[CrawlerRunConfig] = None,
    dispatcher: Optional[BaseDispatcher] = None,
    ...
) -> Union[List[CrawlResult], AsyncGenerator[CrawlResult, None]]:
```

### Basic Example (Batch Mode)

```python
# Minimal usage: The default dispatcher will be used
results = await crawler.arun_many(
    urls=["https://site1.com", "https://site2.com"],
    config=CrawlerRunConfig(stream=False)  # Default behavior
)

for res in results:
    if res.success:
        print(res.url, "crawled OK!")
    else:
        print("Failed:", res.url, "-", res.error_message)
```

### Streaming Example

```python
config = CrawlerRunConfig(
    stream=True,  # Enable streaming mode
    cache_mode=CacheMode.BYPASS
)

# Process results as they complete
async for result in await crawler.arun_many(
    urls=["https://site1.com", "https://site2.com", "https://site3.com"],
    config=config
):
    if result.success:
        print(f"Just completed: {result.url}")
        process_result(result)
```

### With Custom Dispatcher

```python
dispatcher = MemoryAdaptiveDispatcher(
    memory_threshold_percent=70.0,
    max_session_permit=10
)
results = await crawler.arun_many(
    urls=["https://site1.com", "https://site2.com"],
    config=my_run_config,
    dispatcher=dispatcher
)
```

---

## Deep Crawling

### Quick Example

```python
import asyncio
from crawl4ai import AsyncWebCrawler, CrawlerRunConfig
from crawl4ai.deep_crawling import BFSDeepCrawlStrategy
from crawl4ai.content_scraping_strategy import LXMLWebScrapingStrategy

async def main():
    # Configure a 2-level deep crawl
    config = CrawlerRunConfig(
        deep_crawl_strategy=BFSDeepCrawlStrategy(
            max_depth=2, 
            include_external=False
        ),
        scraping_strategy=LXMLWebScrapingStrategy(),
        verbose=True
    )

    async with AsyncWebCrawler() as crawler:
        results = await crawler.arun("https://example.com", config=config)

        print(f"Crawled {len(results)} pages in total")

        # Access individual results
        for result in results[:3]:  # Show first 3 results
            print(f"URL: {result.url}")
            print(f"Depth: {result.metadata.get('depth', 0)}")

if __name__ == "__main__":
    asyncio.run(main())
```

### Crawling Strategies

#### BFSDeepCrawlStrategy (Breadth-First Search)

```python
from crawl4ai.deep_crawling import BFSDeepCrawlStrategy

strategy = BFSDeepCrawlStrategy(
    max_depth=2,               # Crawl initial page + 2 levels deep
    include_external=False,    # Stay within the same domain
    max_pages=50,              # Maximum number of pages to crawl (optional)
    score_threshold=0.3,       # Minimum score for URLs to be crawled (optional)
)
```

#### DFSDeepCrawlStrategy (Depth-First Search)

```python
from crawl4ai.deep_crawling import DFSDeepCrawlStrategy

strategy = DFSDeepCrawlStrategy(
    max_depth=2,               # Crawl initial page + 2 levels deep
    include_external=False,    # Stay within the same domain
    max_pages=30,              # Maximum number of pages to crawl (optional)
    score_threshold=0.5,       # Minimum score for URLs to be crawled (optional)
)
```

#### BestFirstCrawlingStrategy (⭐️ Recommended)

```python
from crawl4ai.deep_crawling import BestFirstCrawlingStrategy
from crawl4ai.deep_crawling.scorers import KeywordRelevanceScorer

# Create a scorer
scorer = KeywordRelevanceScorer(
    keywords=["crawl", "example", "async", "configuration"],
    weight=0.7
)

# Configure the strategy
strategy = BestFirstCrawlingStrategy(
    max_depth=2,
    include_external=False,
    url_scorer=scorer,
    max_pages=25,
)
```

### Filtering with Filter Chains

```python
from crawl4ai.deep_crawling.filters import (
    FilterChain,
    URLPatternFilter,
    DomainFilter,
    ContentTypeFilter
)

# Create a chain of filters
filter_chain = FilterChain([
    # Only follow URLs with specific patterns
    URLPatternFilter(patterns=["*guide*", "*tutorial*"]),

    # Only crawl specific domains
    DomainFilter(
        allowed_domains=["docs.example.com"],
        blocked_domains=["old.docs.example.com"]
    ),

    # Only include specific content types
    ContentTypeFilter(allowed_types=["text/html"])
])

config = CrawlerRunConfig(
    deep_crawl_strategy=BFSDeepCrawlStrategy(
        max_depth=2,
        filter_chain=filter_chain
    )
)
```

### Advanced Example

```python
import asyncio
from crawl4ai import AsyncWebCrawler, CrawlerRunConfig
from crawl4ai.content_scraping_strategy import LXMLWebScrapingStrategy
from crawl4ai.deep_crawling import BestFirstCrawlingStrategy
from crawl4ai.deep_crawling.filters import FilterChain, DomainFilter, URLPatternFilter
from crawl4ai.deep_crawling.scorers import KeywordRelevanceScorer

async def run_advanced_crawler():
    # Create a sophisticated filter chain
    filter_chain = FilterChain([
        DomainFilter(allowed_domains=["docs.example.com"]),
        URLPatternFilter(patterns=["*guide*", "*tutorial*", "*blog*"]),
    ])

    # Create a relevance scorer
    keyword_scorer = KeywordRelevanceScorer(
        keywords=["crawl", "example", "async", "configuration"],
        weight=0.7
    )

    # Set up the configuration
    config = CrawlerRunConfig(
        deep_crawl_strategy=BestFirstCrawlingStrategy(
            max_depth=2,
            include_external=False,
            filter_chain=filter_chain,
            url_scorer=keyword_scorer
        ),
        scraping_strategy=LXMLWebScrapingStrategy(),
        stream=True,
        verbose=True
    )

    # Execute the crawl
    results = []
    async with AsyncWebCrawler() as crawler:
        async for result in await crawler.arun("https://docs.example.com", config=config):
            results.append(result)
            score = result.metadata.get("score", 0)
            depth = result.metadata.get("depth", 0)
            print(f"Depth: {depth} | Score: {score:.2f} | {result.url}")

    print(f"Crawled {len(results)} high-value pages")

if __name__ == "__main__":
    asyncio.run(run_advanced_crawler())
```

---

## Page Interaction

### JavaScript Execution

```python
import asyncio
from crawl4ai import AsyncWebCrawler, CrawlerRunConfig

async def main():
    # Single JS command
    config = CrawlerRunConfig(
        js_code="window.scrollTo(0, document.body.scrollHeight);"
    )

    async with AsyncWebCrawler() as crawler:
        result = await crawler.arun(
            url="https://news.ycombinator.com",
            config=config
        )
        print("Crawled length:", len(result.cleaned_html))

    # Multiple commands
    js_commands = [
        "window.scrollTo(0, document.body.scrollHeight);",
        "document.querySelector('a.morelink')?.click();",  
    ]
    config = CrawlerRunConfig(js_code=js_commands)

    async with AsyncWebCrawler() as crawler:
        result = await crawler.arun(
            url="https://news.ycombinator.com",
            config=config
        )
        print("After scroll+click, length:", len(result.cleaned_html))

if __name__ == "__main__":
    asyncio.run(main())
```

### Wait Conditions

#### CSS-Based Waiting

```python
config = CrawlerRunConfig(
    wait_for="css:.athing:nth-child(30)"  # Wait for at least 30 items
)
```

#### JavaScript-Based Waiting

```python
wait_condition = """() => {
    const items = document.querySelectorAll('.athing');
    return items.length > 50;  // Wait for at least 51 items
}"""

config = CrawlerRunConfig(wait_for=f"js:{wait_condition}")
```

### Multi-Step Interaction Example

```python
import asyncio
from crawl4ai import AsyncWebCrawler, CrawlerRunConfig

async def multi_step_interaction():
    session_id = "github_ts_commits"

    # Step 1: Load initial commits
    config1 = CrawlerRunConfig(
        wait_for="js:() => document.querySelectorAll('li.Box-sc-g0xbh4-0 h4').length > 0",
        session_id=session_id,
        cache_mode=CacheMode.BYPASS,
    )

    async with AsyncWebCrawler() as crawler:
        result = await crawler.arun(
            url="https://github.com/microsoft/TypeScript/commits/main",
            config=config1
        )
        print("Initial commits loaded. Count:", result.cleaned_html.count("commit"))

        # Step 2: Click next page
        js_next_page = """
        const selector = 'a[data-testid="pagination-next-button"]';
        const button = document.querySelector(selector);
        if (button) button.click();
        """

        config_next = CrawlerRunConfig(
            session_id=session_id,
            js_code=js_next_page,
            wait_for="js:() => true",  # Wait condition
            js_only=True,       # Continue from open tab
            cache_mode=CacheMode.BYPASS
        )
        
        result2 = await crawler.arun(
            url="https://github.com/microsoft/TypeScript/commits/main",
            config=config_next
        )
        print("Page 2 commits count:", result2.cleaned_html.count("commit"))

if __name__ == "__main__":
    asyncio.run(multi_step_interaction())
```

### Virtual Scrolling

```python
from crawl4ai import AsyncWebCrawler, CrawlerRunConfig, VirtualScrollConfig

async def crawl_twitter_timeline():
    # Configure virtual scroll for Twitter-like feeds
    virtual_config = VirtualScrollConfig(
        container_selector="[data-testid='primaryColumn']",  # Twitter's main column
        scroll_count=30,                # Scroll 30 times
        scroll_by="container_height",   # Scroll by container height each time
        wait_after_scroll=1.0          # Wait 1 second after each scroll
    )

    config = CrawlerRunConfig(
        virtual_scroll_config=virtual_config
    )

    async with AsyncWebCrawler() as crawler:
        result = await crawler.arun(
            url="https://twitter.com/search?q=AI",
            config=config
        )
        # result.html now contains ALL tweets from the virtual scroll
```

---

## Adaptive Web Crawling

### Introduction

Adaptive Crawling uses intelligence to determine when sufficient information has been gathered, solving both under-crawling and over-crawling problems using a three-layer scoring system: Coverage, Consistency, and Saturation.

### Quick Start

```python
from crawl4ai import AsyncWebCrawler, AdaptiveCrawler

async def main():
    async with AsyncWebCrawler() as crawler:
        # Create an adaptive crawler
        adaptive = AdaptiveCrawler(crawler)

        # Start crawling with a query
        result = await adaptive.digest(
            start_url="https://docs.python.org/3/",
            query="async context managers"
        )

        # View statistics
        adaptive.print_stats()

        # Get the most relevant content
        relevant_pages = adaptive.get_relevant_content(top_k=5)
        for page in relevant_pages:
            print(f"- {page['url']} (score: {page['score']:.2f})")
```

### Configuration Options

```python
from crawl4ai import AdaptiveConfig

config = AdaptiveConfig(
    confidence_threshold=0.7,    # Stop when 70% confident (default: 0.8)
    max_pages=20,               # Maximum pages to crawl (default: 50)
    top_k_links=3,              # Links to follow per page (default: 5)
    min_gain_threshold=0.05     # Minimum expected gain to continue (default: 0.1)
)

adaptive = AdaptiveCrawler(crawler, config=config)
```

### Crawling Strategies

#### Statistical Strategy (Default)

```python
# Fast and efficient - No API calls or model loading
config = AdaptiveConfig(
    strategy="statistical",  # This is the default
    confidence_threshold=0.8
)
```

#### Embedding Strategy

```python
# Semantic understanding - Captures meaning beyond exact terms
config = AdaptiveConfig(
    strategy="embedding",
    embedding_model="sentence-transformers/all-MiniLM-L6-v2",  # Default
    n_query_variations=10,  # Generate 10 query variations
    embedding_min_confidence_threshold=0.1  # Stop if completely irrelevant
)

# With custom embedding provider (e.g., OpenAI)
config = AdaptiveConfig(
    strategy="embedding",
    embedding_llm_config={
        'provider': 'openai/text-embedding-3-small',
        'api_token': 'your-api-key'
    }
)
```

### Strategy Comparison

| Feature              | Statistical             | Embedding                  |
| -------------------- | ----------------------- | -------------------------- |
| **Speed**            | Very fast               | Moderate (API calls)       |
| **Cost**             | Free                    | Depends on provider        |
| **Accuracy**         | Good for exact terms    | Excellent for concepts     |
| **Dependencies**     | None                    | Embedding model/API        |
| **Query Understanding** | Literal                 | Semantic                   |
| **Best Use Case**    | Technical docs, specific terms | Research, broad topics     |

---

## URL Seeding

### Why URL Seeding vs Deep Crawling?

**Deep Crawling**: Real-time discovery, dynamic exploration, selective extraction
**URL Seeding**: Bulk discovery, comprehensive coverage, resource efficiency

### Your First URL Seeding Adventure

```python
import asyncio
from crawl4ai import AsyncUrlSeeder, AsyncWebCrawler, SeedingConfig, CrawlerRunConfig

async def smart_blog_crawler():
    # Step 1: Create our URL discoverer
    seeder = AsyncUrlSeeder()

    # Step 2: Configure discovery - let's find all blog posts
    config = SeedingConfig(
        source="sitemap",           # Use the website's sitemap
        pattern="*/blog/*.html",    # Only blog posts
        extract_head=True,          # Get page metadata
        max_urls=100               # Limit for this example
    )

    # Step 3: Discover URLs from the Python blog
    print("🔍 Discovering blog posts...")
    urls = await seeder.urls("realpython.com", config)
    print(f"✅ Found {len(urls)} blog posts")

    # Step 4: Filter for Python tutorials (using metadata!)
    tutorials = [
        url for url in urls 
        if url["status"] == "valid" and 
        any(keyword in str(url["head_data"]).lower() 
            for keyword in ["tutorial", "guide", "how to"])
    ]
    print(f"📚 Filtered to {len(tutorials)} tutorials")

    # Step 5: Now crawl ONLY these relevant pages
    print("\n🚀 Crawling tutorials...")
    async with AsyncWebCrawler() as crawler:
        config = CrawlerRunConfig(
            only_text=True,
            word_count_threshold=300  # Only substantial articles
        )

        # Extract URLs and stream results as they come
        tutorial_urls = [t["url"] for t in tutorials[:10]]
        results = await crawler.arun_many(tutorial_urls, config=config)

        successful = 0
        async for result in results:
            if result.success:
                successful += 1
                print(f"✓ Crawled: {result.url[:60]}...")

        print(f"\n✨ Successfully crawled {successful} tutorials!")

# Run it!
asyncio.run(smart_blog_crawler())
```

### URL Seeder Configuration

```python
from crawl4ai import AsyncUrlSeeder, SeedingConfig

# Method 1: Context manager (recommended)
async with AsyncUrlSeeder() as seeder:
    config = SeedingConfig(source="sitemap")
    urls = await seeder.urls("example.com", config)

# Sources:
# 1. Sitemaps (Fastest)
config = SeedingConfig(source="sitemap")

# 2. Common Crawl (Most Comprehensive)
config = SeedingConfig(source="cc")

# 3. Both Sources (Maximum Coverage)
config = SeedingConfig(source="cc+sitemap")
```

### SeedingConfig Parameters

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `source` | str | "cc" | URL source: "cc", "sitemap", or "cc+sitemap" |
| `pattern` | str | "*" | URL pattern filter (e.g., "/blog/", "*.html") |
| `extract_head` | bool | False | Extract metadata from page `<head>` |
| `live_check` | bool | False | Verify URLs are accessible |
| `max_urls` | int | -1 | Maximum URLs to return (-1 = unlimited) |
| `concurrency` | int | 10 | Parallel workers for fetching |
| `hits_per_sec` | int | None | Rate limit for requests |
| `force` | bool | False | Bypass cache, fetch fresh data |
| `verbose` | bool | False | Show detailed progress |
| `query` | str | None | Search query for BM25 scoring |
| `scoring_method` | str | None | Scoring method (currently "bm25") |
| `score_threshold` | float | None | Minimum score to include URL |
| `filter_nonsense_urls` | bool | True | Filter out utility URLs |

---

## Link & Media Extraction

### Link Extraction

```python
# result.links structure
result.links = {
  "internal": [
    {
      "href": "https://kidocode.com/",
      "text": "",
      "title": "",
      "base_domain": "kidocode.com"
    },
    # ...
  ],
  "external": [
    # links to third-party sites
  ]
}
```

### Advanced Link Head Extraction & Scoring

```python
import asyncio
from crawl4ai import AsyncWebCrawler, CrawlerRunConfig
from crawl4ai.async_configs import LinkPreviewConfig

async def extract_link_heads_example():
    # Configure link head extraction
    config = CrawlerRunConfig(
        # Enable link head extraction with detailed configuration
        link_preview_config=LinkPreviewConfig(
            include_internal=True,           # Extract from internal links
            include_external=False,          # Skip external links for this example
            max_links=10,                   # Limit to 10 links for demo
            concurrency=5,                  # Process 5 links simultaneously
            timeout=10,                     # 10 second timeout per link
            query="API documentation guide", # Query for contextual scoring
            score_threshold=0.3,            # Only include links scoring above 0.3
            verbose=True                    # Show detailed progress
        ),
        # Enable intrinsic scoring (URL quality, text relevance)
        score_links=True,
        only_text=True,
        verbose=True
    )

    async with AsyncWebCrawler() as crawler:
        result = await crawler.arun("https://docs.python.org/3/", config=config)

        if result.success:
            internal_links = result.links.get("internal", [])
            
            # Count links with head data
            links_with_head = [link for link in internal_links 
                             if link.get("head_data") is not None]
            print(f"🧠 Links with head data extracted: {len(links_with_head)}")

            # Show the top 3 scoring links
            for i, link in enumerate(links_with_head[:3]):
                print(f"\n{i+1}. {link['href']}")
                print(f"   Link Text: '{link.get('text', 'No text')[:50]}...'")

                # Show all three score types
                intrinsic = link.get('intrinsic_score')
                contextual = link.get('contextual_score') 
                total = link.get('total_score')

                if intrinsic is not None:
                    print(f"   📊 Intrinsic Score: {intrinsic:.2f}/10.0")
                if contextual is not None:
                    print(f"   🎯 Contextual Score: {contextual:.3f}")
                if total is not None:
                    print(f"   ⭐ Total Score: {total:.3f}")

                # Show extracted head data
                head_data = link.get("head_data", {})
                if head_data:
                    title = head_data.get("title", "No title")
                    description = head_data.get("meta", {}).get("description", "No description")
                    print(f"   📰 Title: {title[:60]}...")
                    if description:
                        print(f"   📝 Description: {description[:80]}...")

if __name__ == "__main__":
    asyncio.run(extract_link_heads_example())
```

### Domain Filtering

```python
# Exclude external & social media links
crawler_cfg = CrawlerRunConfig(
    exclude_external_links=True,          # No links outside primary domain
    exclude_social_media_links=True       # Skip recognized social media domains
)

# Exclude specific domains
crawler_cfg = CrawlerRunConfig(
    exclude_domains=["suspiciousads.com"]
)
```

### Media Extraction

```python
# Access media data
if result.success:
    # Get images
    images_info = result.media.get("images", [])
    print(f"Found {len(images_info)} images in total.")
    for i, img in enumerate(images_info[:3]):
        print(f"[Image {i}] URL: {img['src']}")
        print(f"           Alt text: {img.get('alt', '')}")
        print(f"           Score: {img.get('score')}")

    # Get tables
    tables = result.media.get("tables", [])
    print(f"Found {len(tables)} data tables in total.")
    for i, table in enumerate(tables):
        print(f"[Table {i}] Caption: {table.get('caption', 'No caption')}")
        print(f"           Columns: {len(table.get('headers', []))}")
        print(f"           Rows: {len(table.get('rows', []))}")
```

### Media Configuration Options

```python
crawler_cfg = CrawlerRunConfig(
    exclude_external_images=True,     # Skip third-party images
    exclude_all_images=True,          # Remove all images (performance boost)
    screenshot=True,                  # Capture full-page screenshot
    pdf=True,                        # Generate PDF version
    capture_mhtml=True,              # Save MHTML snapshot
    wait_for_images=True,            # Wait for images to load
    table_score_threshold=5          # Adjust table detection sensitivity
)
```

---

## Crawl Result and Output

### The CrawlResult Model

```python
class CrawlResult(BaseModel):
    url: str
    html: str
    success: bool
    cleaned_html: Optional[str] = None
    media: Dict[str, List[Dict]] = {}
    links: Dict[str, List[Dict]] = {}
    screenshot: Optional[str] = None
    pdf : Optional[bytes] = None
    mhtml: Optional[str] = None
    markdown: Optional[Union[str, MarkdownGenerationResult]] = None
    extracted_content: Optional[str] = None
    metadata: Optional[dict] = None
```

### Key Fields

- **HTML Variants**: `result.html` (raw), `result.cleaned_html` (sanitized)
- **Markdown Generation**: `result.markdown` contains `raw_markdown`, `markdown_with_citations`, and `fit_markdown`
- **Structured Extraction**: `result.extracted_content` (JSON string from extraction strategies)
- **Links & Media**: `result.links` (internal/external), `result.media` (images/videos/audio/tables)
- **Other Formats**: `result.screenshot`, `result.pdf`, `result.mhtml`

---

## Configuration

### BrowserConfig

```python
from crawl4ai import BrowserConfig

browser_conf = BrowserConfig(
    browser_type="firefox",
    headless=False,
    text_mode=True,
    viewport_width=1920,
    viewport_height=1080,
    user_agent_mode="random",
    proxy_config={
        "server": "http://proxy.example.com:8080",
        "username": "user",
        "password": "pass"
    }
)
```

### CrawlerRunConfig

```python
from crawl4ai import CrawlerRunConfig, CacheMode

run_conf = CrawlerRunConfig(
    cache_mode=CacheMode.BYPASS,
    word_count_threshold=200,
    exclude_external_links=True,
    process_iframes=True,
    page_timeout=30000,
    wait_until="networkidle",
    js_code="window.scrollTo(0, document.body.scrollHeight);",
    wait_for="css:.content",
    screenshot=True,
    verbose=True
)
```

### LLMConfig

```python
from crawl4ai import LLMConfig

llm_config = LLMConfig(
    provider="openai/gpt-4o-mini",
    api_token=os.getenv("OPENAI_API_KEY"),
    temperature=0.1,
    max_tokens=2000
)
```

### Configuration Cloning

```python
# Create base configs and clone for variations
base_browser = BrowserConfig(browser_type="chromium", headless=True)
debug_browser = base_browser.clone(headless=False, verbose=True)
mobile_browser = base_browser.clone(viewport_width=375, viewport_height=667)

base_config = CrawlerRunConfig(cache_mode=CacheMode.ENABLED)
stream_config = base_config.clone(stream=True, cache_mode=CacheMode.BYPASS)
fast_config = base_config.clone(exclude_external_links=True, text_mode=True)
```

### Advanced Configuration Patterns

#### Production Setup

```python
async def production_scraper():
    browser_config = BrowserConfig(
        browser_type="chromium",
        headless=True,
        text_mode=True,
        user_agent_mode="random",
        extra_args=["--no-sandbox", "--disable-dev-shm-usage"]
    )
    
    llm_config = LLMConfig(
        provider="openai/gpt-4o-mini",
        api_token=os.getenv("OPENAI_API_KEY"),
        temperature=0.1
    )
    
    crawler_config = CrawlerRunConfig(
        markdown_generator=DefaultMarkdownGenerator(
            content_filter=PruningContentFilter(threshold=0.7, llm_config=llm_config)
        ),
        cache_mode=CacheMode.ENABLED,
        word_count_threshold=100,
        exclude_external_links=True,
        page_timeout=45000,
        wait_until="networkidle",
        verbose=False
    )
```

#### Resource Management

```python
# High-volume crawling with resource limits
resource_config = CrawlerRunConfig(
    enable_rate_limiting=True,
    rate_limit_config={"max_requests_per_second": 5, "burst_size": 10},
    memory_threshold_percent=70.0,
    max_session_permit=20,
    stream=True
)
```

#### Anti-Bot Configuration

```python
stealth_browser = BrowserConfig(
    user_agent_mode="random",
    simulate_user=True,
    override_navigator=True,
    magic=True,
    extra_args=["--disable-blink-features=AutomationControlled"]
)

stealth_config = CrawlerRunConfig(
    simulate_user=True,
    magic=True,
    mean_delay=2.0,
    max_range=1.0,
    remove_overlay_elements=True
)
```