using Microsoft.EntityFrameworkCore;

namespace AutoCheckExpert.Data;

/// <summary>
/// Çoklu sağlayıcı (SQLite ve SQL Server) destekli Entity Framework Core DbContext.
/// </summary>
internal sealed class AutoCheckDbContext : DbContext
{
    private readonly DatabaseOptions options;

    public AutoCheckDbContext(DatabaseOptions databaseOptions)
    {
        options = databaseOptions;
    }

    public DbSet<CustomerEntity> Customers => Set<CustomerEntity>();
    public DbSet<VehicleEntity> Vehicles => Set<VehicleEntity>();
    public DbSet<InspectionEntity> Inspections => Set<InspectionEntity>();
    public DbSet<CheckItemEntity> CheckItems => Set<CheckItemEntity>();
    public DbSet<BodyPartEntity> BodyParts => Set<BodyPartEntity>();
    public DbSet<ObdCodeEntity> ObdCodes => Set<ObdCodeEntity>();
    public DbSet<TireCheckEntity> TireChecks => Set<TireCheckEntity>();
    public DbSet<FindingEntity> Findings => Set<FindingEntity>();
    public DbSet<FindingPhotoEntity> FindingPhotos => Set<FindingPhotoEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();
    public DbSet<BusinessProfileEntity> BusinessProfiles => Set<BusinessProfileEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (optionsBuilder.IsConfigured) return;

        if (options.Provider == DatabaseProviderType.SqlServer)
        {
            optionsBuilder.UseSqlServer(options.SqlServerConnectionString);
        }
        else
        {
            var dir = Path.GetDirectoryName(options.ResolvedSqlitePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            optionsBuilder.UseSqlite(options.EffectiveConnectionString);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerEntity>(e =>
        {
            e.ToTable("Customers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(160);
            e.Property(x => x.Phone).IsRequired().HasMaxLength(40);
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Note).HasMaxLength(500);
        });

        modelBuilder.Entity<VehicleEntity>(e =>
        {
            e.ToTable("Vehicles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Plate).IsRequired().HasMaxLength(24);
            e.Property(x => x.Brand).IsRequired().HasMaxLength(80);
            e.Property(x => x.Model).IsRequired().HasMaxLength(100);
            e.Property(x => x.FuelType).HasMaxLength(40);
            e.Property(x => x.Transmission).HasMaxLength(40);
            e.Property(x => x.EngineInfo).HasMaxLength(120);
            e.Property(x => x.Vin).HasMaxLength(32);
            e.Property(x => x.Color).HasMaxLength(60);

            e.HasIndex(x => x.Plate).IsUnique();
            e.HasOne(x => x.Customer)
                .WithMany(c => c.Vehicles)
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InspectionEntity>(e =>
        {
            e.ToTable("Inspections");
            e.HasKey(x => x.Id);
            e.Property(x => x.Date).IsRequired().HasMaxLength(64);
            e.Property(x => x.Package).IsRequired().HasMaxLength(60);
            e.Property(x => x.Status).IsRequired().HasMaxLength(40);
            e.Property(x => x.Technician).HasMaxLength(120);
            e.Property(x => x.CompletedAt).HasMaxLength(64);
            e.Property(x => x.ReportNumber).HasMaxLength(40);
            e.Property(x => x.VerificationHash).HasMaxLength(128);
            e.Property(x => x.VerifiedAt).HasMaxLength(64);

            e.HasOne(x => x.Vehicle)
                .WithMany(v => v.Inspections)
                .HasForeignKey(x => x.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CheckItemEntity>(e =>
        {
            e.ToTable("CheckItems");
            e.HasKey(x => x.Id);
            e.Property(x => x.Section).IsRequired().HasMaxLength(60);
            e.Property(x => x.Name).IsRequired().HasMaxLength(180);
            e.Property(x => x.Status).IsRequired().HasMaxLength(40);
            e.Property(x => x.Measurement).HasMaxLength(60);
            e.Property(x => x.Unit).HasMaxLength(30);

            e.HasOne(x => x.Inspection)
                .WithMany(i => i.CheckItems)
                .HasForeignKey(x => x.InspectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BodyPartEntity>(e =>
        {
            e.ToTable("BodyParts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(80);
            e.Property(x => x.Status).IsRequired().HasMaxLength(40);
            e.Property(x => x.Thickness).HasMaxLength(40);

            e.HasIndex(x => new { x.InspectionId, x.Name }).IsUnique();
            e.HasOne(x => x.Inspection)
                .WithMany(i => i.BodyParts)
                .HasForeignKey(x => x.InspectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ObdCodeEntity>(e =>
        {
            e.ToTable("ObdCodes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).IsRequired().HasMaxLength(20);
            e.Property(x => x.SystemName).HasMaxLength(80);
            e.Property(x => x.Description).IsRequired().HasMaxLength(300);
            e.Property(x => x.Status).IsRequired().HasMaxLength(30);

            e.HasOne(x => x.Inspection)
                .WithMany(i => i.ObdCodes)
                .HasForeignKey(x => x.InspectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TireCheckEntity>(e =>
        {
            e.ToTable("TireChecks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Position).IsRequired().HasMaxLength(40);
            e.Property(x => x.TreadDepthMm).HasMaxLength(20);
            e.Property(x => x.PressurePsi).HasMaxLength(20);
            e.Property(x => x.DotCode).HasMaxLength(20);
            e.Property(x => x.Status).IsRequired().HasMaxLength(40);

            e.HasIndex(x => new { x.InspectionId, x.Position }).IsUnique();
            e.HasOne(x => x.Inspection)
                .WithMany(i => i.TireChecks)
                .HasForeignKey(x => x.InspectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FindingEntity>(e =>
        {
            e.ToTable("Findings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Category).IsRequired().HasMaxLength(60);
            e.Property(x => x.Severity).IsRequired().HasMaxLength(30);
            e.Property(x => x.RelatedPart).IsRequired().HasMaxLength(140);
            e.Property(x => x.Description).IsRequired().HasMaxLength(500);
            e.Property(x => x.CreatedAt).IsRequired().HasMaxLength(64);

            e.HasOne(x => x.Inspection)
                .WithMany(i => i.Findings)
                .HasForeignKey(x => x.InspectionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FindingPhotoEntity>(e =>
        {
            e.ToTable("FindingPhotos");
            e.HasKey(x => x.Id);
            e.Property(x => x.FilePath).IsRequired().HasMaxLength(500);
            e.Property(x => x.Caption).HasMaxLength(300);
            e.Property(x => x.CreatedAt).IsRequired().HasMaxLength(64);

            e.HasOne(x => x.Finding)
                .WithMany(f => f.Photos)
                .HasForeignKey(x => x.FindingId)
                .OnDelete(DeleteBehavior.Cascade);

            // SQL Server'da çoklu cascade path hatasını önlemek için Inspection FK Restrict/NoAction tutulur;
            // Inspection silindiğinde Finding cascade silinir, o da FindingPhoto'yu cascade siler.
            e.HasOne(x => x.Inspection)
                .WithMany(i => i.FindingPhotos)
                .HasForeignKey(x => x.InspectionId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<AuditLogEntity>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.TimestampUtc).IsRequired().HasMaxLength(64);
            e.Property(x => x.UserName).IsRequired().HasMaxLength(120);
            e.Property(x => x.UserRole).HasMaxLength(80);
            e.Property(x => x.ActionType).IsRequired().HasMaxLength(40);
            e.Property(x => x.EntityType).IsRequired().HasMaxLength(60);
            e.Property(x => x.EntityId).HasMaxLength(40);
            e.Property(x => x.EntitySummary).HasMaxLength(300);
            e.HasIndex(x => x.TimestampUtc);
        });

        modelBuilder.Entity<BusinessProfileEntity>(e =>
        {
            e.ToTable("BusinessProfiles");
            e.HasKey(x => x.Id);
            e.Property(x => x.BusinessName).IsRequired().HasMaxLength(180);
            e.Property(x => x.ReportTitle).HasMaxLength(200);
            e.Property(x => x.BackupDirectory).HasMaxLength(400);
            e.Property(x => x.LastBackupAt).HasMaxLength(64);
        });
    }
}
