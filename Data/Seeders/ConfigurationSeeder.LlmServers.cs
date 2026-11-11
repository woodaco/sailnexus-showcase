using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedLlmServersAsync(
        SailboatNexusContext context,
        IConfiguration configuration,
        ILogger? logger = null)
    {
        var localLlamaUrl = configuration["Llm:LocalServer:Url"];
        var hasLocalLlama = !string.IsNullOrWhiteSpace(localLlamaUrl);
        var embeddingUrl = configuration["Llm:EmbeddingServer:Url"];
        var hasEmbeddingServer = !string.IsNullOrWhiteSpace(embeddingUrl);
        // Client-side concurrency cap for "Local Llama". The fleet gate queues
        // behind this, so this is only how many requests SailNexus keeps in
        // flight — never a mirror of one node's --parallel slot count.
        var localLlamaMaxConc = configuration.GetValue("Llm:LocalServer:MaxConcurrentRequests", 4);

        // Build the seed set. "Local Llama" (text/vision/tool) is gated on
        // Llm:LocalServer:Url — on the estate that is the fleet gate
        // (LLM_GATE_URL, model fleet-default), which queues across
        // every lane itself. "Local Embed" is gated on Llm:EmbeddingServer:Url
        // and points DIRECTLY at the embedding node (text-embedding-* live in
        // their own persistent group on bfg, which the gate does not model).
        // No cross-machine fallback row is seeded: two clients each picking
        // "the free node" is how a pool gets overcommitted, so the gate is the
        // only place that decides where a request runs.
        var serversToSeed = new List<LlmServerSeed>();
        if (hasLocalLlama)
        {
            serversToSeed.Add(new LlmServerSeed(
                Name: "Local Llama",
                Url: localLlamaUrl!.Trim(),
                Priority: 1,
                Weight: 100,
                Tags: "local,gate",
                ServerType: LlmServerType.OpenAICompatible,
                IsEnabled: true,
                MaxConcurrentRequests: localLlamaMaxConc));
        }
        if (hasEmbeddingServer)
        {
            serversToSeed.Add(new LlmServerSeed(
                Name: "Local Embed",
                Url: embeddingUrl!.Trim(),
                Priority: 1,
                Weight: 100,
                Tags: "local,embedding",
                ServerType: LlmServerType.OpenAICompatible,
                IsEnabled: true));
        }
        var deepUrl = configuration["Llm:DeepServer:Url"];
        if (!string.IsNullOrWhiteSpace(deepUrl))
        {
            serversToSeed.Add(new LlmServerSeed(
                Name: "Local Deep",
                Url: deepUrl.Trim(),
                Priority: 2,  // overflow lane behind Local Llama for TextGeneration
                Weight: 100,
                Tags: "local,llamacpp,cpu,deep",
                ServerType: LlmServerType.LlamaCpp,
                IsEnabled: true,
                // Heavy CPU model: one request at a time.
                MaxConcurrentRequests: 1,
                ResourceGroup: "host-cpu",
                ResourceGroupMaxConcurrent: 1));
        }

        foreach (var serverDef in serversToSeed)
        {
            // Prefer matching by name to avoid duplicates when the URL changes across environments.
            var existingServer = await context.LlmServers
                .FirstOrDefaultAsync(s => s.Name == serverDef.Name);

            if (existingServer != null)
            {
                // If the existing URL differs from config, update it (allows config-driven URL changes)
                var existingUrl = (existingServer.Url ?? string.Empty).Trim().TrimEnd('/');
                var desiredUrl = (serverDef.Url ?? string.Empty).Trim().TrimEnd('/');

                // Treat localhost-based URLs as "defaults" that are safe to auto-correct
                var isDefaultLocalUrl =
                    existingUrl.Equals("http://localhost:1234", StringComparison.OrdinalIgnoreCase) ||
                    existingUrl.Equals("http://127.0.0.1:1234", StringComparison.OrdinalIgnoreCase) ||
                    existingUrl.Equals("http://localhost:8080", StringComparison.OrdinalIgnoreCase) ||
                    existingUrl.Equals("http://127.0.0.1:8080", StringComparison.OrdinalIgnoreCase) ||
                    existingUrl.Equals("http://host.docker.internal:8080", StringComparison.OrdinalIgnoreCase) ||
                    existingUrl.Equals("http://localhost:11434", StringComparison.OrdinalIgnoreCase) ||
                    existingUrl.Equals("http://127.0.0.1:11434", StringComparison.OrdinalIgnoreCase);

                bool changed = false;

                // Preserve user-configured values (IsEnabled, Priority, Weight).
                // The user may have changed these via the admin UI; overwriting them
                // on every startup would silently discard their changes.

                // Every seeded row is sourced authoritatively from its config
                // key — operator intent is "the config is the source of truth."
                // Always sync URL/tags/type for those rows (e.g. the move from
                // a direct llama.cpp node to the fleet gate flips LlamaCpp →
                // OpenAICompatible along with the URL).
                var isEnvVarSourced = serverDef.Name is "Local Llama" or "Local Embed" or "Local Deep";

                if (!string.IsNullOrWhiteSpace(desiredUrl) &&
                    !existingUrl.Equals(desiredUrl, StringComparison.OrdinalIgnoreCase) &&
                    (isEnvVarSourced || isDefaultLocalUrl || string.IsNullOrWhiteSpace(existingUrl)))
                {
                    existingServer.Url = serverDef.Url ?? string.Empty;
                    changed = true;
                }
                if (isEnvVarSourced &&
                    (existingServer.Tags != serverDef.Tags || existingServer.ServerType != serverDef.ServerType))
                {
                    existingServer.Tags = serverDef.Tags;
                    existingServer.ServerType = serverDef.ServerType;
                    changed = true;
                }

                // Keep the resource-group assignment in sync for env-var-sourced
                // rows — the operator's host topology is the source of truth for
                // which servers share a physical resource.
                if (isEnvVarSourced &&
                    (existingServer.ResourceGroup != serverDef.ResourceGroup ||
                     existingServer.ResourceGroupMaxConcurrent != serverDef.ResourceGroupMaxConcurrent))
                {
                    existingServer.ResourceGroup = serverDef.ResourceGroup;
                    existingServer.ResourceGroupMaxConcurrent = serverDef.ResourceGroupMaxConcurrent;
                    changed = true;
                }

                // Concurrency cap is operator config too. Sync it for
                // env-var-sourced rows so a change takes effect without a DB
                // wipe. The
                // floor-bump below explicitly skips these rows so a deliberate
                // cap of 1 is not raised back to the default floor.
                if (isEnvVarSourced &&
                    existingServer.MaxConcurrentRequests != serverDef.MaxConcurrentRequests)
                {
                    logger?.LogInformation(
                        "Synced LLM server '{Name}' MaxConcurrentRequests: {Old} → {New} (operator topology)",
                        existingServer.Name, existingServer.MaxConcurrentRequests, serverDef.MaxConcurrentRequests);
                    existingServer.MaxConcurrentRequests = serverDef.MaxConcurrentRequests;
                    changed = true;
                }

                // ModelTag backfill removed — per-model names now live on
                // LlmServerModelConfig, seeded separately by the model-type
                // routing seeder.

                if (changed)
                {
                    existingServer.UpdatedAt = DateTime.UtcNow;
                    context.Entry(existingServer).State = EntityState.Modified;
                    logger?.LogInformation(
                        "Updated LLM server '{Name}': Enabled={Enabled}, Priority={Priority}, Weight={Weight}",
                        existingServer.Name, existingServer.IsEnabled, existingServer.Priority, existingServer.Weight);
                }
                else
                {
                    logger?.LogInformation(
                        "LLM server '{Name}' already exists at {Url}, skipping",
                        existingServer.Name, existingServer.Url);
                }
                continue;
            }

            var server = new LlmServer
            {
                Name = serverDef.Name,
                Url = serverDef.Url ?? string.Empty,
                Priority = serverDef.Priority,
                Weight = serverDef.Weight,
                MaxConcurrentRequests = serverDef.MaxConcurrentRequests,
                ResourceGroup = serverDef.ResourceGroup,
                ResourceGroupMaxConcurrent = serverDef.ResourceGroupMaxConcurrent,
                IsEnabled = serverDef.IsEnabled,
                HealthStatus = LlmServerHealthStatus.Unknown,
                ConsecutiveFailures = 0,
                TotalRequestsProcessed = 0,
                TotalSuccessfulRequests = 0,
                TotalFailedRequests = 0,
                AverageResponseTimeMs = 0,
                Tags = serverDef.Tags,
                ServerType = serverDef.ServerType,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await context.LlmServers.AddAsync(server);
            logger?.LogInformation("Seeded LLM server: {Name} at {Url}", server.Name, server.Url);
        }

        // One-shot floor bump: raise BYO servers still at the legacy
        // MaxConcurrentRequests=1 default up to the floor (3), fixing
        // single-slot bottlenecks. Scoped to non-managed rows still at
        // EXACTLY 1: managed rows must mirror their --parallel slot count
        // (which may legitimately be 1), and a deliberately-set 2 is left
        // alone. Anything >= the floor or admin-tuned is untouched.
        // Env-var-sourced rows are operator-pinned via config — never bump them.
        var pinnedNames = new[] { "Local Llama", "Local Embed", "Local Deep", "Local Vision" };
        var stuckAtOne = await context.LlmServers
            .Where(s => s.ManagedInstance == null
                     && s.MaxConcurrentRequests == 1
                     && !pinnedNames.Contains(s.Name))
            .ToListAsync();
        foreach (var s in stuckAtOne)
        {
            var old = s.MaxConcurrentRequests;
            s.MaxConcurrentRequests = LlmDefaults.MaxConcurrentRequestsPerServer;
            s.UpdatedAt = DateTime.UtcNow;
            logger?.LogInformation(
                "Raised LLM server '{Name}' MaxConcurrentRequests: {Old} → {New} (bottleneck fix)",
                s.Name, old, s.MaxConcurrentRequests);
        }

        await RetireSeededBfgOllamaAsync(context, logger);

        await context.SaveChangesAsync();

        // Log final state of LLM servers for debugging
        var allServers = await context.LlmServers.ToListAsync();
        logger?.LogInformation("Current LLM servers in database ({Count} total):", allServers.Count);
        foreach (var s in allServers.OrderBy(x => x.Priority))
        {
            logger?.LogInformation(
                "  → ID={Id}, Name='{Name}', URL={Url}, Enabled={Enabled}, Priority={Priority}",
                s.Id, s.Name, s.Url, s.IsEnabled, s.Priority);
        }
    }

    /// <summary>
    /// URLs the retired "BFG Ollama" seed row was ever written with. A row
    /// still at one of these is a seed default, not an admin choice.
    /// Deployment-specific seed URLs can be added through the comma-separated
    /// <c>LLM_RETIRED_SEED_URLS</c> environment variable.
    /// </summary>
    private static IEnumerable<string> RetiredBfgOllamaSeedUrls =>
        new[] { "http://100.113.123.4:11434" }.Concat(
            (Environment.GetEnvironmentVariable("LLM_RETIRED_SEED_URLS") ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(url => url.TrimEnd('/')));

    /// <summary>
    /// The "BFG Ollama" row used to be seeded on every install as a
    /// cross-machine fallback. That Ollama is gone, and client-side failover
    /// between machines is exactly what the fleet gate exists to replace, so
    /// it is no longer seeded. Existing rows still at a seed-default URL are
    /// disabled together with their routes; a row an admin repointed
    /// elsewhere is theirs and is left alone. Idempotent.
    /// </summary>
    private static async Task RetireSeededBfgOllamaAsync(
        SailboatNexusContext context, ILogger? logger = null)
    {
        var rows = await context.LlmServers
            .Where(s => s.Name == "BFG Ollama" && s.ManagedInstance == null)
            .ToListAsync();
        foreach (var row in rows)
        {
            var url = (row.Url ?? string.Empty).Trim().TrimEnd('/');
            if (!RetiredBfgOllamaSeedUrls.Contains(url, StringComparer.OrdinalIgnoreCase)) continue;

            var routes = await context.ModelTypeRoutes
                .Where(r => r.ServerId == row.Id && r.IsEnabled)
                .ToListAsync();
            foreach (var r in routes)
            {
                r.IsEnabled = false;
                r.UpdatedAt = DateTime.UtcNow;
            }
            if (row.IsEnabled || routes.Count > 0)
            {
                row.IsEnabled = false;
                row.UpdatedAt = DateTime.UtcNow;
                logger?.LogInformation(
                    "Disabled retired seed server 'BFG Ollama' at {Url} and {Count} route(s) — generation goes through the fleet gate",
                    row.Url, routes.Count);
            }
        }
    }

    /// <summary>
    /// Shape for a config-driven LLM server seed row. Replaces the prior
    /// anonymous-array branching so optional servers can be added
    /// conditionally.
    /// </summary>
    private sealed record LlmServerSeed(
        string Name,
        string Url,
        int Priority,
        int Weight,
        string Tags,
        LlmServerType ServerType,
        bool IsEnabled,
        int MaxConcurrentRequests = LlmDefaults.MaxConcurrentRequestsPerServer,
        string? ResourceGroup = null,
        int? ResourceGroupMaxConcurrent = null);

    /// <summary>
    /// Seeds the default managed-LLM configuration: one GGUF file metadata
    /// row + one managed instance config per model type (text and embedding)
    /// with tuning that matches the legacy LlmDefaults the app was using against
    /// the old external llama-server. The model files are NOT downloaded here —
    /// admin clicks "Download" in the UI. Instances are created in Stopped state
    /// with their associated LlmServer rows, ready to Start once the model file
    /// arrives.
    ///
    /// Idempotent: each row is guarded by a name/slug uniqueness check so this
    /// can run on every startup without duplicating.
    /// </summary>
}
