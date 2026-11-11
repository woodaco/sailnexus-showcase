using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class BoatMatchingRepository : IBoatMatchingRepository
{
    private readonly SailboatNexusContext _context;

    public BoatMatchingRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<List<Boat>> FindByMakeAndModelAsync(string make, string model, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .Where(b =>
                (b.Make == make || b.Builder == make) &&
                b.Model == model)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> FindByMakeOrModelPrefixAsync(string makePrefix, string modelPrefix, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .Where(b =>
                (!string.IsNullOrWhiteSpace(b.Make) && EF.Functions.Like(b.Make, $"%{makePrefix}%")) ||
                (!string.IsNullOrWhiteSpace(b.Model) && EF.Functions.Like(b.Model, $"%{modelPrefix}%")))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> FindByDesignerAsync(string designer, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .Where(b => b.Designer != null && (b.Designer == designer || b.Designer.Contains(designer)))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> FindByLengthToleranceAsync(decimal lengthOverall, decimal tolerance, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .Where(b =>
                b.LengthOverall.HasValue &&
                Math.Abs(b.LengthOverall.Value - lengthOverall) <= tolerance)
            .ToListAsync(cancellationToken);
    }

    public async Task<Boat?> GetByMakeAndModelAsync(string make, string model, CancellationToken cancellationToken = default)
    {
        return await _context.Boats
            .AsNoTracking()
            .Where(b => b.Make == make && b.Model == model)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> CreateBoatAsync(Boat boat, CancellationToken cancellationToken = default)
    {
        _context.Boats.Add(boat);
        await _context.SaveChangesAsync(cancellationToken);

        var newId = boat.Id;

        _context.Entry(boat).State = EntityState.Detached;

        return newId;
    }
}
