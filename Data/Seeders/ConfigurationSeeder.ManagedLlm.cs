using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedManagedLlmDefaultsAsync(
        SailboatNexusContext context,
        IConfiguration configuration,
        ILogger? logger = null)
    {
        // When ManagedLlm:Enabled=false (the estate, where generation goes
        // through the fleet gate as Local Llama instead of a redundant
        // managed runtime), seeding qwen-text/nomic-embed instance rows
        // would just create dead rows that the auto-spawner's Enabled gate
        // refuses to touch. Skip the whole instance/file seed in that case;
        // we still need the DockerEngine "local" row in case the operator
        // flips Enabled back on later via the admin UI without a redeploy.
        var managedLlmEnabled = configuration.GetValue("ManagedLlm:Enabled", true);

        // Ensure a default DockerEngine row exists. All managed instances
        // resolve their runtime through IDockerRuntimeFactory, which looks
        // up the engine row by id (null → default row). Without a default
        // row the factory falls back to the singleton runtime built from
        // appsettings — still works, but admins get no UI row to configure.
        if (!await context.DockerEngines.AnyAsync(e => e.IsDefault))
        {
            var localUri = OperatingSystem.IsWindows()
                ? "npipe://./pipe/docker_engine"
                : "unix:///var/run/docker.sock";
            context.DockerEngines.Add(new Models.Configuration.DockerEngine
            {
                Name = "local",
                Uri = localUri,
                IsDefault = true,
            });
            await context.SaveChangesAsync();
            logger?.LogInformation("Seeded default DockerEngine row 'local' at {Uri}", localUri);
        }

        // One-shot cleanup: the pre-managed "Local llama-server" row (seeded
        // by older versions of this seeder) is now obsolete — its job is done
        // by the managed runtime. If it still exists and is not tied to a
        // ManagedLlmInstance, remove it and its dangling routes.
        var legacyLocal = await context.LlmServers
            .FirstOrDefaultAsync(s => s.Name == "Local llama-server"
                                   && s.Url.Contains("localhost:8080")
                                   && s.ManagedInstance == null);
        if (legacyLocal is not null)
        {
            var legacyRoutes = await context.ModelTypeRoutes
                .Where(r => r.ServerId == legacyLocal.Id)
                .ToListAsync();
            if (legacyRoutes.Count > 0) context.ModelTypeRoutes.RemoveRange(legacyRoutes);
            context.LlmServers.Remove(legacyLocal);
            await context.SaveChangesAsync();
            logger?.LogInformation(
                "Removed obsolete 'Local llama-server' row + {RouteCount} route(s); replaced by managed runtime",
                legacyRoutes.Count);
        }

        // Self-heal: any managed LlmServer row with a NULL or empty ApiKey
        // gets a fresh key here. Orchestrator.StartAsync refuses to spawn
        // llama-server without one ("never spawned without authentication"
        // guard), so a NULL key means the instance is permanently stuck in
        // Failed until an admin rotates the key by hand. NULL typically
        // appears after a DataProtection key-ring reset made the previously
        // encrypted ciphertext undecryptable.
        var keylessManaged = await context.LlmServers
            .Where(s => s.Name.StartsWith("managed:")
                     && (s.ApiKey == null || s.ApiKey == ""))
            .ToListAsync();
        foreach (var s in keylessManaged)
        {
            s.ApiKey = Services.Llm.Managed.ManagedLlmHelpers.GenerateApiKey();
            s.UpdatedAt = DateTime.UtcNow;
        }
        if (keylessManaged.Count > 0)
        {
            await context.SaveChangesAsync();
            logger?.LogWarning(
                "Regenerated ApiKey on {Count} managed LlmServer row(s) whose key was NULL/empty " +
                "(typically caused by DataProtection keyring loss). Next Start will use the fresh key.",
                keylessManaged.Count);
        }

        // One-shot: any managed LlmServer whose instance isn't currently
        // Running should be IsEnabled=false. Older versions of the seeder
        // left these at IsEnabled=true, which makes the router + health
        // monitor waste requests on down instances (and noisily spam the
        // debugger with connection-refused first-chance exceptions every
        // 30 seconds).
        var staleEnabled = await context.LlmServers
            .Include(s => s.ManagedInstance)
            .Where(s => s.ManagedInstance != null
                     && s.IsEnabled
                     && s.ManagedInstance!.Status != ManagedInstanceStatus.Running)
            .ToListAsync();
        foreach (var s in staleEnabled)
        {
            s.IsEnabled = false;
            s.HealthStatus = LlmServerHealthStatus.Offline;
            s.UpdatedAt = DateTime.UtcNow;
        }
        if (staleEnabled.Count > 0)
        {
            await context.SaveChangesAsync();
            logger?.LogInformation(
                "Disabled {Count} managed LlmServer row(s) whose instance is not running — " +
                "the orchestrator re-enables them on Start",
                staleEnabled.Count);
        }

        // ManagedLlm:Enabled=false → operator opted out of the managed
        // runtime entirely (BFG points at the operator's Local Llama
        // instead). Skip the model-file + instance + companion-server
        // seed so we don't pile up dead rows the auto-spawner will
        // never touch. Cleanup steps above (legacy 'Local llama-server'
        // removal, ApiKey self-heal, stale-Enabled disable) still run
        // because they're idempotent no-ops on a fresh BFG install.
        if (!managedLlmEnabled)
        {
            logger?.LogInformation(
                "ManagedLlm:Enabled=false — skipping managed model file + instance seed " +
                "(routes + LlmServer rows for Local Llama / BFG Ollama handled by " +
                "SeedLlmServersAsync + SeedModelTypeRoutesAsync)");
            return;
        }

        // Model file defaults — metadata only. Admin downloads via UI.
        var modelsRoot = _configuration?["ManagedLlm:ModelsPathOnBackend"] ?? "/models";
        var textFileName = "Qwen3.5-9B-Q4_K_M.gguf";
        var textExpectedPath = Path.Combine(modelsRoot, textFileName);
        var textSourceUrl = "https://huggingface.co/lmstudio-community/Qwen3.5-9B-GGUF/resolve/main/Qwen3.5-9B-Q4_K_M.gguf";

        var textModel = await context.LlmModelFiles
            .FirstOrDefaultAsync(f => f.CatalogSlug == "qwen35-9b-q4km" || f.FileName == textFileName);
        if (textModel is null)
        {
            const long textExpectedBytes = 5_663_777_000L;
            var (textInitialStatus, textObservedBytes) = AdoptFromDiskIfPresent(
                textExpectedPath, textExpectedBytes, logger, "Qwen3.5 9B (Q4_K_M)");
            var textComplete = textInitialStatus == Models.Configuration.ModelDownloadStatus.Complete;

            textModel = new Models.Configuration.LlmModelFile
            {
                CatalogSlug = "qwen35-9b-q4km",
                DisplayName = "Qwen3.5 9B (Q4_K_M)",
                FileName = textFileName,
                LocalPath = textExpectedPath,
                SourceUrl = textSourceUrl,
                Sha256 = "cd76ec205963b3b33350093e6904d9de16c4e666fd104e1f632d25c7f15f2a13",
                SizeBytes = textComplete ? textObservedBytes : textExpectedBytes,
                Architecture = "qwen3",
                Quantization = "Q4_K_M",
                RecommendedContextSize = LlmDefaults.ContextWindowSize,
                SupportedCapabilities = LlmModelType.TextGeneration | LlmModelType.ToolCalling | LlmModelType.Vision,
                License = "Apache-2.0",
                Status = textInitialStatus,
                ProgressPercent = textComplete ? 100 : 0,
                BytesDownloaded = textComplete ? textObservedBytes : 0,
            };
            context.LlmModelFiles.Add(textModel);
            logger?.LogInformation("Seeded LlmModelFile: {Name} (status={Status})",
                textModel.DisplayName, textModel.Status);
        }
        else
        {
            // Realign fields to canonical values, whether the row was inserted
            // by a bad earlier seed or by this seeder on a previous run when
            // the options path was different. Idempotent.
            var changed = false;
            if (textModel.CatalogSlug != "qwen35-9b-q4km")
            {
                textModel.CatalogSlug = "qwen35-9b-q4km";
                textModel.DisplayName = "Qwen3.5 9B (Q4_K_M)";
                textModel.Architecture = "qwen3";
                changed = true;
            }
            if (textModel.LocalPath != textExpectedPath)
            {
                textModel.LocalPath = textExpectedPath;
                changed = true;
            }
            if (textModel.SourceUrl != textSourceUrl)
            {
                textModel.SourceUrl = textSourceUrl;
                changed = true;
            }
            const string textSha = "cd76ec205963b3b33350093e6904d9de16c4e666fd104e1f632d25c7f15f2a13";
            if (textModel.Sha256 != textSha)
            {
                textModel.Sha256 = textSha;
                changed = true;
            }
            // Qwen3.5-9B-GGUF ships with mmproj; the model IS vision-capable
            // when llama-server is passed --mmproj. Upgrade capabilities if
            // the existing row was seeded pre-vision support.
            var expectedCaps = LlmModelType.TextGeneration | LlmModelType.ToolCalling | LlmModelType.Vision;
            if (textModel.SupportedCapabilities != expectedCaps)
            {
                textModel.SupportedCapabilities = expectedCaps;
                changed = true;
            }
            // If on-disk content doesn't exist, revert a prematurely Complete
            // status so the auto-starter picks up the download.
            if (textModel.Status == Models.Configuration.ModelDownloadStatus.Complete && !File.Exists(textModel.LocalPath))
            {
                textModel.Status = Models.Configuration.ModelDownloadStatus.NotStarted;
                textModel.ProgressPercent = 0;
                textModel.BytesDownloaded = 0;
                changed = true;
            }
            // If a failed download left the row in Failed state, reset it so
            // the auto-starter tries again this boot.
            if (textModel.Status == Models.Configuration.ModelDownloadStatus.Failed)
            {
                textModel.Status = Models.Configuration.ModelDownloadStatus.NotStarted;
                textModel.DownloadError = null;
                textModel.ProgressPercent = 0;
                textModel.BytesDownloaded = 0;
                changed = true;
            }
            // Inverse of the Complete-but-missing check: NotStarted row but
            // the final GGUF is sitting on disk (admin copied it, or a prior
            // partial DB reset wiped the row state). Adopt instead of
            // redownloading 5.6 GB over the network.
            if (TryAdoptExistingRowFromDisk(textModel, expectedBytes: 5_663_777_000L, logger))
            {
                changed = true;
            }
            if (changed)
            {
                textModel.UpdatedAt = DateTime.UtcNow;
                logger?.LogInformation("Realigned existing Qwen3.5-9B row to canonical values");
            }
        }

        var embedFileName = "nomic-embed-text-v1.5.Q8_0.gguf";
        var embedExpectedPath = Path.Combine(modelsRoot, embedFileName);
        var embedSourceUrl = "https://huggingface.co/nomic-ai/nomic-embed-text-v1.5-GGUF/resolve/main/nomic-embed-text-v1.5.Q8_0.gguf";

        var embedModel = await context.LlmModelFiles
            .FirstOrDefaultAsync(f => f.CatalogSlug == "nomic-embed-v15-q8" || f.FileName == embedFileName);
        if (embedModel is null)
        {
            const long embedExpectedBytes = 146_625_472L;
            var (embedInitialStatus, embedObservedBytes) = AdoptFromDiskIfPresent(
                embedExpectedPath, embedExpectedBytes, logger, "Nomic Embed Text v1.5 (Q8_0)");
            var embedComplete = embedInitialStatus == Models.Configuration.ModelDownloadStatus.Complete;

            embedModel = new Models.Configuration.LlmModelFile
            {
                CatalogSlug = "nomic-embed-v15-q8",
                DisplayName = "Nomic Embed Text v1.5 (Q8_0)",
                FileName = embedFileName,
                LocalPath = embedExpectedPath,
                SourceUrl = embedSourceUrl,
                Sha256 = "3e24342164b3d94991ba9692fdc0dd08e3fd7362e0aacc396a9a5c54a544c3b7",
                SizeBytes = embedComplete ? embedObservedBytes : embedExpectedBytes,
                Architecture = "nomic-embed",
                Quantization = "Q8_0",
                RecommendedContextSize = 8192,
                EmbeddingDimension = 768,
                SupportedCapabilities = LlmModelType.Embedding,
                License = "Apache-2.0",
                Status = embedInitialStatus,
                ProgressPercent = embedComplete ? 100 : 0,
                BytesDownloaded = embedComplete ? embedObservedBytes : 0,
            };
            context.LlmModelFiles.Add(embedModel);
            logger?.LogInformation("Seeded LlmModelFile: {Name} (status={Status})",
                embedModel.DisplayName, embedModel.Status);
        }
        else
        {
            var changed = false;
            if (embedModel.CatalogSlug != "nomic-embed-v15-q8") { embedModel.CatalogSlug = "nomic-embed-v15-q8"; changed = true; }
            if (embedModel.LocalPath != embedExpectedPath) { embedModel.LocalPath = embedExpectedPath; changed = true; }
            if (embedModel.SourceUrl != embedSourceUrl) { embedModel.SourceUrl = embedSourceUrl; changed = true; }
            if (embedModel.EmbeddingDimension != 768) { embedModel.EmbeddingDimension = 768; changed = true; }
            const string embedSha = "3e24342164b3d94991ba9692fdc0dd08e3fd7362e0aacc396a9a5c54a544c3b7";
            if (embedModel.Sha256 != embedSha) { embedModel.Sha256 = embedSha; changed = true; }
            if (embedModel.Status == Models.Configuration.ModelDownloadStatus.Complete && !File.Exists(embedModel.LocalPath))
            {
                embedModel.Status = Models.Configuration.ModelDownloadStatus.NotStarted;
                embedModel.ProgressPercent = 0;
                embedModel.BytesDownloaded = 0;
                changed = true;
            }
            if (embedModel.Status == Models.Configuration.ModelDownloadStatus.Failed)
            {
                embedModel.Status = Models.Configuration.ModelDownloadStatus.NotStarted;
                embedModel.DownloadError = null;
                embedModel.ProgressPercent = 0;
                embedModel.BytesDownloaded = 0;
                changed = true;
            }
            if (TryAdoptExistingRowFromDisk(embedModel, expectedBytes: 146_625_472L, logger))
            {
                changed = true;
            }
            if (changed)
            {
                embedModel.UpdatedAt = DateTime.UtcNow;
                logger?.LogInformation("Realigned existing Nomic model row to canonical values");
            }
        }

        // Vision projector — companion file that turns Qwen3.5-9B into a vision
        // model when llama-server is passed --mmproj. Downloaded alongside the
        // text GGUF so vision routing works out of the box.
        var mmprojFileName = "mmproj-Qwen3.5-9B-BF16.gguf";
        var mmprojExpectedPath = Path.Combine(modelsRoot, mmprojFileName);
        var mmprojSourceUrl = "https://huggingface.co/lmstudio-community/Qwen3.5-9B-GGUF/resolve/main/mmproj-Qwen3.5-9B-BF16.gguf";

        var mmprojModel = await context.LlmModelFiles
            .FirstOrDefaultAsync(f => f.CatalogSlug == "qwen35-9b-mmproj" || f.FileName == mmprojFileName);
        if (mmprojModel is null)
        {
            const long mmprojExpectedBytes = 966_000_000L;
            var (mmprojInitialStatus, mmprojObservedBytes) = AdoptFromDiskIfPresent(
                mmprojExpectedPath, mmprojExpectedBytes, logger,
                "Qwen3.5 9B Vision Projector (mmproj, BF16)");
            var mmprojComplete = mmprojInitialStatus == Models.Configuration.ModelDownloadStatus.Complete;

            mmprojModel = new Models.Configuration.LlmModelFile
            {
                CatalogSlug = "qwen35-9b-mmproj",
                DisplayName = "Qwen3.5 9B Vision Projector (mmproj, BF16)",
                FileName = mmprojFileName,
                LocalPath = mmprojExpectedPath,
                SourceUrl = mmprojSourceUrl,
                Sha256 = "330d17547bfdbcd0e7a0cb3f4b06b4ceeac0aaa1e449122d9d66ef957aeb74b3",
                SizeBytes = mmprojComplete ? mmprojObservedBytes : mmprojExpectedBytes,
                Architecture = "qwen3-vl-mmproj",
                Quantization = "BF16",
                SupportedCapabilities = LlmModelType.Vision,
                License = "Apache-2.0",
                Status = mmprojInitialStatus,
                ProgressPercent = mmprojComplete ? 100 : 0,
                BytesDownloaded = mmprojComplete ? mmprojObservedBytes : 0,
            };
            context.LlmModelFiles.Add(mmprojModel);
            logger?.LogInformation("Seeded LlmModelFile: {Name} (status={Status})",
                mmprojModel.DisplayName, mmprojModel.Status);
        }
        else
        {
            var changed = false;
            if (mmprojModel.CatalogSlug != "qwen35-9b-mmproj") { mmprojModel.CatalogSlug = "qwen35-9b-mmproj"; changed = true; }
            if (mmprojModel.LocalPath != mmprojExpectedPath) { mmprojModel.LocalPath = mmprojExpectedPath; changed = true; }
            if (mmprojModel.SourceUrl != mmprojSourceUrl) { mmprojModel.SourceUrl = mmprojSourceUrl; changed = true; }
            const string mmprojSha = "330d17547bfdbcd0e7a0cb3f4b06b4ceeac0aaa1e449122d9d66ef957aeb74b3";
            if (mmprojModel.Sha256 != mmprojSha) { mmprojModel.Sha256 = mmprojSha; changed = true; }
            if (mmprojModel.Status == Models.Configuration.ModelDownloadStatus.Complete && !File.Exists(mmprojModel.LocalPath))
            {
                mmprojModel.Status = Models.Configuration.ModelDownloadStatus.NotStarted;
                mmprojModel.ProgressPercent = 0;
                mmprojModel.BytesDownloaded = 0;
                changed = true;
            }
            if (mmprojModel.Status == Models.Configuration.ModelDownloadStatus.Failed)
            {
                mmprojModel.Status = Models.Configuration.ModelDownloadStatus.NotStarted;
                mmprojModel.DownloadError = null;
                mmprojModel.ProgressPercent = 0;
                mmprojModel.BytesDownloaded = 0;
                changed = true;
            }
            if (TryAdoptExistingRowFromDisk(mmprojModel, expectedBytes: 966_000_000L, logger))
            {
                changed = true;
            }
            if (changed)
            {
                mmprojModel.UpdatedAt = DateTime.UtcNow;
                logger?.LogInformation("Realigned existing mmproj model row");
            }
        }

        await context.SaveChangesAsync();

        // Managed instance configs + associated LlmServer rows. The LlmServer
        // URL is a placeholder; the orchestrator rewrites it on first Start to
        // the correct container DNS name (backend-in-docker) or localhost port
        // (native backend).
        // Stack-scoped container naming (ManagedLlm:StackId, else the compose
        // project label) — the retrofit below rewrites managed LlmServer URLs
        // to the same container DNS name the lifecycle will spawn.
        var managedOptions = configuration.GetSection(Services.Llm.Managed.ManagedLlmOptions.SectionName)
            .Get<Services.Llm.Managed.ManagedLlmOptions>() ?? new Services.Llm.Managed.ManagedLlmOptions();

        await SeedManagedInstanceAsync(
            context,
            logger,
            managedOptions,
            name: "qwen-text",
            modelFileId: textModel.Id,
            hostPort: 8100,
            contextSize: LlmDefaults.ContextWindowSize, // 131072 (128k)
            parallel: 1,
            capabilities: LlmModelType.TextGeneration | LlmModelType.ToolCalling | LlmModelType.Vision,
            variant: Models.Configuration.LlmRuntimeVariant.Cuda,
            gpuLayers: 99,
            embeddingMode: false,
            mmprojModelFileId: mmprojModel.Id);

        await SeedManagedInstanceAsync(
            context,
            logger,
            managedOptions,
            name: "nomic-embed",
            modelFileId: embedModel.Id,
            hostPort: 8101,
            contextSize: 8192,
            parallel: 1,
            capabilities: LlmModelType.Embedding,
            variant: Models.Configuration.LlmRuntimeVariant.Cpu,
            gpuLayers: 0,
            embeddingMode: true,
            // Embedding models pool every token of the input in a single
            // forward pass. Physical batch + ubatch must cover the longest
            // single input (up to n_ctx_train = 8192 for Nomic v1.5).
            // Without these llama-server defaults ubatch=512 and HTTP 500s
            // on any text over ~400 tokens.
            batchSize: 8192,
            uBatchSize: 8192);
    }

    private static async Task SeedManagedInstanceAsync(
        SailboatNexusContext context,
        ILogger? logger,
        Services.Llm.Managed.ManagedLlmOptions managedOptions,
        string name,
        int modelFileId,
        int hostPort,
        int contextSize,
        int parallel,
        LlmModelType capabilities,
        Models.Configuration.LlmRuntimeVariant variant,
        int gpuLayers,
        bool embeddingMode,
        int? mmprojModelFileId = null,
        int batchSize = 0,
        int uBatchSize = 0)
    {
        var existing = await context.ManagedLlmInstances.FirstOrDefaultAsync(i => i.Name == name);
        if (existing is not null)
        {
            var updated = false;

            // Realign mmproj link if the earlier seed didn't have it.
            if (mmprojModelFileId.HasValue && existing.MmprojModelFileId != mmprojModelFileId)
            {
                existing.MmprojModelFileId = mmprojModelFileId;
                updated = true;
                logger?.LogInformation(
                    "Linked existing managed instance '{Name}' to mmproj file {MmprojId}",
                    name, mmprojModelFileId.Value);
            }

            // One-time retrofit: we shipped nomic-embed with BatchSize=UBatchSize=0
            // which caused llama-server to default to ubatch=512 and fail on any
            // embed request over ~400 tokens. Force-realign when the canonical
            // values are set and the existing row is still on the broken default.
            if (batchSize > 0 && existing.BatchSize != batchSize)
            {
                logger?.LogInformation(
                    "Realigned managed instance '{Name}' BatchSize {Old} → {New}",
                    name, existing.BatchSize, batchSize);
                existing.BatchSize = batchSize;
                updated = true;
            }
            if (uBatchSize > 0 && existing.UBatchSize != uBatchSize)
            {
                logger?.LogInformation(
                    "Realigned managed instance '{Name}' UBatchSize {Old} → {New}",
                    name, existing.UBatchSize, uBatchSize);
                existing.UBatchSize = uBatchSize;
                updated = true;
            }

            // Retrofit G8/G11: the matching LlmServer row on older installs was
            // seeded before per-server timeout overrides and context-window
            // backfill existed. Populate both defensively — admin customizations
            // (non-null TimeoutSecondsOverride, non-null DetectedContextWindow
            // from a prior Python probe) are preserved.
            var retrofittedServer = await context.LlmServers
                .FirstOrDefaultAsync(s => s.Id == existing.LlmServerId);
            if (retrofittedServer is not null)
            {
                if (retrofittedServer.TimeoutSecondsOverride is null)
                {
                    retrofittedServer.TimeoutSecondsOverride = 120;
                    retrofittedServer.UpdatedAt = DateTime.UtcNow;
                    updated = true;
                    logger?.LogInformation(
                        "Set TimeoutSecondsOverride=120 on managed server '{Server}' (was NULL; inheriting 600s global)",
                        retrofittedServer.Name);
                }
                if (retrofittedServer.DetectedContextWindow is null)
                {
                    retrofittedServer.DetectedContextWindow = existing.ContextSize;
                    retrofittedServer.ContextWindowSource = "managed_launch_args";
                    retrofittedServer.UpdatedAt = DateTime.UtcNow;
                    updated = true;
                    logger?.LogInformation(
                        "Set DetectedContextWindow={Ctx} on managed server '{Server}' (source=managed_launch_args)",
                        existing.ContextSize, retrofittedServer.Name);
                }
                // Realign rows seeded before the slots==concurrency invariant.
                if (Services.Llm.Managed.ManagedLlmHelpers.SyncServerConcurrencyToParallel(retrofittedServer, existing.Parallel))
                {
                    retrofittedServer.UpdatedAt = DateTime.UtcNow;
                    updated = true;
                    logger?.LogInformation(
                        "Realigned managed server '{Server}' MaxConcurrentRequests to --parallel {Parallel}",
                        retrofittedServer.Name, existing.Parallel);
                }

                // Addendum 8 L1: legacy managed LlmServer rows stored URLs
                // like "http://localhost:8100" which python-in-docker cannot
                // reach. Rewrite to the container-DNS form. Python-in-docker
                // resolves the DNS via the sailnexus-llm network; the native
                // backend uses its own loopback probe URL that doesn't live
                // on this field.
                var canonicalUrl = Services.Llm.Managed.ManagedLlmHelpers
                    .BuildManagedRoutingUrl(managedOptions, existing.Id, existing.Name);
                if (!string.Equals(retrofittedServer.Url, canonicalUrl, StringComparison.Ordinal))
                {
                    logger?.LogInformation(
                        "Rewrote managed server '{Server}' URL '{Old}' → '{New}' (Python-in-docker routing)",
                        retrofittedServer.Name, retrofittedServer.Url, canonicalUrl);
                    retrofittedServer.Url = canonicalUrl;
                    retrofittedServer.UpdatedAt = DateTime.UtcNow;
                    updated = true;
                }
            }

            if (updated)
            {
                existing.UpdatedAt = DateTime.UtcNow;
                await context.SaveChangesAsync();
            }
            else
            {
                logger?.LogInformation("Managed LLM instance '{Name}' already exists, skipping", name);
            }
            return;
        }

        // Auto-create the LlmServer row the instance will own.
        // IsEnabled starts FALSE — the orchestrator flips it true once the
        // container actually starts and responds to /v1/models. Until then
        // the router skips this row entirely instead of wasting requests
        // on a down instance.
        var server = new LlmServer
        {
            Name = $"managed:{name}",
            Url = $"http://localhost:{hostPort}", // placeholder; orchestrator rewrites on first Start
            ServerType = LlmServerType.OpenAICompatible,
            Tags = "managed,local",
            IsEnabled = false,
            Priority = 1,
            Weight = 100,
            HealthStatus = LlmServerHealthStatus.Unknown,
            MaxConcurrentRequests = parallel,
            // LAN-local llama-server responds in 10-30s typical. Global
            // 600s default was sized for cold Ollama model loads and is
            // wasteful here — hung requests park router slots for 10min.
            TimeoutSecondsOverride = 120,
            // Seed DetectedContextWindow up-front so the Token Budget Panel
            // has something to render before the container first starts.
            // Orchestrator re-writes this on every IsEnabled flip anyway.
            DetectedContextWindow = contextSize,
            ContextWindowSource = "managed_launch_args",
            // Seed a CSPRNG api key now so the container is spawned
            // authenticated from the very first Start. No managed container
            // is EVER spawned without a Bearer token gating /v1/*.
            ApiKey = Services.Llm.Managed.ManagedLlmHelpers.GenerateApiKey(),
            Notes = $"Seeded managed llama-server instance ({DateTime.UtcNow:u})"
        };
        context.LlmServers.Add(server);
        await context.SaveChangesAsync();

        var instance = new Models.Configuration.ManagedLlmInstance
        {
            Name = name,
            LlmServerId = server.Id,
            LlmModelFileId = modelFileId,
            MmprojModelFileId = mmprojModelFileId,
            Variant = variant,
            HostPort = hostPort,
            ContextSize = contextSize,
            Parallel = parallel,
            GpuLayers = gpuLayers,
            EmbeddingMode = embeddingMode,
            RerankerMode = false,
            Capabilities = capabilities,
            BatchSize = batchSize,
            UBatchSize = uBatchSize,
            Status = Models.Configuration.ManagedInstanceStatus.Stopped
        };
        context.ManagedLlmInstances.Add(instance);
        await context.SaveChangesAsync();

        // Seed the model-name mapping so the router knows this server serves the given model.
        var modelFile = await context.LlmModelFiles.FindAsync(modelFileId);
        if (modelFile is not null)
        {
            context.LlmServerModelConfigs.Add(new LlmServerModelConfig
            {
                ServerId = server.Id,
                ModelName = modelFile.FileName,
                ModelType = capabilities,
                ListMode = LlmModelListMode.Whitelist,
                IsEnabled = true,
                Priority = 1,
                ContextWindowOverride = contextSize
            });
            await context.SaveChangesAsync();
        }

        logger?.LogInformation(
            "Seeded managed LLM instance '{Name}' (server={ServerId}, port={Port}, ctx={Ctx}, parallel={Par})",
            name, server.Id, hostPort, contextSize, parallel);
    }

    /// <summary>
    /// Seeds proxy provider configuration with non-sensitive settings.
    /// Credentials are read at runtime from .env via IConfiguration (ProxyProviders:IPRoyal:Username, etc.).
    /// </summary>
}
