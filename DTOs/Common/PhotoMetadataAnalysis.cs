
namespace SailNexus.DTOs.Common;

public class PhotoMetadataAnalysis
{
    public string TimestampConsistency { get; set; } = "";

    public string LocationConsistency { get; set; } = "";

    public string CameraConsistency { get; set; } = "";

    public bool EditingDetected { get; set; }

    public string StockPhotoLikelihood { get; set; } = "";
}