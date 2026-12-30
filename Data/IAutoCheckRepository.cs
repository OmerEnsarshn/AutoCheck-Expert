using AutoCheckExpert.Domain;

namespace AutoCheckExpert.Data;

public interface IAutoCheckRepository : IDisposable
{
    string StorageDescription { get; }
    DatabaseOptions Options { get; }

    // Dashboard
    DashboardSummary GetDashboardSummary();

    // Customers
    List<Customer> GetCustomers();
    Customer? GetCustomerById(int id);
    int SaveCustomer(Customer customer);
    void DeleteCustomer(int id);

    // Vehicles
    List<Vehicle> GetVehicles();
    List<Vehicle> GetVehiclesByCustomer(int customerId);
    Vehicle? GetVehicleById(int id);
    int SaveVehicle(Vehicle vehicle);
    void DeleteVehicle(int id);

    // Inspections
    List<Inspection> GetInspections();
    List<Inspection> GetInspectionsByVehicle(int vehicleId);
    Inspection? GetInspectionById(int id);
    Inspection? GetInspectionByReportNumber(string reportNumber);
    InspectionDetail? GetInspectionDetail(int id);
    int CreateInspection(int vehicleId, string package, string technician, bool isSample = false);
    void UpdateInspectionMeta(int id, string package, string status, string technician, string generalNote);
    void SaveInspectionSummary(int id, string summary, bool markReady);
    void FinalizeInspectionReport(int id, string reportNumber, string verificationHash, string summary);
    bool ReportNumberExists(string reportNumber, int excludeInspectionId = 0);
    void DeleteInspection(int id);

    // Technical checks
    List<CheckItem> GetCheckItems(int inspectionId);
    int AddCheckItem(CheckItem item);
    void SaveCheckItem(CheckItem item);
    void DeleteCheckItem(int id);

    // Body & Paint
    List<BodyPart> GetBodyParts(int inspectionId);
    void SaveBodyPart(BodyPart part);

    // OBD
    List<ObdCode> GetObdCodes(int inspectionId);
    int SaveObdCode(ObdCode code);
    void DeleteObdCode(int id);

    // Tires
    List<TireCheck> GetTireChecks(int inspectionId);
    void SaveTireCheck(TireCheck tire);

    // Findings & Finding Photos
    List<Finding> GetFindings(int inspectionId);
    List<Finding> GetRecentCriticalFindings(int limit = 10);
    int SaveFinding(Finding finding);
    void DeleteFinding(int id);

    List<FindingPhoto> GetFindingPhotos(int inspectionId);
    List<FindingPhoto> GetPhotosByFinding(int findingId);
    int SaveFindingPhoto(FindingPhoto photo);
    void DeleteFindingPhoto(int id);

    // Business settings
    BusinessProfile GetBusinessProfile();
    void SaveBusinessProfile(BusinessProfile profile);
    void UpdateLastBackupTimestamp(string isoTimestamp);

    // Audit Log (append-only, kullanıcı tarafından değiştirilemez)
    void AddAuditLog(string actionType, string entityType, string entityId, string entitySummary, object? oldValues = null, object? newValues = null);
    List<AuditLogEntry> GetAuditLogs(DateTime? fromUtc = null, DateTime? toUtc = null, string? userName = null, string? actionType = null, string? entityType = null, string? search = null, int limit = 500);

    // Sample data isolation
    bool HasSampleData();
    void SeedSampleData();
    void ClearSampleData();
}
