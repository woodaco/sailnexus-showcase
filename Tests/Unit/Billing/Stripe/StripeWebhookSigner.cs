using System.Security.Cryptography;
using System.Text;
using Stripe;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// Builds and signs Stripe webhook deliveries the way Stripe does
/// (https://docs.stripe.com/webhooks#verify-manually):
/// <c>Stripe-Signature: t={unix},v1={hex(HMAC-SHA256(secret, "{t}.{body}"))}</c>.
///
/// The signature is computed independently of Stripe.net, so a test that
/// feeds it to <see cref="EventUtility.ConstructEvent(string,string,string,long,bool)"/>
/// (the controller's verification call) proves the production verifier
/// accepts Stripe's scheme — not that the SDK agrees with itself.
/// </summary>
public static class StripeWebhookSigner
{
    public const string HeaderName = "Stripe-Signature";

    public static string Sign(string payload, string secret, DateTimeOffset? at = null)
    {
        var timestamp = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        return $"t={timestamp},v1={Hmac(secret, $"{timestamp}.{payload}")}";
    }

    public static string Hmac(string secret, string signedPayload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload))).ToLowerInvariant();
    }

    /// <summary>
    /// A Stripe event envelope around <paramref name="dataObjectJson"/>,
    /// stamped with the API version this Stripe.net build pins (the
    /// verifier rejects a mismatched version by default).
    /// </summary>
    public static string BuildEvent(string type, string dataObjectJson, string? eventId = null, DateTimeOffset? created = null) =>
        StripeFixtures.Render("event",
            ("id", eventId ?? $"evt_sim_{Guid.NewGuid():N}"),
            ("api_version", StripeConfiguration.ApiVersion),
            ("created", created ?? DateTimeOffset.UtcNow),
            ("type", type),
            ("object", StripeFixtures.Raw(dataObjectJson)));
}
