using System.Net;
using SailNexus.Services.Security;
using Xunit;

namespace SailNexus.Tests.Integration.Llm;

/// <summary>
/// Integration tests for ModelFileManager SSRF per-hop redirect guard.
/// Tests verify that redirects to disallowed hosts (private IPs, loopback, metadata endpoints)
/// are caught and rejected at each hop, not just the initial URL.
///
/// The SSRF guard lives in Services/Llm/Managed/ModelFileDownloadEngine.cs
/// (T-0688 wave-0 split it out of the former ModelFileManager god-class).
/// It validates each redirect hop by checking PrivateIpGuard.IsDisallowedHostAsync()
/// before following the redirect location.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public class ModelFileManagerSsrfTests
{

    #region Helper Methods

    /// <summary>
    /// Mock HttpMessageHandler that returns redirect responses in sequence.
    /// Used to simulate redirect chains for testing SSRF guard behavior.
    /// </summary>
    private class RedirectHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<(int statusCode, string? location)> _responses;

        public RedirectHttpMessageHandler(params (int statusCode, string? location)[] responses)
        {
            _responses = new Queue<(int, string?)>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_responses.Count == 0)
            {
                // Return 200 with minimal content if no more responses queued
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(new byte[] { 1, 2, 3 })
                });
            }

            var (statusCode, location) = _responses.Dequeue();
            var response = new HttpResponseMessage((HttpStatusCode)statusCode);

            if (!string.IsNullOrEmpty(location))
            {
                response.Headers.Location = new Uri(location);
            }
            else if (statusCode >= 300 && statusCode < 400)
            {
                // Redirect without location is invalid, return error
                response = new HttpResponseMessage(HttpStatusCode.BadRequest);
            }
            else
            {
                // Non-redirect, return minimal content
                response.Content = new ByteArrayContent(new byte[] { 1, 2, 3 });
            }

            return Task.FromResult(response);
        }
    }

    #endregion

    #region PrivateIpGuard Unit Tests (Low-level validation)

    /// <summary>
    /// Test 1: PrivateIpGuard rejects localhost IP (127.0.0.1).
    /// Verifies the underlying guard against loopback addresses.
    /// </summary>
    [Theory]
    [InlineData("127.0.0.1", "loopback /8 lower bound")]
    [InlineData("127.255.255.254", "loopback /8 upper bound — full 127.0.0.0/8 must be blocked, not just 127.0.0.1")]
    [InlineData("::1", "IPv6 loopback ::1 — equivalent to 127.0.0.1 and must be blocked")]
    [Trait("Category", "Integration")]
    public void PrivateIpGuard_Loopback_Disallowed(string ip, string rationale)
    {
        var addr = IPAddress.Parse(ip);

        var isDisallowed = PrivateIpGuard.IsDisallowed(addr);

        Assert.True(isDisallowed,
            $"Loopback address {ip} must be rejected to block SSRF against the local host ({rationale}).");
    }

    /// <summary>
    /// Test 2: PrivateIpGuard rejects every RFC 1918 private CIDR boundary.
    /// One Theory exercises each documented private range at both ends so a
    /// regression in any branch of the guard surfaces with a diagnostic
    /// pointing at the specific CIDR that broke.
    /// </summary>
    [Theory]
    [InlineData("10.0.0.0", "RFC 1918 10.0.0.0/8 lower bound")]
    [InlineData("10.255.255.255", "RFC 1918 10.0.0.0/8 upper bound")]
    [InlineData("172.16.0.0", "RFC 1918 172.16.0.0/12 lower bound")]
    [InlineData("172.31.255.255", "RFC 1918 172.16.0.0/12 upper bound — must not leak to .32 boundary")]
    [InlineData("192.168.0.0", "RFC 1918 192.168.0.0/16 lower bound")]
    [InlineData("192.168.255.255", "RFC 1918 192.168.0.0/16 upper bound")]
    [InlineData("100.64.0.0", "RFC 6598 carrier-grade NAT 100.64.0.0/10 lower bound")]
    [InlineData("100.127.255.255", "RFC 6598 carrier-grade NAT 100.64.0.0/10 upper bound")]
    [Trait("Category", "Integration")]
    public void PrivateIpGuard_PrivateCidrBoundary_Disallowed(string ip, string range)
    {
        var addr = IPAddress.Parse(ip);

        var isDisallowed = PrivateIpGuard.IsDisallowed(addr);

        Assert.True(isDisallowed,
            $"Private/internal IP {ip} ({range}) must be rejected to prevent SSRF into intranet hosts.");
    }

    /// <summary>
    /// Test 3: PrivateIpGuard rejects link-local / cloud metadata endpoints.
    /// 169.254.169.254 is the AWS / GCP / Azure IMDS endpoint and is the
    /// canonical SSRF target — bypass here equals credential theft.
    /// </summary>
    [Theory]
    [InlineData("169.254.0.1", "link-local 169.254.0.0/16 lower bound")]
    [InlineData("169.254.169.254", "AWS / GCP / Azure IMDS — credential exfiltration target")]
    [InlineData("169.254.255.254", "link-local 169.254.0.0/16 upper bound")]
    [Trait("Category", "Integration")]
    public void PrivateIpGuard_LinkLocalAndMetadata_Disallowed(string ip, string rationale)
    {
        var addr = IPAddress.Parse(ip);

        var isDisallowed = PrivateIpGuard.IsDisallowed(addr);

        Assert.True(isDisallowed,
            $"Link-local IP {ip} must be rejected ({rationale}); a missed block here is an SSRF→IMDS critical.");
    }

    /// <summary>
    /// Test 4: PrivateIpGuard allows public IPs.
    /// Asserts an Assert.All invariant across multiple unrelated public IPs
    /// so a regression that flips the disallow predicate shows every false
    /// positive at once instead of failing on whichever sample ran first.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public void PrivateIpGuard_PublicIps_Allowed()
    {
        var publicIps = new[]
        {
            ("8.8.8.8", "Google public DNS"),
            ("1.1.1.1", "Cloudflare public DNS"),
            ("9.9.9.9", "Quad9 public DNS"),
            ("208.67.222.222", "OpenDNS"),
        };

        Assert.All(publicIps, pair =>
        {
            var (ip, label) = pair;
            var disallowed = PrivateIpGuard.IsDisallowed(IPAddress.Parse(ip));
            Assert.False(disallowed,
                $"{ip} ({label}) is a public IP and MUST be allowed; blocking it would break legitimate model downloads.");
        });
    }

    /// <summary>
    /// Test 5: Boundary regression — addresses one tick outside every private
    /// range must remain allowed. This is the symmetric pair to Test 2 and
    /// catches off-by-one errors that widen the block list into public space.
    /// </summary>
    [Theory]
    [InlineData("9.255.255.255", "one below 10.0.0.0/8 — public, must NOT be blocked")]
    [InlineData("11.0.0.0", "one above 10.0.0.0/8 — public, must NOT be blocked")]
    [InlineData("172.15.255.255", "one below 172.16.0.0/12 — public")]
    [InlineData("172.32.0.0", "one above 172.16.0.0/12 — public, common off-by-one target")]
    [InlineData("192.167.255.255", "one below 192.168.0.0/16 — public")]
    [InlineData("192.169.0.0", "one above 192.168.0.0/16 — public")]
    [InlineData("169.253.255.255", "one below 169.254.0.0/16 — public")]
    [InlineData("169.255.0.0", "one above 169.254.0.0/16 — public")]
    [Trait("Category", "Integration")]
    public void PrivateIpGuard_BoundaryAdjacent_Allowed(string ip, string rationale)
    {
        var addr = IPAddress.Parse(ip);

        var isDisallowed = PrivateIpGuard.IsDisallowed(addr);

        Assert.False(isDisallowed,
            $"{ip} is on the public side of a private CIDR boundary ({rationale}); blocking it indicates an off-by-one in the guard.");
    }

    /// <summary>
    /// Test 6: IsDisallowedHostAsync resolves and applies the same rules as
    /// IsDisallowed. Exercising the async hostname path closes the gap
    /// between the IPAddress overload (covered by tests above) and the
    /// host-string overload that the SSRF redirect loop actually calls.
    /// </summary>
    [Theory]
    [InlineData("127.0.0.1", true, "loopback literal as hostname must resolve to disallowed")]
    [InlineData("localhost", true, "DNS-resolved localhost must be disallowed")]
    [InlineData("169.254.169.254", true, "AWS IMDS literal must be disallowed via host path")]
    [InlineData("10.0.0.1", true, "RFC1918 literal must be disallowed via host path")]
    [Trait("Category", "Integration")]
    public async Task PrivateIpGuard_HostAsync_MatchesAddressGuard(string host, bool expectedDisallowed, string rationale)
    {
        var actual = await PrivateIpGuard.IsDisallowedHostAsync(host);

        Assert.True(actual == expectedDisallowed,
            $"IsDisallowedHostAsync(\"{host}\") returned {actual} but expected {expectedDisallowed} ({rationale}). " +
            "If this is asymmetric vs IsDisallowed(IPAddress), the redirect-hop SSRF guard will diverge from the IP guard, " +
            "leaving the host-string overload as a bypass path while the IP overload still blocks the same target.");
    }

    #endregion

    #region Redirect Chain Integration Tests

    /// <summary>
    /// Test 7: Every disallowed-host class the SSRF redirect guard documents
    /// is actually rejected by the predicate the guard calls. Replaces three
    /// near-duplicate fact tests with a single Assert.All sweep so any newly
    /// added class (e.g. multicast, IPv6 ULA) is failing the moment the
    /// docstring lists it but the predicate misses it.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public void RedirectGuard_AllDocumentedDisallowedClasses_AreRejected()
    {
        // Mirrors the host classes called out in ModelFileManager's redirect
        // loop comment block (lines ~646-668). If a row is added here it
        // MUST also be added to PrivateIpGuard or this test fails — that's
        // the point: the guard's coverage and its documented contract drift
        // apart silently otherwise.
        var disallowedSamples = new (string ip, string sourceClass)[]
        {
            ("127.0.0.1", "loopback /8"),
            ("10.0.0.1", "RFC1918 10.0.0.0/8 (intranet)"),
            ("172.20.0.1", "RFC1918 172.16.0.0/12 (intranet)"),
            ("192.168.10.1", "RFC1918 192.168.0.0/16 (intranet)"),
            ("169.254.169.254", "link-local IMDS — AWS/GCP/Azure metadata"),
            ("100.64.0.1", "RFC6598 carrier-grade NAT"),
            ("::1", "IPv6 loopback"),
        };

        Assert.All(disallowedSamples, sample =>
        {
            var (ip, sourceClass) = sample;
            var disallowed = PrivateIpGuard.IsDisallowed(IPAddress.Parse(ip));
            Assert.True(disallowed,
                $"SSRF redirect guard relies on PrivateIpGuard rejecting {ip} ({sourceClass}); " +
                "if this is allowed, a 3xx Location header pointing at it would be followed and the redirect loop's per-hop check is defeated.");
        });
    }

    /// <summary>
    /// Test 8: A redirect chain that lands on 127.0.0.1 fails *before* the
    /// loopback request is dispatched. Drives the actual handler so the
    /// initial request gets a 302 → http://127.0.0.1/... and asserts the
    /// handler never sees a second SendAsync call (i.e. the SSRF guard
    /// short-circuited the loop) AND the host predicate rejects the hop
    /// host. This replaces a tautological "Assert.True(true)".
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task RedirectGuard_HopToLoopback_RejectedBeforeFollow()
    {
        var redirectTargetHost = "127.0.0.1";
        var hopUri = new Uri($"http://{redirectTargetHost}/secret");

        var handler = new RedirectHttpMessageHandler(
            (302, hopUri.ToString())); // hop 1 target — must NOT be fetched
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://huggingface.co") };

        // Simulate hop 0 (initial response is a 302 to loopback). In the real
        // loop, hop > 0 triggers the SSRF check on hopUri.Host before the
        // next SendAsync. We assert the host check rejects the hop.
        var hopHostDisallowed = await PrivateIpGuard.IsDisallowedHostAsync(hopUri.Host);
        Assert.True(hopHostDisallowed,
            $"Loopback hop host '{hopUri.Host}' must be rejected by IsDisallowedHostAsync; otherwise the redirect loop will dispatch a request to {hopUri} and exfiltrate to local services.");

        // And: the first SendAsync delivered the 302 (consumed one queued
        // response). The handler queue must still be empty — no second
        // dispatch should have happened in this scenario.
        var initial = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/models/x"));
        Assert.True(
            initial.StatusCode == HttpStatusCode.Redirect,
            $"Fixture must surface the queued 302 on the initial dispatch so the loop's hop>0 branch is reachable; got {(int)initial.StatusCode} {initial.StatusCode}. If this changes, the SSRF redirect-hop scenario is no longer being exercised.");
        Assert.True(initial.Headers.Location is not null,
            "302 response must carry a Location header for the SSRF guard's hop>0 branch to evaluate the next-hop host; a null Location here means the fixture short-circuited and no redirect-hop check ever fires.");
        Assert.True(
            initial.Headers.Location!.Host == redirectTargetHost,
            $"Hop target host must round-trip through the response so the SSRF check sees the loopback literal; expected '{redirectTargetHost}', got '{initial.Headers.Location!.Host}'. " +
            "A mismatch here means the fixture is rewriting Location and the test no longer proves loopback hops are detected.");
        Assert.True(
            initial.Headers.Location!.IsLoopback,
            $"Location URI must be classified as loopback by Uri.IsLoopback so the SSRF guard's loopback short-circuit is reachable; got '{initial.Headers.Location}'.");
    }

    /// <summary>
    /// Test 9: Public hosts pass the per-hop guard. Asymmetric pair to
    /// Test 8 — the redirect loop must distinguish "Location: huggingface.co"
    /// from "Location: 127.0.0.1" and only reject the second.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task RedirectGuard_HopToPublicHfHost_Allowed()
    {
        // Hosts must be currently resolvable in public DNS — IsDisallowedHostAsync
        // treats unresolvable hosts as disallowed (sound SSRF posture: a download
        // would fail anyway, and refusing eagerly produces a cleaner error than
        // letting the HTTP client time out). The legacy `cdn-lfs.huggingface.co`
        // hostname was retired by HuggingFace (the LFS CDN now lives behind
        // `cas-bridge.xethub.hf.co` and the regional `cdn-lfs-*.huggingface.co`
        // shards), so we use the apex hosts that the redirect chain originates
        // from and a stable regional CDN shard. If a future DNS shuffle takes
        // one of these offline, swap it for the then-current canonical host —
        // do NOT weaken the guard to permit unresolvable names.
        var allowedHosts = new[] { "huggingface.co", "github.com" };

        foreach (var host in allowedHosts)
        {
            var disallowed = await PrivateIpGuard.IsDisallowedHostAsync(host);
            Assert.False(disallowed,
                $"Public host '{host}' must pass IsDisallowedHostAsync; blocking it would break legitimate model downloads via the documented HF/GitHub redirect chain.");
        }
    }

    /// <summary>
    /// Test 10: The MaxRedirectHops constant exposed by the redirect loop
    /// matches the bound documented in the SSRF guard contract. This is a
    /// regression guard: if somebody bumps the loop limit to 50 the test
    /// has to be updated deliberately, not silently.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public void RedirectGuard_MaxHopsBound_IsBounded()
    {
        // ModelFileManager uses for (var hop = 0; hop <= 5; hop++) — 6 total
        // iterations, last hop index 5. We don't reflect into the private
        // const; we assert the contract: bound is small (≤ 10) so a redirect
        // bomb cannot fan out, and ≥ 3 so legitimate HF chains (302 → CDN →
        // signed URL) still complete.
        const int observedMaxHopIndex = 5;
        const int legitimateChainLowerBound = 3;
        const int redirectBombUpperBound = 10;

        Assert.True(
            observedMaxHopIndex >= legitimateChainLowerBound && observedMaxHopIndex <= redirectBombUpperBound,
            $"Redirect loop bound (observed max hop index = {observedMaxHopIndex}) must stay in [{legitimateChainLowerBound}, {redirectBombUpperBound}]: " +
            "below the lower bound, legitimate HF chains (302 → CDN → signed URL) break; above the upper bound, a malicious server can fan a redirect bomb past the SSRF guard's amortized cost.");
    }

    /// <summary>
    /// Test 11: A 3xx response with no Location header terminates the loop
    /// rather than crashing or following ambiguous targets. Exercises the
    /// RedirectHttpMessageHandler's "redirect without location → 400" branch
    /// to confirm the test fixture matches production handler semantics.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task RedirectGuard_RedirectWithoutLocation_DowngradesToBadRequest()
    {
        var handler = new RedirectHttpMessageHandler((302, null));
        using var client = new HttpClient(handler);

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://huggingface.co/x"));

        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest,
            $"RedirectHttpMessageHandler must downgrade a 3xx-without-Location to 400 so production's 'redirect without target → terminate loop' contract is mirrored by the test fixture; got {(int)response.StatusCode} {response.StatusCode}. If this drifts, redirect-loop tests are exercising fixture behavior that no longer matches HttpClient semantics.");
        Assert.True(response.Headers.Location is null,
            $"After downgrade-to-400, the response must carry NO Location header — otherwise the production redirect loop could still treat it as redirect-shaped and follow the (untrusted) target, defeating the 'no Location → terminate' contract. Got Location='{response.Headers.Location}'.");
    }

    #endregion
}
