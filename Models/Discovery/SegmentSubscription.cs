using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Discovery;

/// <summary>
/// One row per (user, clusterKey) — a user "following" a market segment.
/// Followed segments get periodic digests (new arrivals + deals + momentum
/// changes) via <see cref="Jobs.SegmentDigestJob"/>.
///
/// <see cref="AspNetUserId"/> is the canonical owner key (same as
/// elsewhere in the app — the IdentityContext primary key) rather than
/// the business <see cref="User.Id"/>, so the row can be created from any
/// JWT-authenticated request without a User lookup hop.
/// </summary>
public class SegmentSubscription
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(450)]
    public string AspNetUserId { get; set; } = "";

    /// <summary>Cluster key from <see cref="Models.SemanticIntelligence.SemanticCluster.ClusterKey"/>.</summary>
    [Required]
    [MaxLength(80)]
    public string ClusterKey { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Last time a digest fired for this subscription (drives the "send if &gt; 7d" filter).</summary>
    public DateTime? LastDigestSentAt { get; set; }

    /// <summary>Soft-disabled by the user without losing history; the digest job skips disabled rows.</summary>
    public bool IsActive { get; set; } = true;
}
