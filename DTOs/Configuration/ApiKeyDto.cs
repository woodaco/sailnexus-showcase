namespace SailNexus.DTOs.Configuration;

public class ApiKeyDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Key { get; set; } = ""; // Masked for security
    public string Description { get; set; } = "";
    public bool Required { get; set; } = false;
    public bool IsActive { get; set; } = true;
    public string Status { get; set; } = "untested"; // active, invalid, untested
}

public class UpdateApiKeysRequest
{
    public List<ApiKeyUpdateRequest> ApiKeys { get; set; } = new();
}

public class ApiKeyUpdateRequest
{
    public string Name { get; set; } = "";
    public string Key { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Required { get; set; } = false;
    public bool IsActive { get; set; } = true;
}