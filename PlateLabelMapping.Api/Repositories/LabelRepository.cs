using Microsoft.EntityFrameworkCore;
using PlateLabelMapping.Api.Data;
using PlateLabelMapping.Api.Data.Entities;

namespace PlateLabelMapping.Api.Repositories;

public sealed class LabelRepository : ILabelRepository
{
    private readonly AppDbContext _db;

    public LabelRepository(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<Label>> ListAsync(CancellationToken ct) =>
        await _db.Labels.AsNoTracking().OrderBy(l => l.Id).ToListAsync(ct);

    public Task<Label?> GetAsync(int id, CancellationToken ct) =>
        _db.Labels.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<Label> CreateAsync(string name, string? color, CancellationToken ct)
    {
        var entity = new Label { Name = name, Color = color };
        _db.Labels.Add(entity);
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<Label?> UpdateAsync(int id, string name, string? color, CancellationToken ct)
    {
        var entity = await _db.Labels.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (entity is null) return null;
        entity.Name = name;
        entity.Color = color;
        await _db.SaveChangesAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var rows = await _db.Labels.Where(l => l.Id == id).ExecuteDeleteAsync(ct);
        return rows > 0;
    }
}
