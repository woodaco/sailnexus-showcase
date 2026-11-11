using global::Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Boats;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Services.DomainEvents;
using SailNexus.Services.Semantic;
using System.Collections.Concurrent;
using System.Data;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// High-performance batch database processor for optimizing database operations
/// with intelligent batching, bulk operations, and connection management
/// </summary>
public class BatchDatabaseProcessor : IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<BatchDatabaseProcessor> _logger;
    private readonly IConfiguration _configuration;

    // Batch queues for different entity types
    private readonly ConcurrentQueue<BatchOperation<BoatListing>> _listingQueue;
    private readonly ConcurrentQueue<BatchOperation<BoatImage>> _imageQueue;
    private readonly ConcurrentQueue<BatchOperation<PriceHistory>> _priceHistoryQueue;
    private readonly ConcurrentQueue<BatchOperation<Models.Scrapers.ScraperRun>> _scraperRunQueue;

    // Batch processing timers
    private readonly Timer _listingBatchTimer;
    private readonly Timer _imageBatchTimer;
    private readonly Timer _priceHistoryBatchTimer;
    private readonly Timer _scraperRunBatchTimer;

    // Semaphores for controlling concurrent operations
    private readonly SemaphoreSlim _listingBatchSemaphore;
    private readonly SemaphoreSlim _imageBatchSemaphore;
    private readonly SemaphoreSlim _priceHistoryBatchSemaphore;
    private readonly SemaphoreSlim _scraperRunBatchSemaphore;

    // Configuration
    private readonly int _batchSize;
    private readonly TimeSpan _batchInterval;
    private readonly int _maxConcurrentBatches;
    private readonly bool _enableBulkOperations;
    private readonly int _commandTimeout;

    // Statistics
    private long _totalBatchesProcessed;
    private long _totalItemsProcessed;
    private long _totalErrors;
    private long _totalProcessingTime;

    public BatchDatabaseProcessor(
        IServiceProvider serviceProvider,
        ILogger<BatchDatabaseProcessor> logger,
        IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _configuration = configuration;

        // Load configuration
        _batchSize = configuration.GetValue<int>("BatchProcessing:BatchSize", 100);
        _batchInterval = TimeSpan.FromMilliseconds(configuration.GetValue<int>("BatchProcessing:IntervalMs", 5000));
        _maxConcurrentBatches = configuration.GetValue<int>("BatchProcessing:MaxConcurrentBatches", 3);
        _enableBulkOperations = configuration.GetValue<bool>("BatchProcessing:EnableBulkOperations", true);
        _commandTimeout = configuration.GetValue<int>("BatchProcessing:CommandTimeoutSeconds", 300);

        _listingQueue = new ConcurrentQueue<BatchOperation<BoatListing>>();
        _imageQueue = new ConcurrentQueue<BatchOperation<BoatImage>>();
        _priceHistoryQueue = new ConcurrentQueue<BatchOperation<PriceHistory>>();
        _scraperRunQueue = new ConcurrentQueue<BatchOperation<Models.Scrapers.ScraperRun>>();

        _listingBatchSemaphore = new SemaphoreSlim(_maxConcurrentBatches, _maxConcurrentBatches);
        _imageBatchSemaphore = new SemaphoreSlim(_maxConcurrentBatches, _maxConcurrentBatches);
        _priceHistoryBatchSemaphore = new SemaphoreSlim(_maxConcurrentBatches, _maxConcurrentBatches);
        _scraperRunBatchSemaphore = new SemaphoreSlim(_maxConcurrentBatches, _maxConcurrentBatches);

        _listingBatchTimer = new Timer(_ =>
        {
            _ = ProcessListingBatch().ContinueWith(t =>
                _logger.LogError(t.Exception, "Listing batch processing failed"),
                TaskContinuationOptions.OnlyOnFaulted);
        }, null, _batchInterval, _batchInterval);
        _imageBatchTimer = new Timer(_ =>
        {
            _ = ProcessImageBatch().ContinueWith(t =>
                _logger.LogError(t.Exception, "Image batch processing failed"),
                TaskContinuationOptions.OnlyOnFaulted);
        }, null, _batchInterval, _batchInterval);
        _priceHistoryBatchTimer = new Timer(_ =>
        {
            _ = ProcessPriceHistoryBatch().ContinueWith(t =>
                _logger.LogError(t.Exception, "Price history batch processing failed"),
                TaskContinuationOptions.OnlyOnFaulted);
        }, null, _batchInterval, _batchInterval);
        _scraperRunBatchTimer = new Timer(_ =>
        {
            _ = ProcessScraperRunBatch().ContinueWith(t =>
                _logger.LogError(t.Exception, "Scraper run batch processing failed"),
                TaskContinuationOptions.OnlyOnFaulted);
        }, null, _batchInterval, _batchInterval);

        _logger.LogInformation("BatchDatabaseProcessor initialized with batch size: {BatchSize}, " +
                              "interval: {Interval}ms, max concurrent: {MaxConcurrent}, bulk operations: {BulkOps}",
                              _batchSize, _batchInterval.TotalMilliseconds, _maxConcurrentBatches, _enableBulkOperations);
    }

    /// <summary>
    /// Queues a boat listing for batch processing
    /// </summary>
    public Task QueueBoatListingAsync(BoatListing listing, BatchOperationType operation, CancellationToken cancellationToken = default)
    {
        var batchOp = new BatchOperation<BoatListing>
        {
            Entity = listing,
            Operation = operation,
            Timestamp = DateTime.UtcNow,
            CorrelationId = Guid.NewGuid().ToString()
        };

        _listingQueue.Enqueue(batchOp);

        // Force processing if queue is large
        if (_listingQueue.Count >= _batchSize)
        {
            _ = Task.Run(() => ProcessListingBatch(), cancellationToken);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Queues multiple boat listings for batch processing
    /// </summary>
    public Task QueueBoatListingsAsync(IEnumerable<BoatListing> listings, BatchOperationType operation, CancellationToken cancellationToken = default)
    {
        foreach (var listing in listings)
        {
            QueueBoatListingAsync(listing, operation, cancellationToken);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Queues a boat image for batch processing
    /// </summary>
    public Task QueueBoatImageAsync(BoatImage image, BatchOperationType operation, CancellationToken cancellationToken = default)
    {
        var batchOp = new BatchOperation<BoatImage>
        {
            Entity = image,
            Operation = operation,
            Timestamp = DateTime.UtcNow,
            CorrelationId = Guid.NewGuid().ToString()
        };

        _imageQueue.Enqueue(batchOp);

        if (_imageQueue.Count >= _batchSize)
        {
            _ = Task.Run(() => ProcessImageBatch(), cancellationToken);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Queues price history for batch processing
    /// </summary>
    public Task QueuePriceHistoryAsync(PriceHistory priceHistory, BatchOperationType operation, CancellationToken cancellationToken = default)
    {
        var batchOp = new BatchOperation<PriceHistory>
        {
            Entity = priceHistory,
            Operation = operation,
            Timestamp = DateTime.UtcNow,
            CorrelationId = Guid.NewGuid().ToString()
        };

        _priceHistoryQueue.Enqueue(batchOp);

        if (_priceHistoryQueue.Count >= _batchSize)
        {
            _ = Task.Run(() => ProcessPriceHistoryBatch(), cancellationToken);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Queues scraper run for batch processing
    /// </summary>
    public Task QueueScraperRunAsync(Models.Scrapers.ScraperRun scraperRun, BatchOperationType operation, CancellationToken cancellationToken = default)
    {
        var batchOp = new BatchOperation<Models.Scrapers.ScraperRun>
        {
            Entity = scraperRun,
            Operation = operation,
            Timestamp = DateTime.UtcNow,
            CorrelationId = Guid.NewGuid().ToString()
        };

        _scraperRunQueue.Enqueue(batchOp);

        if (_scraperRunQueue.Count >= _batchSize)
        {
            _ = Task.Run(() => ProcessScraperRunBatch(), cancellationToken);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Processes boat listing batch operations
    /// </summary>
    private async Task ProcessListingBatch()
    {
        if (!await _listingBatchSemaphore.WaitAsync(100))
            return;

        try
        {
            var operations = new List<BatchOperation<BoatListing>>();

            // Dequeue batch operations
            for (int i = 0; i < _batchSize && _listingQueue.TryDequeue(out var operation); i++)
            {
                operations.Add(operation);
            }

            if (!operations.Any())
                return;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var indexingService = scope.ServiceProvider.GetRequiredService<IBoatIndexingService>();
            // V2 alert pipeline: domain event publisher resolved from the same
            // scope as the context so staged events share the change tracker
            // and commit atomically with the batch. See plan harmonic-singing-reef.
            var domainEvents = scope.ServiceProvider.GetRequiredService<ICatalogDomainEventPublisher>();
            var outboxNotifier = scope.ServiceProvider.GetRequiredService<IOutboxNotifier>();
            // Promoted fixture invalidation — after the batch delete commits,
            // any active promoted fixtures tied to those listings get archived.
            var promotedFixtureRepo = scope.ServiceProvider.GetRequiredService<Repositories.Abstract.IPromotedFixtureRepository>();
            var backgroundJobClient = scope.ServiceProvider.GetRequiredService<global::Hangfire.IBackgroundJobClient>();

            // Group operations by type for optimal processing
            var insertOps = operations.Where(o => o.Operation == BatchOperationType.Insert).ToList();
            var updateOps = operations.Where(o => o.Operation == BatchOperationType.Update).ToList();
            var deleteOps = operations.Where(o => o.Operation == BatchOperationType.Delete).ToList();

            // Use execution strategy to support SqlServerRetryingExecutionStrategy with transactions
            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();
                try
                {
                    // Process inserts
                    if (insertOps.Any() && _enableBulkOperations)
                    {
                        await BulkInsertListingsAsync(context, insertOps.Select(o => o.Entity));

                        // V2 alert pipeline: emit ListingCreated per inserted row.
                        // IDs are populated after BulkInsert.
                        foreach (var entity in insertOps.Select(o => o.Entity).Where(e => e.Id > 0))
                        {
                            domainEvents.Stage(
                                CatalogEventType.ListingCreated,
                                boatListingId: entity.Id,
                                payloadJson: JsonSerializer.Serialize(new
                                {
                                    title = entity.Title,
                                    price = entity.Price,
                                    source = entity.Source,
                                    batchInserted = true
                                }));
                        }
                    }

                    // Process updates
                    if (updateOps.Any())
                    {
                        await BulkUpdateListingsAsync(context, updateOps.Select(o => o.Entity));

                        // V2 alert pipeline: emit ListingUpdated per updated row.
                        foreach (var entity in updateOps.Select(o => o.Entity).Where(e => e.Id > 0))
                        {
                            domainEvents.Stage(
                                CatalogEventType.ListingUpdated,
                                boatListingId: entity.Id,
                                payloadJson: JsonSerializer.Serialize(new
                                {
                                    source = entity.Source,
                                    batchUpdated = true
                                }));
                        }
                    }

                    // Process deletes
                    if (deleteOps.Any())
                    {
                        // V2 alert pipeline: stage ListingRemoved events BEFORE
                        // the bulk delete so the staged rows go into the same
                        // transaction commit.
                        foreach (var entity in deleteOps.Select(o => o.Entity).Where(e => e.Id > 0))
                        {
                            domainEvents.Stage(
                                CatalogEventType.ListingRemoved,
                                boatListingId: entity.Id,
                                payloadJson: JsonSerializer.Serialize(new
                                {
                                    reason = "batch_delete",
                                    source = entity.Source
                                }));
                        }

                        await BulkDeleteListingsAsync(context, deleteOps.Select(o => o.Entity));
                    }

                    await transaction.CommitAsync();

                    // Wake the V2 matcher for any events staged + committed above.
                    outboxNotifier.KickDrain();

                    // Enqueue fixture invalidation for any promoted fixtures
                    // attached to the deleted listings.
                    if (deleteOps.Any())
                    {
                        try
                        {
                            var deletedIds = deleteOps.Select(o => o.Entity.Id).Where(id => id > 0).ToList();
                            if (deletedIds.Count > 0)
                            {
                                var promoted = await promotedFixtureRepo.GetActiveByListingIdsAsync(deletedIds);
                                foreach (var row in promoted)
                                {
                                    backgroundJobClient.Enqueue<Jobs.FixtureInvalidationJob>(
                                        job => job.RunAsync(row.Id, "batch_delete"));
                                }
                            }
                        }
                        catch (Exception fixEx)
                        {
                            _logger.LogWarning(fixEx, "Failed to enqueue fixture invalidations for batch delete");
                        }
                    }

                    // Enqueue semantic indexing for successfully persisted inserts/updates so
                    // Qdrant stays in sync with scraper writes. Deletes remove from the vector
                    // store. Fire-and-forget — Hangfire handles retries per listing.
                    var idsToIndex = insertOps.Select(o => o.Entity.Id)
                        .Concat(updateOps.Select(o => o.Entity.Id))
                        .Where(id => id > 0)
                        .Distinct()
                        .ToList();
                    if (idsToIndex.Count > 0)
                    {
                        await indexingService.EnqueueBatchIndexAsync(idsToIndex);
                    }
                    foreach (var del in deleteOps.Select(o => o.Entity.Id).Where(id => id > 0))
                    {
                        await indexingService.EnqueueDeleteAsync(del);
                    }

                    stopwatch.Stop();
                    Interlocked.Increment(ref _totalBatchesProcessed);
                    Interlocked.Add(ref _totalItemsProcessed, operations.Count);
                    Interlocked.Add(ref _totalProcessingTime, stopwatch.ElapsedMilliseconds);

                    _logger.LogDebug("Processed boat listing batch: {Count} items in {ElapsedMs}ms " +
                                    "(Inserts: {Inserts}, Updates: {Updates}, Deletes: {Deletes})",
                                    operations.Count, stopwatch.ElapsedMilliseconds,
                                    insertOps.Count, updateOps.Count, deleteOps.Count);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    Interlocked.Increment(ref _totalErrors);
                    _logger.LogError(ex, "Error processing boat listing batch with {Count} operations", operations.Count);

                    // Re-queue failed operations for retry
                    foreach (var operation in operations)
                    {
                        operation.RetryCount++;
                        if (operation.RetryCount < 3)
                        {
                            _listingQueue.Enqueue(operation);
                        }
                    }
                }
            });
        }
        finally
        {
            _listingBatchSemaphore.Release();
        }
    }

    /// <summary>
    /// Processes boat image batch operations
    /// </summary>
    private async Task ProcessImageBatch()
    {
        if (!await _imageBatchSemaphore.WaitAsync(100))
            return;

        try
        {
            var operations = new List<BatchOperation<BoatImage>>();

            for (int i = 0; i < _batchSize && _imageQueue.TryDequeue(out var operation); i++)
            {
                operations.Add(operation);
            }

            if (!operations.Any())
                return;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            // Use execution strategy to support SqlServerRetryingExecutionStrategy with transactions
            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();
                try
                {
                    // Group by operation type
                    var insertOps = operations.Where(o => o.Operation == BatchOperationType.Insert).Select(o => o.Entity);
                    var updateOps = operations.Where(o => o.Operation == BatchOperationType.Update).Select(o => o.Entity);
                    var deleteOps = operations.Where(o => o.Operation == BatchOperationType.Delete).Select(o => o.Entity);

                    if (insertOps.Any())
                    {
                        context.BoatImages.AddRange(insertOps);
                    }

                    if (updateOps.Any())
                    {
                        context.BoatImages.UpdateRange(updateOps);
                    }

                    if (deleteOps.Any())
                    {
                        context.BoatImages.RemoveRange(deleteOps);
                    }

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    stopwatch.Stop();
                    Interlocked.Increment(ref _totalBatchesProcessed);
                    Interlocked.Add(ref _totalItemsProcessed, operations.Count);
                    Interlocked.Add(ref _totalProcessingTime, stopwatch.ElapsedMilliseconds);

                    _logger.LogDebug("Processed boat image batch: {Count} items in {ElapsedMs}ms",
                                    operations.Count, stopwatch.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    Interlocked.Increment(ref _totalErrors);
                    _logger.LogError(ex, "Error processing boat image batch with {Count} operations", operations.Count);
                }
            });
        }
        finally
        {
            _imageBatchSemaphore.Release();
        }
    }

    /// <summary>
    /// Processes price history batch operations
    /// </summary>
    private async Task ProcessPriceHistoryBatch()
    {
        if (!await _priceHistoryBatchSemaphore.WaitAsync(100))
            return;

        try
        {
            var operations = new List<BatchOperation<PriceHistory>>();

            for (int i = 0; i < _batchSize && _priceHistoryQueue.TryDequeue(out var operation); i++)
            {
                operations.Add(operation);
            }

            if (!operations.Any())
                return;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            // Use execution strategy to support SqlServerRetryingExecutionStrategy with transactions
            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();
                try
                {
                    // Group by operation type
                    var insertOps = operations.Where(o => o.Operation == BatchOperationType.Insert).Select(o => o.Entity);
                    var updateOps = operations.Where(o => o.Operation == BatchOperationType.Update).Select(o => o.Entity);
                    var deleteOps = operations.Where(o => o.Operation == BatchOperationType.Delete).Select(o => o.Entity);

                    if (insertOps.Any())
                    {
                        context.PriceHistories.AddRange(insertOps);
                    }

                    if (updateOps.Any())
                    {
                        context.PriceHistories.UpdateRange(updateOps);
                    }

                    if (deleteOps.Any())
                    {
                        context.PriceHistories.RemoveRange(deleteOps);
                    }

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    stopwatch.Stop();
                    Interlocked.Increment(ref _totalBatchesProcessed);
                    Interlocked.Add(ref _totalItemsProcessed, operations.Count);
                    Interlocked.Add(ref _totalProcessingTime, stopwatch.ElapsedMilliseconds);

                    _logger.LogDebug("Processed price history batch: {Count} items in {ElapsedMs}ms",
                                    operations.Count, stopwatch.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    Interlocked.Increment(ref _totalErrors);
                    _logger.LogError(ex, "Error processing price history batch with {Count} operations", operations.Count);

                    // Re-queue failed operations for retry
                    foreach (var operation in operations)
                    {
                        operation.RetryCount++;
                        if (operation.RetryCount < 3)
                        {
                            _priceHistoryQueue.Enqueue(operation);
                        }
                    }
                }
            });
        }
        finally
        {
            _priceHistoryBatchSemaphore.Release();
        }
    }

    /// <summary>
    /// Processes scraper run batch operations
    /// </summary>
    private async Task ProcessScraperRunBatch()
    {
        if (!await _scraperRunBatchSemaphore.WaitAsync(100))
            return;

        try
        {
            var operations = new List<BatchOperation<Models.Scrapers.ScraperRun>>();

            for (int i = 0; i < _batchSize && _scraperRunQueue.TryDequeue(out var operation); i++)
            {
                operations.Add(operation);
            }

            if (!operations.Any())
                return;

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            // Use execution strategy to support SqlServerRetryingExecutionStrategy with transactions
            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();
                try
                {
                    var insertOps = operations.Where(o => o.Operation == BatchOperationType.Insert).Select(o => o.Entity);
                    var updateOps = operations.Where(o => o.Operation == BatchOperationType.Update).Select(o => o.Entity);
                    var deleteOps = operations.Where(o => o.Operation == BatchOperationType.Delete).Select(o => o.Entity);

                    if (insertOps.Any())
                    {
                        context.ScraperRuns.AddRange(insertOps);
                    }

                    if (updateOps.Any())
                    {
                        context.ScraperRuns.UpdateRange(updateOps);
                    }

                    if (deleteOps.Any())
                    {
                        context.ScraperRuns.RemoveRange(deleteOps);
                    }

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    stopwatch.Stop();
                    Interlocked.Increment(ref _totalBatchesProcessed);
                    Interlocked.Add(ref _totalItemsProcessed, operations.Count);
                    Interlocked.Add(ref _totalProcessingTime, stopwatch.ElapsedMilliseconds);

                    _logger.LogDebug("Processed scraper run batch: {Count} items in {ElapsedMs}ms",
                                    operations.Count, stopwatch.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    Interlocked.Increment(ref _totalErrors);
                    _logger.LogError(ex, "Error processing scraper run batch with {Count} operations", operations.Count);

                    // Re-queue failed operations for retry
                    foreach (var operation in operations)
                    {
                        operation.RetryCount++;
                        if (operation.RetryCount < 3)
                        {
                            _scraperRunQueue.Enqueue(operation);
                        }
                    }
                }
            });
        }
        finally
        {
            _scraperRunBatchSemaphore.Release();
        }
    }

    /// <summary>
    /// Bulk insert boat listings using optimized SQL
    /// </summary>
    private async Task BulkInsertListingsAsync(SailboatNexusContext context, IEnumerable<BoatListing> listings)
    {
        var listingsList = listings.ToList();
        if (!listingsList.Any())
            return;

        // Use EF Core's optimized AddRange for bulk inserts
        context.BoatListings.AddRange(listingsList);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Bulk update boat listings using optimized approach
    /// </summary>
    private async Task BulkUpdateListingsAsync(SailboatNexusContext context, IEnumerable<BoatListing> listings)
    {
        var listingsList = listings.ToList();
        if (!listingsList.Any())
            return;

        // Update entities individually but in a batch
        context.BoatListings.UpdateRange(listingsList);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Bulk delete boat listings using optimized approach
    /// </summary>
    private async Task BulkDeleteListingsAsync(SailboatNexusContext context, IEnumerable<BoatListing> listings)
    {
        var listingsList = listings.ToList();
        if (!listingsList.Any())
            return;

        // Soft delete approach for data integrity
        foreach (var listing in listingsList)
        {
            listing.IsActive = false;
            listing.LastUpdatedDate = DateTime.UtcNow;
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Forces processing of all queued operations
    /// </summary>
    public async Task FlushAllAsync(CancellationToken cancellationToken = default)
    {
        var tasks = new List<Task>
        {
            ProcessListingBatch(),
            ProcessImageBatch(),
            ProcessPriceHistoryBatch(),
            ProcessScraperRunBatch()
        };

        await Task.WhenAll(tasks);
        _logger.LogInformation("Flushed all batch operations");
    }

    public BatchProcessingStatistics GetStatistics()
    {
        return new BatchProcessingStatistics
        {
            TotalBatchesProcessed = _totalBatchesProcessed,
            TotalItemsProcessed = _totalItemsProcessed,
            TotalErrors = _totalErrors,
            AverageProcessingTime = _totalBatchesProcessed > 0 ? (double)_totalProcessingTime / _totalBatchesProcessed : 0,
            ListingQueueSize = _listingQueue.Count,
            ImageQueueSize = _imageQueue.Count,
            PriceHistoryQueueSize = _priceHistoryQueue.Count,
            ScraperRunQueueSize = _scraperRunQueue.Count,
            CollectionTime = DateTime.UtcNow
        };
    }

    public void Dispose()
    {
        _listingBatchTimer?.Dispose();
        _imageBatchTimer?.Dispose();
        _priceHistoryBatchTimer?.Dispose();
        _scraperRunBatchTimer?.Dispose();

        _listingBatchSemaphore?.Dispose();
        _imageBatchSemaphore?.Dispose();
        _priceHistoryBatchSemaphore?.Dispose();
        _scraperRunBatchSemaphore?.Dispose();

        _logger.LogInformation("BatchDatabaseProcessor disposed");
    }
}

public class BatchOperation<T> where T : class
{
    public T Entity { get; set; } = default!;
    public BatchOperationType Operation { get; set; }
    public DateTime Timestamp { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public int RetryCount { get; set; }
}

/// <summary>
/// Types of batch operations
/// </summary>
public enum BatchOperationType
{
    Insert,
    Update,
    Delete,
    Upsert
}

public class BatchProcessingStatistics
{
    public long TotalBatchesProcessed { get; set; }
    public long TotalItemsProcessed { get; set; }
    public long TotalErrors { get; set; }
    public double AverageProcessingTime { get; set; }
    public int ListingQueueSize { get; set; }
    public int ImageQueueSize { get; set; }
    public int PriceHistoryQueueSize { get; set; }
    public int ScraperRunQueueSize { get; set; }
    public DateTime CollectionTime { get; set; }

    public double ErrorRate => TotalBatchesProcessed > 0 ? (double)TotalErrors / TotalBatchesProcessed : 0;
    public double ItemsPerSecond => AverageProcessingTime > 0 ? 1000.0 / AverageProcessingTime : 0;
}
