# ConfigurationSeeder partial-class split

`ConfigurationSeeder` was 2440 LOC, all `public static async Task SeedXAsync`
methods composed by `SeedAllConfigurationAsync`. Static partial class lets
each seed domain live in its own file without changing the public API
(`ConfigurationSeeder.SeedXAsync(...)` calls in `Program.cs` and elsewhere
work unchanged).

## Files

| File | LOC | Owns |
|------|-----|------|
| `Data/ConfigurationSeeder.cs` | 162 | Class header + `_configuration`, `SetConfiguration`, `IsRunningInDocker`, `GetEnvironmentAwareUrl`, plus `AdoptFromDiskIfPresent` / `TryAdoptExistingRowFromDisk` model-adoption helpers used by ManagedLlm |
| `Seeders/ConfigurationSeeder.CoreConfig.cs` | 370 | `SeedLlmConfigurationAsync`, `SeedServiceUrlConfigurationAsync`, `SeedScraperServiceConfigurationAsync`, `SeedImageProcessingConfigurationAsync`, `SeedQualityThresholdsConfigurationAsync`, `HealUnreadableEncryptedColumnsAsync` |
| `Seeders/ConfigurationSeeder.SystemAndResilience.cs` | 84 | `SeedSystemSettingsAsync`, `SeedResilienceConfigurationAsync` |
| `Seeders/ConfigurationSeeder.LlmProviders.cs` | 148 | `SeedLlmProvidersAsync` |
| `Seeders/ConfigurationSeeder.LlmRoutes.cs` | 339 | `SeedModelTypeRoutesAsync` + `PruneStaleManagedRoutesAsync` + `UpgradeToolCallingFlagsOnExistingModelsAsync` + `SeedToolCallingRoutesFromTextGenerationAsync` |
| `Seeders/ConfigurationSeeder.LlmServers.cs` | 192 | `SeedLlmServersAsync` |
| `Seeders/ConfigurationSeeder.ManagedLlm.cs` | 619 | `SeedManagedLlmDefaultsAsync` + `SeedManagedInstanceAsync` |
| `Seeders/ConfigurationSeeder.ProxyProvider.cs` | 74 | `SeedProxyProviderConfigurationAsync` |
| `Seeders/ConfigurationSeeder.Orchestrator.cs` | 81 | `SeedAllConfigurationAsync` (composes every other seeder) |
| `Seeders/ConfigurationSeeder.AdditionalConfig.cs` | 461 | `SeedToolCallingConfigurationAsync`, `SeedJobExecutionConfigurationAsync`, `SeedSignalRConfigurationAsync`, `SeedMarketAnalysisConfigurationAsync`, `SeedCacheConfigurationAsync`, `SeedAlertPollingConfigurationAsync`, `SeedAuthenticationConfigurationAsync`, `SeedExternalServiceConfigurationAsync`, `SeedScrapingBehaviorConfigurationAsync`, `SeedAntiBotConfigurationAsync` |

Total: 2530 LOC across 10 files (overhead is per-partial namespace + using
directives + partial class header). Public API of `ConfigurationSeeder`
unchanged.
