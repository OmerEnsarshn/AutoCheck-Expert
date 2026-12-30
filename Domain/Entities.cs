namespace AutoCheckExpert.Domain;

public static class CurrentUserContext
{
    public static string UserName { get; set; } = "Ahmet Yılmaz";
    public static string Role { get; set; } = "Ekspertiz Uzmanı";
}

public sealed record Customer(
    int Id,
    string Name,
    string Phone,
    string Email,
    string Address = "",
    string Note = "",
    bool IsSample = false)
{
    public override string ToString() => Name;
}

public sealed record Vehicle(
    int Id,
    int CustomerId,
    string Plate,
    string Brand,
    string Model,
    int Year,
    int Mileage,
    string FuelType = "Benzin",
    string Transmission = "Otomatik",
    string EngineInfo = "",
    string Vin = "",
    string Color = "",
    bool IsSample = false)
{
    public string FullName => $"{Brand} {Model}".Trim();
    public override string ToString() => $"{Plate} · {Brand} {Model}".Trim();
}

public sealed record Inspection(
    int Id,
    int VehicleId,
    string Date,
    string Package,
    string Status,
    string Summary,
    string Technician = "",
    string CompletedAt = "",
    string GeneralNote = "",
    bool IsSample = false,
    string ReportNumber = "",
    string VerificationHash = "",
    string VerifiedAt = "")
{
    public string ReportCode => string.IsNullOrWhiteSpace(ReportNumber) ? $"ACE-{Id:D5}" : ReportNumber;
}

public sealed record CheckItem(
    int Id,
    int InspectionId,
    string Section,
    string Name,
    string Status,
    string Measurement,
    string Unit,
    string Note);

public sealed record BodyPart(
    int Id,
    int InspectionId,
    string Name,
    string Status,
    string Thickness,
    string Note);

public sealed record ObdCode(
    int Id,
    int InspectionId,
    string Code,
    string SystemName,
    string Description,
    string Status,
    string Note);

public sealed record TireCheck(
    int Id,
    int InspectionId,
    string Position,
    string TreadDepthMm,
    string PressurePsi,
    string DotCode,
    string Status,
    string Note);

public sealed record Finding(
    int Id,
    int InspectionId,
    string Category,
    string Severity,
    string RelatedPart,
    string Description,
    string Recommendation,
    string CreatedAt);

public sealed record FindingPhoto(
    int Id,
    int InspectionId,
    int FindingId,
    string FilePath,
    string Caption,
    string CreatedAt);

public sealed record AuditLogEntry(
    int Id,
    string TimestampUtc,
    string UserName,
    string UserRole,
    string ActionType,
    string EntityType,
    string EntityId,
    string EntitySummary,
    string OldValuesJson,
    string NewValuesJson);

public sealed record BusinessProfile(
    int Id,
    string BusinessName,
    string OwnerName,
    string Phone,
    string Email,
    string Address,
    string Website,
    string TaxOffice,
    string TaxNumber,
    string LogoPath,
    string ReportTitle,
    string ReportFooter,
    string SignatureText,
    string DefaultTechnician,
    string BackupDirectory = "",
    bool AutoBackupEnabled = true,
    int AutoBackupIntervalMinutes = 30,
    string LastBackupAt = "");

public sealed record InspectionDetail(
    Inspection Inspection,
    Vehicle Vehicle,
    Customer Customer,
    IReadOnlyList<CheckItem> CheckItems,
    IReadOnlyList<BodyPart> BodyParts,
    IReadOnlyList<ObdCode> ObdCodes,
    IReadOnlyList<TireCheck> TireChecks,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<FindingPhoto> FindingPhotos);

public sealed record DashboardSummary(
    int TodayCount,
    int PendingCount,
    int ReadyCount,
    int CriticalFindingsCount,
    int TotalCustomers,
    int TotalVehicles,
    bool HasSampleData);

public enum QualityTargetArea
{
    MetaInfo,
    TechnicalChecks,
    BodyAndPaint,
    ObdDiagnostics,
    TireChecks,
    Findings,
    AiSummary
}

public sealed record QualityCheckIssue(
    string Category,
    string Message,
    bool IsBlocking,
    QualityTargetArea TargetArea,
    string? TargetSection = null);

public sealed record QualityCheckResult(
    bool Passed,
    IReadOnlyList<QualityCheckIssue> Issues)
{
    public int BlockingCount => Issues.Count(x => x.IsBlocking);
    public int WarningCount => Issues.Count(x => !x.IsBlocking);
}

public enum VerificationStatus
{
    Valid,
    Tampered,
    NotCompleted,
    NotFound
}

public sealed record ReportVerificationResult(
    VerificationStatus Status,
    string Title,
    string DetailMessage,
    InspectionDetail? InspectionDetail = null,
    string StoredHash = "",
    string ComputedHash = "");

public sealed record BackupFileInfo(
    string FileName,
    string FullPath,
    DateTime CreatedAt,
    long SizeBytes,
    bool IsPreRestoreBackup);

public static class InspectionCatalog
{
    public static readonly string[] Packages = ["Standart", "Full", "Premium"];
    public static readonly string[] InspectionStatuses = ["Taslak", "Bekliyor", "İnceleniyor", "Rapor Hazır"];
    public static readonly string[] CheckStatuses = ["Kontrol Edilmedi", "Normal", "Dikkat", "Sorunlu"];
    public static readonly string[] BodyStatuses = ["Orijinal", "Lokal Boyalı", "Boyalı", "Değişen", "Hasarlı"];
    public static readonly string[] ObdStatuses = ["Aktif", "Geçmiş", "Silindi"];
    public static readonly string[] FindingSeverities = ["Kritik", "Dikkat", "Bilgi"];
    public static readonly string[] FuelTypes = ["Benzin", "Dizel", "Hibrit", "Elektrik", "LPG"];
    public static readonly string[] Transmissions = ["Otomatik", "Manuel", "Yarı Otomatik"];

    public static readonly string[] TechnicalSections =
    [
        "Motor",
        "Şanzıman",
        "Fren",
        "Süspansiyon",
        "Elektrik",
        "Alt Takım"
    ];

    public static readonly string[] FindingCategories =
    [
        "Motor",
        "Şanzıman",
        "Fren",
        "Süspansiyon",
        "Elektrik",
        "Alt Takım",
        "Kaporta & Boya",
        "OBD Diagnostik",
        "Lastikler",
        "Genel"
    ];

    public static readonly string[] BodyPartNames =
    [
        "Ön Tampon",
        "Kaput",
        "Sol Ön Çamurluk",
        "Sağ Ön Çamurluk",
        "Sol Ön Kapı",
        "Sağ Ön Kapı",
        "Tavan",
        "Sol Arka Kapı",
        "Sağ Arka Kapı",
        "Sol Arka Çamurluk",
        "Sağ Arka Çamurluk",
        "Bagaj Kapağı",
        "Arka Tampon"
    ];

    public static readonly string[] TirePositions =
    [
        "Sol Ön",
        "Sağ Ön",
        "Sol Arka",
        "Sağ Arka"
    ];

    public static IReadOnlyList<(string Section, string Name, string Unit)> DefaultCheckTemplates(string package)
    {
        var items = new List<(string Section, string Name, string Unit)>
        {
            ("Motor", "Motor yağ seviyesi ve kalitesi", "L"),
            ("Motor", "Soğutma sistemi ve antifriz", "°C"),
            ("Motor", "Motor yağ / sıvı kaçağı kontrolü", ""),
            ("Motor", "Triger / kayış ve hortum durumu", ""),
            ("Şanzıman", "Vites geçişleri ve kavrama", ""),
            ("Şanzıman", "Şanzıman yağ kaçağı kontrolü", ""),
            ("Fren", "Ön fren disk ve balata durumu", "mm"),
            ("Fren", "Arka fren disk ve balata durumu", "mm"),
            ("Fren", "El freni ve hidrolik seviyesi", "%"),
            ("Süspansiyon", "Ön amortisör ve yaylar", "%"),
            ("Süspansiyon", "Arka amortisör ve yaylar", "%"),
            ("Elektrik", "Akü voltajı ve şarj dinamosu", "V"),
            ("Elektrik", "Aydınlatma, silecek ve klima", ""),
            ("Alt Takım", "Rot, salıncak ve burçlar", ""),
            ("Alt Takım", "Egzoz hattı ve şasi altı görsel kontrol", "")
        };

        if (string.Equals(package, "Full", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(package, "Premium", StringComparison.OrdinalIgnoreCase))
        {
            items.Add(("Motor", "Turbo / enjektör çalışma sesi", "bar"));
            items.Add(("Elektrik", "Multimedya, sensör ve güvenlik sistemleri", ""));
        }

        if (string.Equals(package, "Premium", StringComparison.OrdinalIgnoreCase))
        {
            items.Add(("Motor", "Dinamometre / performans değerlendirmesi", "HP"));
            items.Add(("Alt Takım", "Şasi geometrisi ve korozyon kontrolü", ""));
        }

        return items;
    }

    public static BusinessProfile DefaultBusinessProfile() => new(
        Id: 1,
        BusinessName: "AutoCheck Expert Oto Ekspertiz",
        OwnerName: "Ahmet Yılmaz",
        Phone: "0424 123 45 67",
        Email: "bilgi@autocheckexpert.com.tr",
        Address: "Merkez / Elazığ",
        Website: "www.autocheckexpert.com.tr",
        TaxOffice: "Hazar Vergi Dairesi",
        TaxNumber: "1234567890",
        LogoPath: "",
        ReportTitle: "KURUMSAL OTO EKSPERTİZ RAPORU",
        ReportFooter: "Bu rapor ekspertiz anındaki teknik gözlem ve ölçümleri yansıtır. Nihai değerlendirme ekspertiz uzmanına aittir.",
        SignatureText: "Ahmet Yılmaz · TSE Belgeli Ekspertiz Uzmanı",
        DefaultTechnician: "Ahmet Yılmaz",
        BackupDirectory: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoCheckExpert", "Backups"),
        AutoBackupEnabled: true,
        AutoBackupIntervalMinutes: 30,
        LastBackupAt: "");
}
