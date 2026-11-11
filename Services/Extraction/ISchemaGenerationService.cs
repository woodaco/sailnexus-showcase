namespace SailNexus.Services.Extraction;
public interface ISchemaGenerationService
{
    /// <summary>
    /// Generate a JSON schema object for boat specifications scraping
    /// </summary>
    object GenerateBoatSpecsSchema();

    /// <summary>
    /// Generate a JSON schema object for boat listing scraping
    /// </summary>
    object GenerateBoatListingSchema();

    /// <summary>
    /// Generate a JSON schema from any model type
    /// </summary>
    object GenerateSchemaFromType<T>();

}
