using System.ComponentModel.DataAnnotations;

namespace PlateLabelMapping.Api.Dtos;

public sealed record AttachLabelToPlatesRequest(
    [Required, MinLength(1)] IReadOnlyList<long> PlateIds,
    [StringLength(128)] string? AssignedBy);

public sealed record AttachLabelsToPlateRequest(
    [Required, MinLength(1)] IReadOnlyList<int> LabelIds,
    [StringLength(128)] string? AssignedBy);

public sealed record DetachLabelFromPlatesRequest(
    [Required, MinLength(1)] IReadOnlyList<long> PlateIds);

public sealed record DetachLabelsFromPlateRequest(
    [Required, MinLength(1)] IReadOnlyList<int> LabelIds);

public sealed record MappingPair(
    [Required] long PlateId,
    [Required] int LabelId);

public sealed record BulkMappingRequest(
    [Required, MinLength(1)] IReadOnlyList<MappingPair> Pairs,
    [StringLength(128)] string? AssignedBy);

public sealed record MappingMutationResponse(
    int AffectedRows);

public sealed record BulkCreatePlatesWithLabelRequest(
    [Required, MinLength(1)] IReadOnlyList<string> Numbers,
    [StringLength(128)] string? AssignedBy);

public sealed record BulkCreatePlatesWithLabelResponse(
    int PlatesInserted,
    int PlatesSkipped,
    int MappingsInserted,
    int MappingsSkipped);

public sealed record SetLabelsForPlateRequest(
    [Required] IReadOnlyList<int> LabelIds,
    [StringLength(128)] string? AssignedBy);

public sealed record SetPlatesForLabelRequest(
    [Required] IReadOnlyList<long> PlateIds,
    [StringLength(128)] string? AssignedBy);

public sealed record MappingSyncResponse(
    int Added,
    int Removed);
