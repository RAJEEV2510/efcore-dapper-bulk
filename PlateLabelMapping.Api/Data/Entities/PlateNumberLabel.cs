namespace PlateLabelMapping.Api.Data.Entities;

public class PlateNumberLabel
{
    public long PlateNumberId { get; set; }
    public int LabelId { get; set; }
    public DateTime AssignedAt { get; set; }
    public string? AssignedBy { get; set; }

    public virtual PlateNumber? PlateNumber { get; set; }
    public virtual Label? Label { get; set; }
}
