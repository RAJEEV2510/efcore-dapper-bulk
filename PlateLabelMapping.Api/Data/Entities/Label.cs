namespace PlateLabelMapping.Api.Data.Entities;

public class Label
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Color { get; set; }
    public DateTime CreatedAt { get; set; }

    public virtual ICollection<PlateNumberLabel> PlateNumberLabels { get; set; } = new List<PlateNumberLabel>();
    public virtual ICollection<PlateNumber> PlateNumbers { get; set; } = new List<PlateNumber>();
}
