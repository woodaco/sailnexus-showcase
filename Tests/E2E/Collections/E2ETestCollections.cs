using Xunit;

// ── Collection definitions ────────────────────────────────────────────────────
// Each collection runs its scenarios sequentially on its own isolated server+DB.
// Different collections run in parallel with zero shared state.

namespace SailNexus.Tests.E2E.Collections
{
    [CollectionDefinition("Auth")]
    public class AuthCollection;

    [CollectionDefinition("Boats")]
    public class BoatsCollection;

    [CollectionDefinition("User")]
    public class UserCollection;

    [CollectionDefinition("Admin")]
    public class AdminCollection;

    [CollectionDefinition("Subscription")]
    public class SubscriptionCollection;

    [CollectionDefinition("RealTime")]
    public class RealTimeCollection;
}

// ── Partial class assignments ─────────────────────────────────────────────────
// These tag the Reqnroll-generated feature classes with their collection,
// matching the exact class names and namespaces from *.feature.cs codegen.

namespace SailNexus.Tests.E2E.Features.Auth
{
    [Collection("Auth")]
    public partial class UserLoginFeature;

    [Collection("Auth")]
    public partial class UserRegistrationFeature;

    [Collection("Auth")]
    public partial class Multi_FactorAuthenticationMFAFeature;
}

namespace SailNexus.Tests.E2E.Features.Boats
{
    [Collection("Boats")]
    public partial class BoatSearchFeature;

    [Collection("Boats")]
    public partial class BoatDetailsFeature;

    [Collection("Boats")]
    public partial class BoatComparisonFeature;

    [Collection("Boats")]
    public partial class UserFavoritesFeature;
}

namespace SailNexus.Tests.E2E.Features.User
{
    [Collection("User")]
    public partial class UserDashboardFeature;

    [Collection("User")]
    public partial class UserProfileManagementFeature;

    [Collection("User")]
    public partial class PriceAlertsFeature;

    [Collection("User")]
    public partial class SavedSearchesFeature;
}

namespace SailNexus.Tests.E2E.Features.Admin
{
    [Collection("Admin")]
    public partial class ScraperManagementFeature;

    [Collection("Admin")]
    public partial class UserManagementFeature;

    [Collection("Admin")]
    public partial class SystemMonitoringFeature;
}

namespace SailNexus.Tests.E2E.Features.Subscription
{
    [Collection("Subscription")]
    public partial class SubscriptionPricingFeature;

    [Collection("Subscription")]
    public partial class SubscriptionCheckoutFeature;
}

namespace SailNexus.Tests.E2E.Features.RealTime
{
    [Collection("RealTime")]
    public partial class SignalRReal_TimeNotificationsFeature;
}
