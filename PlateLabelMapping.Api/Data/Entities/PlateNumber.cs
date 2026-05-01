namespace PlateLabelMapping.Api.Data.Entities;

public class PlateNumber
{
    public long Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<PlateNumberLabel> PlateNumberLabels { get; set; } = new List<PlateNumberLabel>();
    public virtual ICollection<Label> Labels { get; set; } = new List<Label>();
}
