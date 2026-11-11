using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ImageRepository : GenericRepository<BoatImage>, IImageRepository
{
    public ImageRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<BoatListing?> GetListingWithImagesAsync(int listingId, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Include(l => l.Images)
            .FirstOrDefaultAsync(l => l.Id == listingId, cancellationToken);
    }

    public async Task<List<BoatListing>> GetListingsWithImagesAsync(List<int> listingIds, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Include(l => l.Images)
            .Where(l => listingIds.Contains(l.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetTotalImageCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages.CountAsync(img => img.IsActive, cancellationToken);
    }

    public async Task<int> GetDownloadedImageCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages.CountAsync(img => img.IsActive && !string.IsNullOrEmpty(img.StoragePath), cancellationToken);
    }

    public async Task<int> GetStoredImageCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages.CountAsync(img => img.IsActive && img.IsStored, cancellationToken);
    }

    public async Task<ListingImage> AddListingImageAsync(ListingImage image, CancellationToken cancellationToken = default)
    {
        _context.ListingImages.Add(image);
        await _context.SaveChangesAsync(cancellationToken);
        return image;
    }

    public override async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<long> GetTotalImageSizeInBytesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .Where(img => img.IsActive && img.SizeInBytes.HasValue)
            .SumAsync(img => img.SizeInBytes!.Value, cancellationToken);
    }

    // IImageRepository interface methods
    public async Task<ListingImage> CreateImageAsync(ListingImage image, CancellationToken cancellationToken = default)
    {
        _context.ListingImages.Add(image);
        await _context.SaveChangesAsync(cancellationToken);
        return image;
    }

    public async Task<List<ListingImage>> GetImagesByListingIdAsync(int listingId, CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .Where(img => img.BoatListingId == listingId && img.IsActive)
            .OrderBy(img => img.IsPrimary ? 0 : 1)
            .ThenBy(img => img.DisplayOrder)
            .ToListAsync(cancellationToken);
    }

    public async Task<ListingImage?> GetImageByIdAsync(int imageId, CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .FirstOrDefaultAsync(img => img.Id == imageId && img.IsActive, cancellationToken);
    }

    public async Task<ListingImage> UpdateImageAsync(ListingImage image, CancellationToken cancellationToken = default)
    {
        _context.ListingImages.Update(image);
        await _context.SaveChangesAsync(cancellationToken);
        return image;
    }

    public async Task<bool> DeleteImageAsync(int imageId, CancellationToken cancellationToken = default)
    {
        var image = await _context.ListingImages.FindAsync(imageId, cancellationToken);
        if (image == null)
            return false;

        image.IsActive = false;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteImagesByListingIdAsync(int listingId, CancellationToken cancellationToken = default)
    {
        var images = await _context.ListingImages
            .Where(img => img.BoatListingId == listingId)
            .ToListAsync(cancellationToken);

        foreach (var image in images)
        {
            image.IsActive = false;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return images.Count > 0;
    }

    public async Task<bool> ImageExistsAsync(string url, int listingId, CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .AnyAsync(img => img.Url == url && img.BoatListingId == listingId && img.IsActive, cancellationToken);
    }

    public async Task<List<ListingImage>> GetPrimaryImagesAsync(List<int> listingIds, CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .Where(img => listingIds.Contains(img.BoatListingId) && img.IsPrimary && img.IsActive)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetImageCountByListingIdAsync(int listingId, CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .CountAsync(img => img.BoatListingId == listingId && img.IsActive, cancellationToken);
    }

    // Boat Image Methods Implementation

    public async Task<Boat?> GetBoatWithImagesAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId, cancellationToken);
    }

    public async Task<List<Boat>> GetBoatsWithImagesAsync(List<int> boatIds, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .Include(b => b.Images)
            .Where(b => boatIds.Contains(b.Id))
            .ToListAsync(cancellationToken);
    }


    public async Task<List<BoatImage>> GetImagesByBoatIdAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(img => img.BoatId == boatId && img.IsActive)
            .OrderBy(img => img.IsPrimary ? 0 : 1)
            .ThenBy(img => img.DisplayOrder)
            .ToListAsync(cancellationToken);
    }


    public async Task<bool> DeleteImagesByBoatIdAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var images = await _dbSet
            .Where(img => img.BoatId == boatId)
            .ToListAsync(cancellationToken);

        foreach (var image in images)
        {
            image.IsActive = false;
        }

        await UpdateRangeAsync(images);
        return images.Count > 0;
    }

    public async Task<bool> BoatImageExistsAsync(string url, int boatId)
    {
        return await AnyAsync(img => img.Url == url && img.BoatId == boatId && img.IsActive);
    }

    public async Task<List<BoatImage>> GetPrimaryBoatImagesAsync(List<int> boatIds)
    {
        return await FindAsync(img => boatIds.Contains(img.BoatId) && img.IsPrimary && img.IsActive);
    }

    public async Task<int> GetImageCountByBoatIdAsync(int boatId)
    {
        return await CountAsync(img => img.BoatId == boatId && img.IsActive);
    }

    public async Task<int> GetTotalBoatImageCountAsync()
    {
        return await CountAsync(img => img.IsActive);
    }

    public async Task<int> GetDownloadedBoatImageCountAsync()
    {
        return await CountAsync(img => img.IsActive && !string.IsNullOrEmpty(img.LocalPath));
    }

    public async Task<long> GetTotalBoatImageSizeInBytesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(img => img.IsActive && img.SizeInBytes.HasValue)
            .SumAsync(img => img.SizeInBytes!.Value, cancellationToken);
    }

    public async Task<List<ListingImage>> GetFailedListingImagesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .Where(img => img.IsActive && !img.IsStored && img.StorageError != null)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ListingImage>> GetFailedListingImagesByListingIdAsync(int listingId, CancellationToken cancellationToken = default)
    {
        return await _context.ListingImages
            .Where(img => img.IsActive && !img.IsStored && img.StorageError != null && img.BoatListingId == listingId)
            .ToListAsync(cancellationToken);
    }
}
