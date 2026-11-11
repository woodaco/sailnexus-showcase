using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Docker.DotNet;
using Docker.DotNet.X509;
using Microsoft.Extensions.Options;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Per-engine Docker connection holder. Owns the <see cref="DockerClient"/>
/// instance (local socket or remote mTLS) so the four narrow Docker
/// services — <see cref="IDockerSetup"/>, <see cref="IDockerContainerLifecycle"/>,
/// <see cref="IDockerContainerInventory"/>, <see cref="IDockerLogsAndJobs"/> —
/// share one connection per engine. Constructed by
/// <see cref="IDockerRuntimeFactory"/> per engine row.
/// </summary>
public sealed class DockerEngineClient : IDisposable
{
    public const string ManagedLabel = "com.sailnexus.managed";
    public const string InstanceIdLabel = "com.sailnexus.instance-id";

    /// <summary>
    /// Stack that spawned a managed container (<see cref="ManagedLlmOptions.EffectiveStackId"/>).
    /// Instance ids are only unique within one stack's database, so this
    /// label — not the instance id — decides which reconciler owns a container.
    /// </summary>
    public const string StackLabel = "com.sailnexus.stack";

    private readonly ILogger _logger;
    private readonly Lazy<DockerClient?> _client;
    // When set, we're running against a remote engine row — use its URI
    // and TLS material instead of the local-socket defaults.
    private readonly DockerEngine? _engine;

    public ManagedLlmOptions Options { get; }
    public DockerEngine? Engine => _engine;

    public DockerEngineClient(IOptions<ManagedLlmOptions> options, ILogger logger)
        : this(options.Value, logger, engine: null) { }

    public DockerEngineClient(IOptions<ManagedLlmOptions> options, ILogger logger, DockerEngine? engine)
        : this(options.Value, logger, engine) { }

    public DockerEngineClient(ManagedLlmOptions options, ILogger logger, DockerEngine? engine)
    {
        Options = options;
        _logger = logger;
        _engine = engine;
        _client = new Lazy<DockerClient?>(CreateClient);
    }

    /// <summary>Resolved Docker client, or null when the runtime is disabled or unreachable.</summary>
    public DockerClient? TryGetClient() => _client.Value;

    /// <summary>Resolved Docker client; throws when the runtime is unavailable.</summary>
    public DockerClient Require() =>
        _client.Value ?? throw new InvalidOperationException(
            "Docker engine is unavailable — the Docker socket is not reachable. " +
            "Check appsettings.json ManagedLlm.DockerSocketPath and Docker Engine status.");

    private DockerClient? CreateClient()
    {
        // Deliberately NOT gated on Options.Enabled: that flag switches the
        // managed-LLM orchestration off (auto-start, reaper, reconciler and
        // ManagedLlmLifecycle.StartAsync each check it), while this client
        // also backs the generic /admin/infra/containers inventory, which
        // must keep working on a stack that mounts the socket but runs with
        // ManagedLlm:Enabled=false (the E2E compose project, for one).

        // Remote engine with TLS material — build a mutual-TLS client.
        if (_engine is not null && !string.IsNullOrWhiteSpace(_engine.Uri)
            && _engine.Uri.StartsWith("tcp://", StringComparison.OrdinalIgnoreCase))
        {
            return CreateRemoteTlsClient(_engine);
        }

        // Fall back to the local socket / named pipe (default engine or
        // unconfigured path).
        var endpoint = _engine is not null && !string.IsNullOrWhiteSpace(_engine.Uri)
            ? new Uri(_engine.Uri)
            : !string.IsNullOrWhiteSpace(Options.DockerNamedPipe)
                ? new Uri(Options.DockerNamedPipe)
                : OperatingSystem.IsWindows()
                    ? new Uri("npipe://./pipe/docker_engine")
                    : new Uri($"unix://{Options.DockerSocketPath}");

        try
        {
            return new DockerClientConfiguration(endpoint).CreateClient();
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Docker client init failed at {Endpoint} — managed LLM disabled", endpoint);
            return null;
        }
    }

    private DockerClient? CreateRemoteTlsClient(DockerEngine engine)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(engine.TlsClientCertPem)
                || string.IsNullOrWhiteSpace(engine.TlsClientKeyPem))
            {
                throw new InvalidOperationException(
                    $"Engine '{engine.Name}' is tcp:// but has no client cert/key configured");
            }

            var clientCert = BuildClientCertificate(engine.TlsClientCertPem, engine.TlsClientKeyPem);
            var credentials = new CertificateCredentials(clientCert);

            // If the operator shipped a private CA, install it as a custom
            // trust root — .NET's default handler checks the system store,
            // which doesn't include the admin's self-signed docker CA.
            // Without this step, any remote engine with a private CA fails
            // with an "untrusted root" AuthenticationException.
            if (!string.IsNullOrWhiteSpace(engine.TlsCaCertPem))
            {
                var caCert = X509Certificate2.CreateFromPem(engine.TlsCaCertPem.AsSpan());
                credentials.ServerCertificateValidationCallback = (_, serverCert, _, sslErrors) =>
                {
                    if (serverCert is null) return false;
                    using var chain = new X509Chain();
                    chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                    chain.ChainPolicy.CustomTrustStore.Add(caCert);
                    // Check revocation via OCSP/CRL. ExcludeRoot because the
                    // custom CA is our trust anchor (no revocation lookup for
                    // the self-signed root), UrlRetrievalTimeout caps the
                    // network round-trip so a slow OCSP responder doesn't
                    // freeze every Docker API call.
                    chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
                    chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
                    chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(5);

                    var raw = serverCert as X509Certificate2
                              ?? new X509Certificate2(serverCert);

                    if (chain.Build(raw)) return true;

                    // Classify the chain status. Hard-fail on Revoked; accept
                    // with a warning when revocation status is merely unknown
                    // (offline OCSP responder) AND every other element of the
                    // chain is valid — otherwise a transient network blip to
                    // the CA would knock every remote engine offline.
                    var revoked = chain.ChainStatus.Any(s => s.Status.HasFlag(X509ChainStatusFlags.Revoked));
                    if (revoked)
                    {
                        _logger.LogWarning(
                            "Remote Docker engine '{Name}' presented a REVOKED certificate — refusing",
                            engine.Name);
                        return false;
                    }

                    var unknownOnly = chain.ChainStatus.All(s =>
                        s.Status == X509ChainStatusFlags.NoError ||
                        s.Status.HasFlag(X509ChainStatusFlags.RevocationStatusUnknown) ||
                        s.Status.HasFlag(X509ChainStatusFlags.OfflineRevocation));
                    if (unknownOnly)
                    {
                        _logger.LogWarning(
                            "Remote Docker engine '{Name}' TLS: revocation status unknown " +
                            "(OCSP/CRL endpoint unreachable). Accepting — but if this persists, " +
                            "check network access to the CA's revocation endpoints.",
                            engine.Name);
                        return true;
                    }

                    return false;
                };
            }

            return new DockerClientConfiguration(new Uri(engine.Uri), credentials).CreateClient();
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc,
                "Remote Docker TLS client init failed for engine '{Name}' at {Uri}",
                engine.Name, engine.Uri);
            return null;
        }
    }

    /// <summary>
    /// Build an X509Certificate2 with an attached private key usable for mTLS.
    /// On Windows, <see cref="X509Certificate2.CreateFromPem(ReadOnlySpan{char}, ReadOnlySpan{char})"/>
    /// returns a cert whose private key lives in an in-memory CNG container
    /// that Schannel refuses to use for client-authentication (dotnet/runtime#23749,
    /// fails with <c>Win32Exception 0x8009030E "No credentials are available in
    /// the security package"</c>). The fix is a PKCS12 round-trip which gives
    /// Schannel a key it can use. On Linux the CNG path isn't involved and the
    /// round-trip is pure overhead — skip it.
    /// </summary>
    private static X509Certificate2 BuildClientCertificate(string certPem, string keyPem)
    {
        var raw = X509Certificate2.CreateFromPem(certPem.AsSpan(), keyPem.AsSpan());
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return raw;
        var pfx = raw.Export(X509ContentType.Pkcs12);
        // .NET 9 obsoleted the X509Certificate2(byte[], string?, X509KeyStorageFlags)
        // ctor (SYSLIB0057). X509CertificateLoader.LoadPkcs12 is the replacement;
        // identical PKCS12 round-trip semantics, same flags.
        return X509CertificateLoader.LoadPkcs12(
            pfx,
            password: null,
            keyStorageFlags: X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
    }

    public void Dispose()
    {
        if (_client.IsValueCreated)
        {
            _client.Value?.Dispose();
        }
    }
}

/// <summary>
/// Shared image-tag parser used across Docker setup and inventory.
/// </summary>
internal static class DockerImageTag
{
    public static (string Name, string Tag) Split(string image)
    {
        var lastColon = image.LastIndexOf(':');
        var lastSlash = image.LastIndexOf('/');
        if (lastColon > lastSlash && lastColon > 0)
        {
            return (image[..lastColon], image[(lastColon + 1)..]);
        }
        return (image, "latest");
    }
}
