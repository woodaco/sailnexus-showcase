using Microsoft.EntityFrameworkCore;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedModelTypeRoutesAsync(
        SailboatNexusContext context,
        IConfiguration configuration,
        ILogger? logger = null)
    {
        // Managed servers start as IsEnabled=false and get enabled by the
        // orchestrator when their container actually starts. Routes still need
        // to be seeded for them up front so the router has somewhere to route
        // the moment they come online. So pull ALL servers, not just enabled.
        var allServers = await context.LlmServers.ToListAsync();

        if (allServers.Count == 0)
        {
            logger?.LogInformation("No servers found, skipping model type route seed");
            return;
        }

        // Build a name→server lookup for explicit routing
        var serversByName = allServers.ToDictionary(s => s.Name, s => s);

        // Resolve the actual GGUF filename for the managed text/vision model
        // so routes match what llama-server advertises on /v1/models (basename
        // of the --model arg). Previously this used LlmDefaults.ModelName
        // (the Ollama tag form without .gguf), causing every managed route
        // to be flagged "(saved)" / "Saved model not currently loaded" in the
        // Model Routing UI until the admin manually re-selected the model.
        var qwenTextFileName = await context.LlmModelFiles
            .Where(f => f.CatalogSlug == "qwen35-9b-q4km")
            .Select(f => f.FileName)
            .FirstOrDefaultAsync() ?? "Qwen3.5-9B-Q4_K_M.gguf";

        // ManagedLlm:Enabled=false (the estate: dev, E2E, BFG prod) routes to
        // the config-driven Local Llama (the fleet gate) / Local Embed rows.
        // ManagedLlm:Enabled=true routes to the managed:* rows. There is no
        // cross-machine fallback row in either — the gate does the queueing
        // and spilling. ManagedLlm:Enabled defaults to true via
        // ManagedLlmOptions, so a stack with no overrides hits the managed
        // branch.
        var managedLlmEnabled = configuration.GetValue("ManagedLlm:Enabled", true);

        // Config-driven model ids + embedding target for the external
        // (non-managed) topology. Multi-model llama-servers advertise bare
        // stems on /v1/models and reject the ".gguf" filename, so dev/e2e set
        // Llm:LocalServer:Model / Llm:EmbeddingServer:Model to the bare stem.
        // When Llm:EmbeddingServer:Url is set, embeddings route to a separate
        // "Local Embed" server (CPU box) instead of sharing "Local Llama".
        // All default to the managed GGUF filenames + single-server behaviour,
        // so BFG (prod) is unchanged when these keys are unset.
        var localTextModelId = configuration["Llm:LocalServer:Model"];
        if (string.IsNullOrWhiteSpace(localTextModelId)) localTextModelId = qwenTextFileName;
        // Vision rides Local Llama. The fleet gate's fleet-default takes images,
        // so by default Vision uses the text model id; Llm:LocalServer:VisionModel
        // exists only for a deployment that deliberately wants a specific
        // multimodal model id (verify it against the gate's /v1/models).
        var visionModelId = configuration["Llm:LocalServer:VisionModel"];
        if (string.IsNullOrWhiteSpace(visionModelId)) visionModelId = localTextModelId;
        var hasEmbeddingServer = !string.IsNullOrWhiteSpace(configuration["Llm:EmbeddingServer:Url"]);
        var embeddingServerName = hasEmbeddingServer ? "Local Embed" : "Local Llama";
        const string visionServerName = "Local Llama";
        var embeddingModelId = configuration["Llm:EmbeddingServer:Model"];
        if (string.IsNullOrWhiteSpace(embeddingModelId)) embeddingModelId = "nomic-embed-text-v1.5.Q8_0.gguf";
        // Optional heavy CPU reasoning server. Only seeded when Llm:DeepServer:Url
        // is set — which dev DELIBERATELY leaves unset: the workstation's heavy
        // judges live on the one-model-at-a-time :8084 that Hermes ask_judge owns,
        // and auto-cascading SailNexus onto it would serialize against the Hermes
        // judge. With no "Local Deep" server seeded, this P2 route entry is skipped
        // by the serversByName lookup below (harmless). It exists for a topology
        // where a dedicated, non-shared deep box is available.
        var deepTextModelId = configuration["Llm:DeepServer:Model"];
        if (string.IsNullOrWhiteSpace(deepTextModelId)) deepTextModelId = "Qwen3-Next-80B-A3B-Thinking-Q4_K_M";

        // The managed Qwen3.5-9B model is vision-capable when llama-server
        // runs with the mmproj projector (auto-downloaded alongside the base
        // GGUF). On BFG, the operator's Local Llama instance similarly serves
        // the same logical model — so the same GGUF filename is the canonical
        // ModelId regardless of which server hosts the model.
        var routeEntries = managedLlmEnabled
            ? new (LlmModelType ModelType, string ServerName, string ModelId, int Priority)[]
              {
                  (LlmModelType.TextGeneration, "managed:qwen-text",   qwenTextFileName,                  1),
                  (LlmModelType.Embedding,      "managed:nomic-embed", "nomic-embed-text-v1.5.Q8_0.gguf", 1),
                  (LlmModelType.Vision,         "managed:qwen-text",   qwenTextFileName,                  1),
              }
            : new (LlmModelType ModelType, string ServerName, string ModelId, int Priority)[]
              {
                  (LlmModelType.TextGeneration, "Local Llama",       localTextModelId,               1),
                  (LlmModelType.TextGeneration, "Local Deep",        deepTextModelId,                2),
                  (LlmModelType.Embedding,      embeddingServerName, embeddingModelId,               1),
                  (LlmModelType.Vision,         visionServerName,    visionModelId,                  1),
              };

        // GC any stale managed:* routes that were seeded before
        // ManagedLlm:Enabled flipped to false. Idempotent — first run on
        // BFG removes the carryover from a prior managed-mode deploy;
        // subsequent runs are no-ops.
        if (!managedLlmEnabled)
        {
            await PruneStaleManagedRoutesAsync(context, logger);
        }

        var createdCount = 0;
        var updatedCount = 0;

        foreach (var (modelType, serverName, modelId, priority) in routeEntries)
        {
            if (!serversByName.TryGetValue(serverName, out var server))
            {
                logger?.LogWarning("Server '{ServerName}' not found for {ModelType} route, skipping", serverName, modelType);
                continue;
            }

            var existing = await context.ModelTypeRoutes
                .FirstOrDefaultAsync(r => r.ModelType == modelType && r.ServerId == server.Id);

            if (existing != null)
            {
                // Route already exists — preserve user-configured values (ModelId, Priority).
                // The user may have changed these via the admin UI; overwriting them
                // on every startup would silently discard their changes.
            }
            else
            {
                var route = new ModelTypeRoute
                {
                    ModelType = modelType,
                    TargetType = RouteTargetType.LocalServer,
                    ServerId = server.Id,
                    ProviderId = null,
                    ModelId = modelId,
                    Priority = priority,
                    IsEnabled = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await context.ModelTypeRoutes.AddAsync(route);
                createdCount++;
            }
        }

        // One-time realignment for installs seeded before the fix: the
        // pre-fix seeder stored the Ollama tag form ("Qwen3.5-9B-Q4_K_M")
        // as ModelId on managed:qwen-text routes. The managed llama-server
        // container reports the GGUF filename ("Qwen3.5-9B-Q4_K_M.gguf")
        // on /v1/models, so the UI flags the mismatch with "(saved)" /
        // "Saved model not currently loaded". Only touch routes whose
        // ModelId EXACTLY matches the legacy tag — admin customizations
        // to other model names are preserved.
        const string legacyTextTag = "Qwen3.5-9B-Q4_K_M";
        if (serversByName.TryGetValue("managed:qwen-text", out var managedQwenServer))
        {
            var staleRoutes = await context.ModelTypeRoutes
                .Where(r => r.ServerId == managedQwenServer.Id
                         && r.ModelId == legacyTextTag
                         && (r.ModelType == LlmModelType.TextGeneration
                             || r.ModelType == LlmModelType.Vision
                             || r.ModelType == LlmModelType.ToolCalling))
                .ToListAsync();
            foreach (var r in staleRoutes)
            {
                logger?.LogInformation(
                    "Realigned managed:qwen-text {ModelType} route ModelId '{Old}' → '{New}'",
                    r.ModelType, r.ModelId, qwenTextFileName);
                r.ModelId = qwenTextFileName;
                r.UpdatedAt = DateTime.UtcNow;
                updatedCount++;
            }
        }

        // Realign the EXTERNAL (non-managed) dev/BFG topology routes when the
        // operator repoints the stack via config (e.g. the 2026-06 llm-stack
        // rebuild: text 9B → gpt-oss-20b, deep 122B@:8083 → Qwen3-Next-80B@:8084,
        // vision decoupled to InternVL3). Existing routes are otherwise preserved
        // by the create-only loop above, so a topology flip would silently keep
        // pointing at the dead model/port. Only routes whose ModelId EXACTLY
        // matches a known prior default are touched — admin UI customizations are
        // preserved. Each is gated on its config key being set (prod/unset = no-op).
        if (!managedLlmEnabled)
        {
            // (serverName, configuredModelId, legacy-defaults-to-replace, model types)
            var externalRealignments = new (string ServerName, string DesiredModelId, string[] LegacyIds, LlmModelType[] Types)[]
            {
                ("Local Llama", localTextModelId,
                    // Every id a direct-node Local Llama was ever seeded with
                    // (the 9B on :8082, the brief gpt-oss on :8081). Once
                    // Local Llama is the fleet gate these realign to its
                    // configured id (fleet-default).
                    new[] { "Qwen3.5-9B-Q4_K_M", "Qwen3.5-9B-Q4_K_M.gguf", "gpt-oss-20b", "gpt-oss-20b-Q4_K_M" },
                    new[] { LlmModelType.TextGeneration, LlmModelType.ToolCalling }),
                ("Local Llama", visionModelId,
                    new[] { "Qwen3.5-9B-Q4_K_M", "Qwen3.5-9B-Q4_K_M.gguf", "InternVL3-8B-Instruct-Q4_K_M" },
                    new[] { LlmModelType.Vision }),
                ("Local Embed", embeddingModelId,
                    // The direct :8082 CPU embedder's stem and GGUF forms.
                    new[] { "nomic-embed-text-v1.5.Q8_0", "nomic-embed-text-v1.5.Q8_0.gguf" },
                    new[] { LlmModelType.Embedding }),
                ("Local Deep", deepTextModelId,
                    new[] { "Qwen3.5-122B-A10B", "Qwen3.5-122B-A10B-UD-Q4_K_XL", "Qwen3.5-122B-A10B-UD-Q4_K_XL-00001-of-00003" },
                    new[] { LlmModelType.TextGeneration, LlmModelType.ToolCalling }),
            };
            foreach (var (serverName, desiredModelId, legacyIds, types) in externalRealignments)
            {
                if (string.IsNullOrWhiteSpace(desiredModelId)) continue;
                if (!serversByName.TryGetValue(serverName, out var srv)) continue;
                var stale = await context.ModelTypeRoutes
                    .Where(r => r.ServerId == srv.Id
                             && types.Contains(r.ModelType)
                             && r.ModelId != desiredModelId
                             && legacyIds.Contains(r.ModelId))
                    .ToListAsync();
                foreach (var r in stale)
                {
                    logger?.LogInformation(
                        "Realigned external '{Server}' {ModelType} route ModelId '{Old}' → '{New}' (config repoint)",
                        serverName, r.ModelType, r.ModelId, desiredModelId);
                    r.ModelId = desiredModelId;
                    r.UpdatedAt = DateTime.UtcNow;
                    updatedCount++;
                }
            }

            // Vision moved back onto Local Llama (the gate). The create-loop
            // above adds the Local Llama Vision route; remove the stale Vision
            // route the direct-node topology put on Local Embed (the :8082 CPU
            // box) so there aren't two P1 Vision routes. Scoped to the exact
            // legacy ids — an admin-chosen Vision model there is left intact.
            if (serversByName.TryGetValue("Local Embed", out var localEmbedSrv))
            {
                var legacyVisionIds = new[] { "InternVL3-8B-Instruct-Q4_K_M", "Qwen3.5-9B-Q4_K_M", "Qwen3.5-9B-Q4_K_M.gguf" };
                var staleVision = await context.ModelTypeRoutes
                    .Where(r => r.ServerId == localEmbedSrv.Id
                             && r.ModelType == LlmModelType.Vision
                             && legacyVisionIds.Contains(r.ModelId))
                    .ToListAsync();
                if (staleVision.Count > 0)
                {
                    context.ModelTypeRoutes.RemoveRange(staleVision);
                    updatedCount += staleVision.Count;
                    logger?.LogInformation(
                        "Removed {Count} stale 'Local Embed' Vision route(s) — vision is served by '{VisionServer}'",
                        staleVision.Count, visionServerName);
                }
            }
        }

        if (createdCount > 0 || updatedCount > 0)
        {
            await context.SaveChangesAsync();

            logger?.LogInformation(
                "Model type routes: created {CreatedCount}, updated {UpdatedCount} across {ModelTypeCount} model types",
                createdCount, updatedCount, 3 /* TextGeneration, Embedding, Vision */);
        }
        else
        {
            logger?.LogInformation("All model type routes already up to date");
        }

        // Seed ToolCalling routes by cloning the TextGeneration chain. Models
        // that handle text generation are the same ones that do tool calling,
        // so the default chain is identical. Guarded by an existence check so
        // we don't overwrite user customizations on subsequent startups.
        await SeedToolCallingRoutesFromTextGenerationAsync(context, logger);

        // Upgrade existing model configs: OR in the ToolCalling flag on text-gen
        // models whose names match known tool-capable families. Idempotent.
        await UpgradeToolCallingFlagsOnExistingModelsAsync(context, logger);
    }

    /// <summary>
    /// GC for installs that were seeded under <c>ManagedLlm:Enabled=true</c>
    /// and later flipped to <c>false</c> (e.g. on BFG when it switched from
    /// auto-spawning managed instances to the config-driven Local Llama). Removes ModelTypeRoutes pointing at managed:* server
    /// rows AND disables those LlmServer rows so the admin UI doesn't keep
    /// flagging them as enabled-but-offline. The managed instance rows
    /// themselves are left in place — they're cheap, and re-enabling
    /// <c>ManagedLlm:Enabled</c> later should be a flag flip, not a re-seed.
    /// Idempotent: zero rows touched if the install never used managed.
    /// </summary>
    private static async Task PruneStaleManagedRoutesAsync(
        SailboatNexusContext context, ILogger? logger = null)
    {
        // Server names use the convention "managed:{instance-name}" set by
        // ManagedLlmOrchestrator.RegisterServer.
        var managedServers = await context.LlmServers
            .Where(s => s.Name.StartsWith("managed:"))
            .ToListAsync();
        if (managedServers.Count == 0)
        {
            return;
        }

        var managedServerIds = managedServers.Select(s => s.Id).ToHashSet();

        var staleRoutes = await context.ModelTypeRoutes
            .Where(r => r.ServerId.HasValue && managedServerIds.Contains(r.ServerId.Value))
            .ToListAsync();
        if (staleRoutes.Count > 0)
        {
            context.ModelTypeRoutes.RemoveRange(staleRoutes);
            logger?.LogInformation(
                "Pruned {Count} ModelTypeRoute rows pointing at managed:* servers (ManagedLlm disabled)",
                staleRoutes.Count);
        }

        // Also disable the managed LlmServer rows. The router's
        // EffectivelyEnabled check would already skip them (no instance
        // running → HealthStatus=Offline) but explicit IsEnabled=false
        // is clearer in the admin UI and prevents accidental re-enable.
        var disabledCount = 0;
        foreach (var s in managedServers.Where(s => s.IsEnabled))
        {
            s.IsEnabled = false;
            s.UpdatedAt = DateTime.UtcNow;
            disabledCount++;
        }
        if (disabledCount > 0)
        {
            logger?.LogInformation(
                "Disabled {Count} managed:* LlmServer rows (ManagedLlm disabled)",
                disabledCount);
        }

        if (staleRoutes.Count > 0 || disabledCount > 0)
        {
            await context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Idempotent upgrade pass: for every LlmServerModelConfig that already has
    /// TextGeneration set, check whether its model name matches a known
    /// tool-calling family prefix. If it does and the row is missing the
    /// ToolCalling flag, OR it in.
    /// </summary>
    private static async Task UpgradeToolCallingFlagsOnExistingModelsAsync(
        SailboatNexusContext context, ILogger? logger = null)
    {
        var configs = await context.LlmServerModelConfigs.ToListAsync();
        int upgraded = 0;
        foreach (var cfg in configs)
        {
            if (!cfg.ModelType.HasFlag(LlmModelType.TextGeneration)) continue;
            if (cfg.ModelType.HasFlag(LlmModelType.ToolCalling)) continue;

            var lower = cfg.ModelName.ToLowerInvariant();
            var baseName = lower.Contains(':') ? lower.Split(':')[0] : lower;
            if (!SailNexus.Managers.Concrete.Configuration.Llm.LlmServerModelManager.MatchesToolCallingFamily(baseName)) continue;

            cfg.ModelType |= LlmModelType.ToolCalling;
            cfg.UpdatedAt = DateTime.UtcNow;
            upgraded++;
        }
        if (upgraded > 0)
        {
            await context.SaveChangesAsync();
            logger?.LogInformation(
                "Tagged {Count} existing model configs with ToolCalling capability",
                upgraded);
        }
    }

    /// <summary>
    /// Ensures the ToolCalling route chain exists by cloning the TextGeneration
    /// chain when the ToolCalling chain is empty. Runs once per install — after
    /// the first run, user edits persist and this method becomes a no-op.
    /// </summary>
    private static async Task SeedToolCallingRoutesFromTextGenerationAsync(
        SailboatNexusContext context, ILogger? logger = null)
    {
        var toolCallingExists = await context.ModelTypeRoutes
            .AnyAsync(r => r.ModelType == LlmModelType.ToolCalling);
        if (toolCallingExists)
        {
            return;
        }

        var textRoutes = await context.ModelTypeRoutes
            .Where(r => r.ModelType == LlmModelType.TextGeneration)
            .OrderBy(r => r.Priority)
            .AsNoTracking()
            .ToListAsync();

        if (textRoutes.Count == 0)
        {
            logger?.LogInformation("No TextGeneration routes exist yet; skipping ToolCalling clone");
            return;
        }

        var now = DateTime.UtcNow;
        foreach (var t in textRoutes)
        {
            await context.ModelTypeRoutes.AddAsync(new ModelTypeRoute
            {
                ModelType = LlmModelType.ToolCalling,
                TargetType = t.TargetType,
                ServerId = t.ServerId,
                ProviderId = t.ProviderId,
                ModelId = t.ModelId,
                Priority = t.Priority,
                IsEnabled = t.IsEnabled,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        await context.SaveChangesAsync();
        logger?.LogInformation(
            "Seeded {Count} ToolCalling routes by cloning TextGeneration chain",
            textRoutes.Count);
    }

    /// <summary>
    /// Seeds initial LLM servers for load balancing.
    ///
    /// Topology by environment:
    /// <list type="bullet">
    /// <item><b>Estate (dev, E2E, BFG prod)</b>: <c>ManagedLlm:Enabled=false</c>.
    /// <c>Llm:LocalServer:Url</c> is the fleet gate
    /// (<c>LLM_GATE_URL</c>, model <c>fleet-default</c>) and seeds
    /// <b>Local Llama</b>; <c>Llm:EmbeddingServer:Url</c> is the embedding
    /// node (bfg <c>:1234</c>, <c>text-embedding-*</c>) and seeds
    /// <b>Local Embed</b>.</item>
    /// <item><b>Managed</b>: the managed LLM runtime (qwen-text / nomic-embed)
    /// spawns llama-server containers and auto-registers them under
    /// <c>managed:*</c> names. See <see cref="SeedManagedLlmDefaultsAsync"/>.</item>
    /// </list>
    /// </summary>
}
