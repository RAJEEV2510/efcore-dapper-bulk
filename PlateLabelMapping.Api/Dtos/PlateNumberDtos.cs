using System.ComponentModel.DataAnnotations;

namespace PlateLabelMapping.Api.Dtos;

public sealed record PlateNumberResponse(
    long Id,
    string Number,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record PlateNumberWithLabelsResponse(
    long Id,
    string Number,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<LabelResponse> Labels);

public sealed record CreatePlateNumberRequest(
    [Required, StringLength(32, MinimumLength = 1)] string Number);

public sealed record UpdatePlateNumberRequest(
    [Required, StringLength(32, MinimumLength = 1)] string Number);

public sealed record BulkCreatePlateNumbersRequest(
    [Required, MinLength(1)] IReadOnlyList<string> Numbers);

public sealed record BulkCreatePlateNumbersResponse(
    int Inserted,
    int Skipped);

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    long Total);
