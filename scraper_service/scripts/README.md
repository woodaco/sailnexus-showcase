# Scraper Service Scripts

This directory contains utility scripts for maintenance and data management tasks.

## Available Scripts

### `index_existing_data.py`

Indexes existing boat listings and specifications from the ASP.NET database into Qdrant vector database for semantic search.

#### Features

- **Batch Processing**: Fetches data in configurable batches for memory efficiency
- **Parallel Embeddings**: Generates embeddings in parallel using local LLM server
- **Progress Tracking**: Real-time console output showing indexing progress
- **Error Handling**: Graceful error handling with detailed error reporting
- **Flexible Options**: Command-line arguments for various use cases
- **Dual-Mode Support**: Works with both Qdrant and in-memory fallback mode

#### Usage

Basic usage (index all data):
```bash
python scripts/index_existing_data.py
```

#### Command Line Options

- `--batch-size N`: Number of items to fetch per batch (default: 100)
- `--limit N`: Maximum number of items to index (default: no limit)
- `--skip-listings`: Skip indexing boat listings
- `--skip-specs`: Skip indexing boat specifications
- `--max-parallel N`: Maximum parallel embedding generations (default: 10)
- `--verbose`: Enable verbose debug logging

#### Examples

Index with custom batch size:
```bash
python scripts/index_existing_data.py --batch-size 50
```

Index only first 1000 items:
```bash
python scripts/index_existing_data.py --limit 1000
```

Index only listings (skip specifications):
```bash
python scripts/index_existing_data.py --skip-specs
```

Index only specifications (skip listings):
```bash
python scripts/index_existing_data.py --skip-listings
```

Increase parallelism for faster indexing (if you have powerful hardware):
```bash
python scripts/index_existing_data.py --max-parallel 20
```

Debug mode with verbose logging:
```bash
python scripts/index_existing_data.py --verbose
```

#### How It Works

1. **Initialization**
   - Initializes VectorService (connects to Qdrant or falls back to in-memory)
   - Initializes HTTP client for ASP.NET API communication
   - Tests local LLM server embeddings availability

2. **Data Fetching**
   - Fetches boat listings from `/api/boats` endpoint
   - Fetches boat specs from `/api/boats/specifications` endpoint
   - Uses pagination with configurable batch size

3. **Embedding Generation**
   - Converts boat data to searchable text
   - Generates embeddings via local LLM server (using configured embedding model)
   - Processes multiple embeddings in parallel (controlled concurrency)

4. **Vector Storage**
   - Stores in `sailboat_listings_embeddings` collection
   - Stores specs in `boat_specs_embeddings` collection
   - Works with both Qdrant and in-memory modes

5. **Progress Reporting**
   - Real-time console output showing progress
   - Final summary with statistics
   - Error reporting with first 10 errors

#### Requirements

- **Services Required**:
  - local LLM server running with embedding model (default: `nomic-embed-text`)
  - ASP.NET backend API accessible
  - Qdrant running (optional - falls back to in-memory mode)

- **Environment Variables**:
  - `ASPNET_BASE_URL`: ASP.NET backend URL
  - `PYTHON_SCRAPER_API_KEY`: API key for authentication
  - `LLM_URL`: Local LLM server URL
  - `QDRANT_URL`: Qdrant service URL (optional)
  - `EMBEDDING_MODEL`: Embedding model name (optional, default: nomic-embed-text)

#### Performance Tips

1. **Batch Size**:
   - Smaller batches (50-100) are more memory efficient
   - Larger batches (200-500) are faster but use more memory

2. **Parallel Embeddings**:
   - Default of 10 is good for most systems
   - Increase to 20-30 if you have powerful CPU and local LLM server can handle it
   - Decrease to 5 if you see timeout errors

3. **Qdrant Mode**:
   - Qdrant mode is faster and more scalable
   - In-memory mode works but is slower for large datasets

4. **Network Considerations**:
   - Script makes many HTTP requests to ASP.NET API
   - Ensure good network connectivity between services
   - Consider running on same machine/network as ASP.NET backend

#### Troubleshooting

**"Vector service initialization failed"**
- Check that local LLM server is running and accessible
- Verify embedding model is loaded in your LLM server
- Check LLM_URL configuration

**"HTTP error fetching boat listings: 404"**
- ASP.NET backend API may not be running
- API endpoint may not exist yet
- Check ASPNET_BASE_URL configuration

**"Connection timeout" errors**
- Increase timeout in code if needed
- Check network connectivity to services
- Reduce `--max-parallel` to decrease load

**Slow performance**
- Check local LLM server is not overloaded
- Reduce `--max-parallel` value
- Use smaller `--batch-size`
- Check if Qdrant is running (faster than in-memory mode)

**Out of memory errors**
- Reduce `--batch-size`
- Reduce `--max-parallel`
- Free up system memory
- Consider processing in chunks with `--limit`

#### Output Example

```
================================================================================
BOAT DATA INDEXING SCRIPT
================================================================================
Configuration:
  Batch size: 100
  Limit: No limit
  Max parallel embeddings: 10
  ASP.NET API: (from ASPNET_BASE_URL env var)
  Skip listings: False
  Skip specs: False
================================================================================
2025-12-23 10:00:00 - __main__ - INFO - Initializing services...
2025-12-23 10:00:01 - __main__ - INFO - Vector service running in QDRANT mode
2025-12-23 10:00:01 - __main__ - INFO - Services initialized successfully
2025-12-23 10:00:01 - __main__ - INFO - Starting boat listings indexing...
2025-12-23 10:00:02 - __main__ - INFO - Fetched 100 boat listings
2025-12-23 10:00:02 - __main__ - INFO - Indexing batch of 100 listings (offset: 0, total: 100)
2025-12-23 10:00:15 - __main__ - INFO - Progress: 100/100 indexed, 0 failed
...

================================================================================
INDEXING SUMMARY
================================================================================
Duration: 125.45 seconds

Boat Listings:
  Total:   523
  Indexed: 520
  Failed:  3

Boat Specifications:
  Total:   245
  Indexed: 245
  Failed:  0

Overall Success Rate: 99.6%
Indexing Rate: 6.10 items/second
================================================================================
```

## Future Scripts

Potential scripts to add:

- `cleanup_old_embeddings.py` - Remove old/stale embeddings
- `rebuild_vector_index.py` - Rebuild vector indices
- `migrate_qdrant_data.py` - Migrate between Qdrant instances
- `benchmark_vector_search.py` - Benchmark search performance
- `validate_embeddings.py` - Validate embedding quality
