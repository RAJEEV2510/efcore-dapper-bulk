using PlateLabelMapping.Api.Data.Entities;

namespace PlateLabelMapping.Api.Repositories;

public interface ILabelRepository
{
    Task<IReadOnlyList<Label>> ListAsync(CancellationToken ct);
    Task<Label?> GetAsync(int id, CancellationToken ct);
    Task<Label> CreateAsync(string name, string? color, CancellationToken ct);
    Task<Label?> UpdateAsync(int id, string name, string? color, CancellationToken ct);
    Task<bool> DeleteAsync(int id, CancellationToken ct);
}
