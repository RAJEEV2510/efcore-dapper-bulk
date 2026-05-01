using Microsoft.EntityFrameworkCore;
using PlateLabelMapping.Api.Data;
using PlateLabelMapping.Api.Data.Entities;

namespace PlateLabelMapping.Api.Repositories;

public sealed class PlateNumberRepository : IPlateNumberRepository
{
    private readonly AppDbContext _db;

    public PlateNumberRepository(AppDbContext db) => _db = db;

    public async Task<(IReadOnlyList<PlateNumber> Items, long Total)> ListAsync(int page, int pageSize, CancellationToken ct)
    {
        var query = _db.PlateNumbers.AsNoTracking().OrderBy(p => p.Id);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<PlateNumber?> GetAsync(long id, CancellationToken ct) =>
        _db.PlateNumbers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);

    // Eager: one query (with JOIN) loads plate + all labels up front.
    public Task<PlateNumber?> GetWithLabelsEagerAsync(long id, CancellationToken ct) =>
        _db.PlateNumbers
            .AsNoTracking()
            .Include(p => p.Labels)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    // Explicit: load plate first, decide later whether to pull labels.
    // Tracking is required so Entry().Collection().LoadAsync() works.
    public async Task<PlateNumber?> GetWithLabelsExplicitAsync(long id, CancellationToken ct)
    {
        var plate = await _db.PlateNumbers.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (plate is null) return null;
        await _db.Entry(plate).Collection(p => p.Labels).LoadAsync(ct);
        return plate;
    }

    public async Task<PlateNumber> CreateAsync(string number, CancellationToken ct)
    {
        var entity = new PlateNumber { Number = number };
        _db.PlateNumbers.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<PlateNumber?> UpdateAsync(long id, string number, CancellationToken ct)
    {
        var entity = await _db.PlateNumbers.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (entity is null) return null;
        entity.Number = number;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct)
    {
        var rows = await _db.PlateNumbers
            .Where(p => p.Id == id)
            .ExecuteDeleteAsync(ct);
        return rows > 0;
    }
}
