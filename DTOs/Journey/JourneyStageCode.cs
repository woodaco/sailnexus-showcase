namespace SailNexus.DTOs.Journey;

/// <summary>
/// The buyer's voyage stage. Stages are auto-detected from activity and progress
/// monotonically from <see cref="Dreaming"/> to <see cref="MadePort"/>.
/// </summary>
public enum JourneyStageCode
{
    Dreaming = 0,
    LeftHarbor = 1,
    Exploring = 2,
    Shortlisting = 3,
    Narrowing = 4,
    Hailing = 5,
    Boarding = 6,
    SeaTrial = 7,
    MadePort = 8,
}
