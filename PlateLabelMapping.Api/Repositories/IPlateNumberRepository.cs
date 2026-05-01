using PlateLabelMapping.Api.Data.Entities;

namespace PlateLabelMapping.Api.Repositories;

public interface IPlateNumberRepository
{
    Task<(IReadOnlyList<PlateNumber> Items, long Total)> ListAsync(int page, int pageSize, CancellationToken ct);
    Task<PlateNumber?> GetAsync(long id, CancellationToken ct);
    Task<PlateNumber?> GetWithLabelsEagerAsync(long id, CancellationToken ct);
    Task<PlateNumber?> GetWithLabelsExplicitAsync(long id, CancellationToken ct);
    Task<PlateNumber> CreateAsync(string number, CancellationToken ct);
    Task<PlateNumber?> UpdateAsync(long id, string number, CancellationToken ct);
    Task<bool> DeleteAsync(long id, CancellationToken ct);
}
