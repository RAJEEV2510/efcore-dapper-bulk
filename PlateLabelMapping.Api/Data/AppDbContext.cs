using Microsoft.EntityFrameworkCore;
using PlateLabelMapping.Api.Data.Entities;

namespace PlateLabelMapping.Api.Data;

public abstract class BaseDbContext : DbContext
{
    protected BaseDbContext(DbContextOptions options) : base(options) { }

    public DbSet<PlateNumber> PlateNumbers => Set<PlateNumber>();
    public DbSet<Label> Labels => Set<Label>();
    public DbSet<PlateNumberLabel> PlateNumberLabels => Set<PlateNumberLabel>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<PlateNumber>(e =>
        {
            e.ToTable("plate_numbers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();
            e.Property(x => x.Number).HasColumnName("number").HasMaxLength(32).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            e.HasIndex(x => x.Number).IsUnique();
        });

        b.Entity<Label>(e =>
        {
            e.ToTable("labels");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(64).IsRequired();
            e.Property(x => x.Color).HasColumnName("color").HasMaxLength(16);
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<PlateNumber>()
            .HasMany(p => p.Labels)
            .WithMany(l => l.PlateNumbers)
            .UsingEntity<PlateNumberLabel>(
                j => j
                    .HasOne(pl => pl.Label)
                    .WithMany(l => l.PlateNumberLabels)
                    .HasForeignKey(pl => pl.LabelId)
                    .OnDelete(DeleteBehavior.Cascade),
                j => j
                    .HasOne(pl => pl.PlateNumber)
                    .WithMany(p => p.PlateNumberLabels)
                    .HasForeignKey(pl => pl.PlateNumberId)
                    .OnDelete(DeleteBehavior.Cascade),
                j =>
                {
                    j.ToTable("plate_number_labels");
                    j.HasKey(x => new { x.PlateNumberId, x.LabelId });
                    j.Property(x => x.PlateNumberId).HasColumnName("plate_number_id");
                    j.Property(x => x.LabelId).HasColumnName("label_id");
                    j.Property(x => x.AssignedAt).HasColumnName("assigned_at").HasDefaultValueSql("NOW()");
                    j.Property(x => x.AssignedBy).HasColumnName("assigned_by").HasMaxLength(128);
                    j.HasIndex(x => new { x.LabelId, x.PlateNumberId }).HasDatabaseName("ix_pnl_label_plate");
                });
    }
}

public sealed class AppDbContext : BaseDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
}

public sealed class LazyAppDbContext : BaseDbContext
{
    public LazyAppDbContext(DbContextOptions<LazyAppDbContext> options) : base(options) { }
}
