namespace SailNexus.DTOs.Boats;

public class CreateSavedSearchRequest
{
    public string Name { get; set; } = "";

    /// <summary>
    /// Search criteria for boat listings (for sale). Used when SearchType is "listings".
    /// </summary>
    public BoatListingSearchRequest? SearchCriteria { get; set; }

    /// <summary>
    /// Search criteria for boat models/specifications. Used when SearchType is "models".
    /// </summary>
    public BoatModelSearchCriteria? BoatModelCriteria { get; set; }

    public bool NotificationEnabled { get; set; }

    /// <summary>
    /// Alert frequency in hours (1 = immediate/hourly, 24 = daily, 168 = weekly)
    /// </summary>
    public int? AlertFrequency { get; set; }

    /// <summary>
    /// Type of search: "listings" for boat listings (for sale) or "models" for boat specifications
    /// </summary>
    public string SearchType { get; set; } = "listings";
}