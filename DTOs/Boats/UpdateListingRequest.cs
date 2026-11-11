using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

public class UpdateListingRequest : CreateListingRequest
{
    [Required]
    public int Id { get; set; }
}