namespace SailNexus.Models.Enums;

/// <summary>
/// Credit score tiers for financing analysis
/// </summary>
public enum CreditTier
{
    /// <summary>750+ credit score</summary>
    Excellent = 0,
    /// <summary>700-749 credit score</summary>
    Good = 1,
    /// <summary>650-699 credit score</summary>
    Fair = 2,
    /// <summary>Below 650 credit score</summary>
    Poor = 3
}
