using PlateLabelMapping.Api.Data.Entities;
using PlateLabelMapping.Api.Dtos;

namespace PlateLabelMapping.Api.Repositories;

public interface IBulkMappingRepository
{
    Task<(int Inserted, int Skipped)> BulkInsertPlateNumbersAsync(
        IReadOnlyList<string> numbers, CancellationToken ct);

    Task<int> AttachLabelToPlatesAsync(
        int labelId, IReadOnlyList<long> plateIds, string? assignedBy, CancellationToken ct);

    Task<int> DetachLabelFromPlatesAsync(
        int labelId, IReadOnlyList<long> plateIds, CancellationToken ct);

    Task<int> AttachLabelsToPlateAsync(
        long plateId, IReadOnlyList<int> labelIds, string? assignedBy, CancellationToken ct);

    Task<int> DetachLabelsFromPlateAsync(
        long plateId, IReadOnlyList<int> labelIds, CancellationToken ct);

    Task<int> ApplyPairsAsync(
        IReadOnlyList<MappingPair> pairs, string? assignedBy, CancellationToken ct);

    Task<int> DetachLabelFromAllPlatesAsync(int labelId, CancellationToken ct);

    Task<BulkCreatePlatesWithLabelResponse> BulkInsertPlatesWithLabelAsync(
        int labelId, IReadOnlyList<string> numbers, string? assignedBy, CancellationToken ct);

    Task<MappingSyncResponse> SetLabelsForPlateAsync(
        long plateId, IReadOnlyList<int> labelIds, string? assignedBy, CancellationToken ct);

    Task<MappingSyncResponse> SetPlatesForLabelAsync(
        int labelId, IReadOnlyList<long> plateIds, string? assignedBy, CancellationToken ct);

    Task<IReadOnlyList<Label>> GetLabelsForPlateAsync(long plateId, CancellationToken ct);

    Task<(IReadOnlyList<PlateNumber> Items, long Total)> GetPlatesForLabelAsync(
        int labelId, int page, int pageSize, CancellationToken ct);
}
