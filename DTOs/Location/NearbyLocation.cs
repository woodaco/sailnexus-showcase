namespace SailNexus.DTOs.Location;

public class NearbyLocation
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = ""; // city, marina, port
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double Distance { get; set; }
    public int BoatCount { get; set; }
}