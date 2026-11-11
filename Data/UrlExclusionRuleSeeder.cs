using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

/// <summary>
/// Seeds the default global URL exclusion rules. These are the keyword and
/// path-pattern rules that previously lived hardcoded in
/// <c>scraper_service/adaptive/url_discovery_service.py:180-221</c>. Porting
/// them into the database lets admins edit / add / disable rules from the UI
/// without a code deploy.
///
/// Idempotent — if any global rules already exist, the seeder is a no-op so
/// admin-edited values are preserved across restarts.
/// </summary>
public static class UrlExclusionRuleSeeder
{
    public static async Task SeedAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        // Only seed when no global rules exist. If an admin has already
        // touched the table we leave it alone.
        var existingGlobalCount = await context.UrlExclusionRules
            .Where(r => r.Domain == null)
            .CountAsync();

        if (existingGlobalCount > 0)
        {
            logger?.LogInformation(
                "UrlExclusionRules already seeded ({Count} global rules); skipping",
                existingGlobalCount);
            return;
        }

        var now = DateTime.UtcNow;
        var rules = new List<UrlExclusionRule>();

        // ── Keyword rules (case-insensitive substring match on URL path) ──
        // Ported verbatim from url_discovery_service.py _initialize_priority_rules.
        var keywords = new[]
        {
            // Authentication / account
            ("login", "Authentication page"),
            ("register", "Registration page"),
            ("signin", "Sign-in page"),
            ("signup", "Sign-up page"),
            ("account", "Account management"),
            ("password", "Password management"),
            ("forgot", "Password recovery"),
            // Legal / policy
            ("privacy", "Privacy policy"),
            ("terms", "Terms of service"),
            ("cookie", "Cookie policy"),
            ("legal", "Legal page"),
            ("disclaimer", "Legal disclaimer"),
            ("gdpr", "GDPR notice"),
            // Navigation / utility
            ("about", "About page"),
            ("contact", "Contact page"),
            ("help", "Help page"),
            ("support", "Support page"),
            ("faq", "FAQ page"),
            ("careers", "Careers page"),
            ("jobs", "Jobs page"),
            ("press", "Press page"),
            ("news", "News page"),
            ("blog", "Blog page"),
            ("advertise", "Advertising page"),
            ("advertising", "Advertising page"),
            ("partners", "Partners page"),
            ("affiliate", "Affiliate page"),
            ("sitemap", "Sitemap"),
            ("accessibility", "Accessibility page"),
            // Transaction (selling, not viewing listings)
            ("sell", "Seller page"),
            ("selling", "Seller page"),
            ("post-ad", "Post listing page"),
            ("create-listing", "Create listing page"),
            ("my-listings", "Seller's own listings"),
            // Social / community
            ("forum", "Forum page"),
            ("community", "Community page"),
            ("reviews", "Reviews page"),
            ("testimonials", "Testimonials page"),
            // Media / resources
            ("video", "Video page"),
            ("gallery", "Gallery page"),
            ("photos", "Photo gallery"),
            ("images", "Image gallery"),
            ("resources", "Resources page"),
            ("guides", "Guides page"),
        };

        foreach (var (keyword, reason) in keywords)
        {
            rules.Add(new UrlExclusionRule
            {
                Domain = null, // global
                RuleType = UrlClassificationDefaults.ExclusionRuleType.Keyword,
                Pattern = keyword,
                Reason = reason,
                IsActive = true,
                Priority = 100,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        // ── Path-pattern rules (regex match against URL path) ──
        // Ported verbatim from url_discovery_service.py _initialize_priority_rules.
        var pathPatterns = new[]
        {
            // Authentication
            (@"/login", "Login path"),
            (@"/register", "Registration path"),
            (@"/signin", "Sign-in path"),
            (@"/signup", "Sign-up path"),
            (@"/account", "Account path"),
            (@"/password", "Password path"),
            (@"/forgot", "Password recovery path"),
            (@"/reset", "Account reset path"),
            // Legal
            (@"/privacy", "Privacy path"),
            (@"/terms", "Terms path"),
            (@"/cookie", "Cookie policy path"),
            (@"/legal", "Legal path"),
            (@"/gdpr", "GDPR path"),
            // Navigation pages (common patterns)
            (@"/about/?$", "About page path"),
            (@"/about-us", "About-us path"),
            (@"/contact/?$", "Contact page path"),
            (@"/contact-us", "Contact-us path"),
            (@"/help/?$", "Help page path"),
            (@"/support/?$", "Support page path"),
            (@"/faq/?$", "FAQ page path"),
            (@"/careers/?$", "Careers page path"),
            (@"/jobs/?$", "Jobs page path"),
            (@"/press/?$", "Press page path"),
            (@"/news/?$", "News page path"),
            (@"/blog/?$", "Blog page path"),
            (@"/advertise/?$", "Advertise page path"),
            (@"/advertising/?$", "Advertising page path"),
            (@"/partners/?$", "Partners page path"),
            (@"/affiliate/?$", "Affiliate page path"),
            (@"/sitemap", "Sitemap path"),
            (@"/accessibility/?$", "Accessibility page path"),
            // Selling (not viewing)
            (@"/sell/?$", "Seller path"),
            (@"/selling/?$", "Seller path"),
            (@"/post-ad", "Post-ad path"),
            (@"/create-listing", "Create-listing path"),
            (@"/my-listings", "My-listings path"),
            (@"/dashboard", "Dashboard path"),
            // Social
            (@"/forum", "Forum path"),
            (@"/community", "Community path"),
            (@"/reviews/?$", "Reviews page path"),
            (@"/testimonials", "Testimonials path"),
            // Media
            (@"/video", "Video path"),
            (@"/gallery/?$", "Gallery page path"),
            (@"/photos/?$", "Photos page path"),
            (@"/resources/?$", "Resources page path"),
            (@"/guides/?$", "Guides page path"),
        };

        foreach (var (pattern, reason) in pathPatterns)
        {
            rules.Add(new UrlExclusionRule
            {
                Domain = null, // global
                RuleType = UrlClassificationDefaults.ExclusionRuleType.PathPattern,
                Pattern = pattern,
                Reason = reason,
                IsActive = true,
                Priority = 100,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        await context.UrlExclusionRules.AddRangeAsync(rules);
        await context.SaveChangesAsync();

        logger?.LogInformation(
            "Seeded {Count} default global URL exclusion rules", rules.Count);
    }
}
