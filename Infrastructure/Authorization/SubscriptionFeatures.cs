namespace SailNexus.Infrastructure.Authorization;

/// <summary>
/// W3-1: feature-key constants understood by
/// <see cref="RequireSubscriptionFeatureAttribute"/>. Adding a new feature
/// requires: (1) a constant here, (2) a branch in
/// <c>SubscriptionFeatureActionFilter.CheckAsync</c> that calls the
/// matching <c>ISubscriptionEnforcementService</c> method.
/// </summary>
public static class SubscriptionFeatures
{
    // Pro+ feature flags (boolean — no usage count).
    public const string AI = "ai";
    public const string SMS = "sms";
    public const string ExportCsv = "export_csv";
    public const string ExportExcelPdf = "export_excel_pdf";
    public const string CreateScrapers = "create_scrapers";
    public const string ApiAccess = "api_access";

    // Per-create gates (numeric usage limit).
    public const string CreateAlert = "create_alert";
    public const string AddFavorite = "add_favorite";
    public const string CreateScraper = "create_scraper";
    public const string SaveSearch = "save_search";
}
