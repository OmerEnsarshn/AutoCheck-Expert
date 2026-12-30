namespace AutoCheckExpert.Data;

internal sealed class CustomerEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string Note { get; set; } = "";
    public bool IsSample { get; set; }

    public List<VehicleEntity> Vehicles { get; set; } = [];
}

internal sealed class VehicleEntity
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string Plate { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public int Mileage { get; set; }
    public string FuelType { get; set; } = "Benzin";
    public string Transmission { get; set; } = "Otomatik";
    public string EngineInfo { get; set; } = "";
    public string Vin { get; set; } = "";
    public string Color { get; set; } = "";
    public bool IsSample { get; set; }

    public CustomerEntity? Customer { get; set; }
    public List<InspectionEntity> Inspections { get; set; } = [];
}

internal sealed class InspectionEntity
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public string Date { get; set; } = "";
    public string Package { get; set; } = "";
    public string Status { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Technician { get; set; } = "";
    public string CompletedAt { get; set; } = "";
    public string GeneralNote { get; set; } = "";
    public bool IsSample { get; set; }
    public string ReportNumber { get; set; } = "";
    public string VerificationHash { get; set; } = "";
    public string VerifiedAt { get; set; } = "";

    public VehicleEntity? Vehicle { get; set; }
    public List<CheckItemEntity> CheckItems { get; set; } = [];
    public List<BodyPartEntity> BodyParts { get; set; } = [];
    public List<ObdCodeEntity> ObdCodes { get; set; } = [];
    public List<TireCheckEntity> TireChecks { get; set; } = [];
    public List<FindingEntity> Findings { get; set; } = [];
    public List<FindingPhotoEntity> FindingPhotos { get; set; } = [];
}

internal sealed class CheckItemEntity
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public string Section { get; set; } = "";
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Kontrol Edilmedi";
    public string Measurement { get; set; } = "";
    public string Unit { get; set; } = "";
    public string Note { get; set; } = "";

    public InspectionEntity? Inspection { get; set; }
}

internal sealed class BodyPartEntity
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Orijinal";
    public string Thickness { get; set; } = "";
    public string Note { get; set; } = "";

    public InspectionEntity? Inspection { get; set; }
}

internal sealed class ObdCodeEntity
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public string Code { get; set; } = "";
    public string SystemName { get; set; } = "Motor / ECU";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Aktif";
    public string Note { get; set; } = "";

    public InspectionEntity? Inspection { get; set; }
}

internal sealed class TireCheckEntity
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public string Position { get; set; } = "";
    public string TreadDepthMm { get; set; } = "";
    public string PressurePsi { get; set; } = "";
    public string DotCode { get; set; } = "";
    public string Status { get; set; } = "Kontrol Edilmedi";
    public string Note { get; set; } = "";

    public InspectionEntity? Inspection { get; set; }
}

internal sealed class FindingEntity
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public string Category { get; set; } = "";
    public string Severity { get; set; } = "Dikkat";
    public string RelatedPart { get; set; } = "";
    public string Description { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public string CreatedAt { get; set; } = "";

    public InspectionEntity? Inspection { get; set; }
    public List<FindingPhotoEntity> Photos { get; set; } = [];
}

internal sealed class FindingPhotoEntity
{
    public int Id { get; set; }
    public int InspectionId { get; set; }
    public int FindingId { get; set; }
    public string FilePath { get; set; } = "";
    public string Caption { get; set; } = "";
    public string CreatedAt { get; set; } = "";

    public InspectionEntity? Inspection { get; set; }
    public FindingEntity? Finding { get; set; }
}

internal sealed class AuditLogEntity
{
    public int Id { get; set; }
    public string TimestampUtc { get; set; } = "";
    public string UserName { get; set; } = "";
    public string UserRole { get; set; } = "";
    public string ActionType { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string EntitySummary { get; set; } = "";
    public string OldValuesJson { get; set; } = "";
    public string NewValuesJson { get; set; } = "";
}

internal sealed class BusinessProfileEntity
{
    public int Id { get; set; }
    public string BusinessName { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string Website { get; set; } = "";
    public string TaxOffice { get; set; } = "";
    public string TaxNumber { get; set; } = "";
    public string LogoPath { get; set; } = "";
    public string ReportTitle { get; set; } = "";
    public string ReportFooter { get; set; } = "";
    public string SignatureText { get; set; } = "";
    public string DefaultTechnician { get; set; } = "";
    public string BackupDirectory { get; set; } = "";
    public bool AutoBackupEnabled { get; set; } = true;
    public int AutoBackupIntervalMinutes { get; set; } = 30;
    public string LastBackupAt { get; set; } = "";
}
