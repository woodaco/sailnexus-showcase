namespace SailNexus.DTOs.Scrapers
{
    /// <summary>
    /// Represents a detailed analysis of a successfully extracted field,
    /// providing context for what is working in a scraper template.
    /// </summary>
    public class SuccessPattern
    {
        /// <summary>
        /// The name of the field that was successfully extracted.
        /// </summary>
        public required string FieldName { get; set; }

        /// <summary>
        /// The CSS selector that successfully extracted the data.
        /// </summary>
        public required string Selector { get; set; }

        /// <summary>
        /// A list of sample values extracted by this selector.
        /// </summary>
        public List<string> SampleValues { get; set; } = new();

        /// <summary>
        /// The success rate of this field during testing (0.0 to 1.0).
        /// </summary>
        public double SuccessRate { get; set; }
    }
}
