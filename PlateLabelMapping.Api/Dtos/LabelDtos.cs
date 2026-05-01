using System.ComponentModel.DataAnnotations;

namespace PlateLabelMapping.Api.Dtos;

public sealed record LabelResponse(
    int Id,
    string Name,
    string? Color,
    DateTime CreatedAt);

public sealed record CreateLabelRequest(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    [StringLength(16)] string? Color);

public sealed record UpdateLabelRequest(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    [StringLength(16)] string? Color);
