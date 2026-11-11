namespace SailNexus.DTOs.Journey;

/// <summary>
/// Coarse category used for filter chips and card color accents.
/// Multiple <see cref="JourneyEventType"/> values map to each category.
/// </summary>
public enum JourneyEventCategory
{
    Sighting = 0,
    Interest = 1,
    Hail = 2,
    Boarding = 3,
    SeaTrial = 4,
    Provisioning = 5,
    Commitment = 6,
    Commendation = 7,
    System = 8,
    /// <summary>Sailing Atlas learning events — chapters read, quizzes passed, labs completed, ranks advanced.</summary>
    Study = 9,
}
