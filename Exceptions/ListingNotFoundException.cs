namespace SailNexus.Exceptions;

public sealed class ListingNotFoundException : Exception
{
    public int ListingId { get; }

    public ListingNotFoundException(int listingId)
        : base($"Listing {listingId} not found.")
    {
        ListingId = listingId;
    }
}
