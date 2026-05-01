namespace PlateLabelMapping.Api;

public sealed class BulkLimitsOptions
{
    public const string SectionName = "BulkLimits";

    public int MaxPlateIdsPerRequest { get; set; } = 50_000;
    public int MaxLabelIdsPerRequest { get; set; } = 1_000;
    public int MaxBulkPlateInsert { get; set; } = 100_000;
    public int MaxBulkPairsPerRequest { get; set; } = 100_000;
}
