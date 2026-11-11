namespace SailNexus.Models.Configuration;

/// <summary>
/// A Docker Engine endpoint the managed-LLM runtime can orchestrate
/// containers on. Default row is the local host's socket; additional rows
/// point at remote GPU boxes reached via ``tcp://host:2376`` with mutual
/// TLS. Credentials are stored as PEM text (encrypted at rest when the
/// Data Protection provider is wired).
/// </summary>
public class DockerEngine
{
    public int Id { get; set; }

    /// <summary>Operator label, unique across engines (e.g., "local", "gpu-1").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Docker endpoint URI. ``unix:///var/run/docker.sock`` for local,
    /// ``npipe://./pipe/docker_engine`` for Windows local, or
    /// ``tcp://host:2376`` for remote.
    /// </summary>
    public string Uri { get; set; } = string.Empty;

    /// <summary>PEM text for the CA bundle used to verify the remote engine's
    /// server cert. Null for local sockets. Encrypted at rest via IDataProtector.</summary>
    public string? TlsCaCertPem { get; set; }

    /// <summary>PEM text for the client certificate presented to the remote
    /// engine during mTLS. Null for local sockets. Encrypted at rest.</summary>
    public string? TlsClientCertPem { get; set; }

    /// <summary>PEM text for the client private key. Encrypted at rest.</summary>
    public string? TlsClientKeyPem { get; set; }

    /// <summary>
    /// Exactly one row is the default engine. New instances with
    /// <see cref="ManagedLlmInstance.EngineId"/> null resolve to this row.
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>Last probe outcome — drives UI reachability badges.</summary>
    public bool IsReachable { get; set; }

    public DateTime? LastChecked { get; set; }

    public string? LastError { get; set; }

    /// <summary>
    /// JSON blob cached from the last successful GPU probe.
    /// Shape: [{ index, name, totalMemoryMB, uuid?, migUuid? }, ...]
    /// </summary>
    public string GpusJson { get; set; } = "[]";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<ManagedLlmInstance> Instances { get; set; } = new List<ManagedLlmInstance>();
    public virtual ICollection<ModelFileEnginePresence> ModelPresences { get; set; } = new List<ModelFileEnginePresence>();
}

/// <summary>
/// Tracks whether a given model file is present on a given engine's
/// ``llm-models`` volume. The default (local) engine's files are
/// implicitly <see cref="ModelFilePresenceStatus.Present"/> when
/// <see cref="LlmModelFile.Status"/> is Complete — we only store rows
/// for non-default engines.
/// </summary>
public class ModelFileEnginePresence
{
    public int Id { get; set; }
    public int ModelFileId { get; set; }
    public int EngineId { get; set; }
    public ModelFilePresenceStatus Status { get; set; } = ModelFilePresenceStatus.Absent;
    public DateTime? SyncedAt { get; set; }
    public long SizeBytes { get; set; }
    public string? Error { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual LlmModelFile? ModelFile { get; set; }
    public virtual DockerEngine? Engine { get; set; }
}

public enum ModelFilePresenceStatus
{
    Absent = 0,
    Syncing = 1,
    Present = 2,
    Mismatch = 3,
}
