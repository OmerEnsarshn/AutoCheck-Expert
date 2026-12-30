using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;

namespace AutoCheckExpert.Services;

public sealed class CustomerService
{
    private readonly IAutoCheckRepository repository;

    public CustomerService(IAutoCheckRepository repository)
    {
        this.repository = repository;
    }

    public List<Customer> GetAll() => repository.GetCustomers();
    public Customer? GetById(int id) => repository.GetCustomerById(id);

    public int Save(Customer customer)
    {
        ValidationService.ValidateCustomer(customer);
        return repository.SaveCustomer(customer);
    }

    public void Delete(int id) => repository.DeleteCustomer(id);
}

public sealed class VehicleService
{
    private readonly IAutoCheckRepository repository;

    public VehicleService(IAutoCheckRepository repository)
    {
        this.repository = repository;
    }

    public List<Vehicle> GetAll() => repository.GetVehicles();
    public List<Vehicle> GetByCustomer(int customerId) => repository.GetVehiclesByCustomer(customerId);
    public Vehicle? GetById(int id) => repository.GetVehicleById(id);

    public int Save(Vehicle vehicle)
    {
        ValidationService.ValidateVehicle(vehicle);
        return repository.SaveVehicle(vehicle);
    }

    public void Delete(int id) => repository.DeleteVehicle(id);
}

public sealed class InspectionService
{
    private readonly IAutoCheckRepository repository;
    private readonly PhotoStorageService photoStorage;
    private readonly QualityCheckService qualityCheckService;
    private readonly ReportVerificationService verificationService;

    public InspectionService(
        IAutoCheckRepository repository,
        PhotoStorageService photoStorage,
        QualityCheckService qualityCheckService,
        ReportVerificationService verificationService)
    {
        this.repository = repository;
        this.photoStorage = photoStorage;
        this.qualityCheckService = qualityCheckService;
        this.verificationService = verificationService;
    }

    public DashboardSummary GetDashboardSummary() => repository.GetDashboardSummary();
    public List<Inspection> GetAll() => repository.GetInspections();
    public List<Inspection> GetByVehicle(int vehicleId) => repository.GetInspectionsByVehicle(vehicleId);
    public InspectionDetail? GetDetail(int id) => repository.GetInspectionDetail(id);
    public List<Finding> GetRecentCriticalFindings(int limit = 8) => repository.GetRecentCriticalFindings(limit);

    public int StartInspection(int vehicleId, string package, string technician)
    {
        if (vehicleId <= 0)
            throw new ArgumentException("Ekspertiz başlatmak için geçerli bir araç seçilmelidir.");
        if (string.IsNullOrWhiteSpace(package))
            throw new ArgumentException("Ekspertiz paketi seçilmelidir.");

        return repository.CreateInspection(vehicleId, package, technician);
    }

    public void UpdateMeta(int id, string package, string status, string technician, string generalNote)
    {
        // Kalite kontrolden geçmeden doğrudan 'Rapor Hazır' seçilmesini engelle
        if (string.Equals(status, "Rapor Hazır", StringComparison.OrdinalIgnoreCase))
        {
            var detail = repository.GetInspectionDetail(id);
            if (detail != null)
            {
                var qc = qualityCheckService.Evaluate(detail);
                if (!qc.Passed)
                    throw new InvalidOperationException($"Kalite kontrolünde {qc.BlockingCount} adet zorunlu eksik bulunduğu için durum 'Rapor Hazır' olarak değiştirilemez. Lütfen Kalite Kontrol ekranından eksikleri tamamlayın.");
            }
        }

        repository.UpdateInspectionMeta(id, package, status, technician, generalNote);
    }

    public void SaveCheckItem(CheckItem item) => repository.SaveCheckItem(item);
    public int AddCheckItem(CheckItem item) => repository.AddCheckItem(item);
    public void DeleteCheckItem(int id) => repository.DeleteCheckItem(id);

    public void SaveBodyPart(BodyPart part) => repository.SaveBodyPart(part);

    public int SaveObdCode(ObdCode code)
    {
        ValidationService.ValidateObdCode(code);
        return repository.SaveObdCode(code);
    }

    public void DeleteObdCode(int id) => repository.DeleteObdCode(id);

    public void SaveTireCheck(TireCheck tire) => repository.SaveTireCheck(tire);

    public int SaveFinding(Finding finding)
    {
        ValidationService.ValidateFinding(finding);
        return repository.SaveFinding(finding);
    }

    public void DeleteFinding(int id)
    {
        foreach (var photo in repository.GetPhotosByFinding(id))
            photoStorage.DeletePhotoFile(photo.FilePath);
        repository.DeleteFinding(id);
    }

    // --- Bulgu Fotoğrafları ---
    public List<FindingPhoto> GetPhotosByFinding(int findingId) => repository.GetPhotosByFinding(findingId);

    public int AddFindingPhoto(int inspectionId, int findingId, string sourceFilePath, string caption)
    {
        var storedPath = photoStorage.StorePhoto(sourceFilePath, inspectionId, findingId);
        return repository.SaveFindingPhoto(new FindingPhoto(0, inspectionId, findingId, storedPath, caption.Trim(), DateTime.Now.ToString("O")));
    }

    public void UpdateFindingPhotoCaption(FindingPhoto photo, string newCaption) =>
        repository.SaveFindingPhoto(photo with { Caption = newCaption.Trim() });

    public void ReplaceFindingPhoto(FindingPhoto photo, string newSourceFilePath)
    {
        var current = repository.GetPhotosByFinding(photo.FindingId).FirstOrDefault(p => p.Id == photo.Id) ?? photo;
        var newPath = photoStorage.ReplacePhoto(current.FilePath, newSourceFilePath, current.InspectionId, current.FindingId);
        repository.SaveFindingPhoto(current with { FilePath = newPath });
    }

    public void DeleteFindingPhoto(FindingPhoto photo)
    {
        repository.DeleteFindingPhoto(photo.Id);
        photoStorage.DeletePhotoFile(photo.FilePath);
    }

    // --- Kalite Kontrol & QR Mühürlü Rapor Tamamlama ---
    public QualityCheckResult RunQualityCheck(int inspectionId)
    {
        var detail = repository.GetInspectionDetail(inspectionId)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");
        return qualityCheckService.Evaluate(detail);
    }

    public string CompleteAndSealReport(int inspectionId, string summary)
    {
        var detail = repository.GetInspectionDetail(inspectionId)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");

        var qc = qualityCheckService.Evaluate(detail);
        if (!qc.Passed)
            throw new InvalidOperationException($"Kalite kontrolü başarısız ({qc.BlockingCount} zorunlu eksik). Ekspertiz tamamlanamaz.");

        return verificationService.FinalizeAndSeal(inspectionId, summary);
    }

    public ReportVerificationResult VerifyReport(string qrOrReportNumber) =>
        verificationService.Verify(qrOrReportNumber);

    public string BuildQrPayload(InspectionDetail detail) =>
        verificationService.BuildQrPayload(detail);

    public void SaveSummary(int id, string summary, bool markReady)
    {
        if (markReady)
        {
            CompleteAndSealReport(id, summary);
            return;
        }
        repository.SaveInspectionSummary(id, summary, markReady: false);
    }

    public void Delete(int id)
    {
        foreach (var photo in repository.GetFindingPhotos(id))
            photoStorage.DeletePhotoFile(photo.FilePath);
        repository.DeleteInspection(id);
    }

    public BusinessProfile GetBusinessProfile() => repository.GetBusinessProfile();

    public void SaveBusinessProfile(BusinessProfile profile)
    {
        ValidationService.ValidateBusinessProfile(profile);
        repository.SaveBusinessProfile(profile);
    }

    public List<AuditLogEntry> GetAuditLogs(DateTime? fromUtc = null, DateTime? toUtc = null, string? userName = null, string? actionType = null, string? entityType = null, string? search = null) =>
        repository.GetAuditLogs(fromUtc, toUtc, userName, actionType, entityType, search);

    public bool HasSampleData() => repository.HasSampleData();
    public void SeedSampleData() => repository.SeedSampleData();
    public void ClearSampleData() => repository.ClearSampleData();
}
