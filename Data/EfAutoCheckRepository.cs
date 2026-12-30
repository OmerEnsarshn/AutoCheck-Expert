using System.Text.Encodings.Web;
using System.Text.Json;
using AutoCheckExpert.Domain;
using Microsoft.EntityFrameworkCore;

namespace AutoCheckExpert.Data;

/// <summary>
/// Entity Framework Core tabanlı, SQLite ve SQL Server uyumlu repository implementasyonu.
/// Otomatik İşlem Geçmişi (Audit Log), bulgu fotoğrafları ve rapor bütünlük mühürlemesini destekler.
/// </summary>
public sealed class EfAutoCheckRepository : IAutoCheckRepository
{
    private static readonly JsonSerializerOptions AuditJsonOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly DatabaseOptions options;

    public string StorageDescription => options.DisplaySummary;
    public DatabaseOptions Options => options;

    public EfAutoCheckRepository(DatabaseOptions databaseOptions)
    {
        options = databaseOptions;
        DatabaseInitializer.Initialize(options);
    }

    private AutoCheckDbContext CreateContext() => new(options);

    private static string ToAuditJson(object? value) =>
        value == null ? "" : JsonSerializer.Serialize(value, AuditJsonOptions);

    private static void AppendAudit(AutoCheckDbContext db, string actionType, string entityType, string entityId, string summary, object? oldVal = null, object? newVal = null)
    {
        db.AuditLogs.Add(new AuditLogEntity
        {
            TimestampUtc = DateTime.UtcNow.ToString("O"),
            UserName = string.IsNullOrWhiteSpace(CurrentUserContext.UserName) ? "Sistem" : CurrentUserContext.UserName,
            UserRole = CurrentUserContext.Role,
            ActionType = actionType,
            EntityType = entityType,
            EntityId = entityId,
            EntitySummary = summary,
            OldValuesJson = ToAuditJson(oldVal),
            NewValuesJson = ToAuditJson(newVal)
        });
    }

    public void AddAuditLog(string actionType, string entityType, string entityId, string entitySummary, object? oldValues = null, object? newValues = null)
    {
        using var db = CreateContext();
        AppendAudit(db, actionType, entityType, entityId, entitySummary, oldValues, newValues);
        db.SaveChanges();
    }

    public List<AuditLogEntry> GetAuditLogs(
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        string? userName = null,
        string? actionType = null,
        string? entityType = null,
        string? search = null,
        int limit = 500)
    {
        using var db = CreateContext();
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(userName) && userName != "Tümü")
            query = query.Where(x => x.UserName == userName);

        if (!string.IsNullOrWhiteSpace(actionType) && actionType != "Tümü")
            query = query.Where(x => x.ActionType == actionType);

        if (!string.IsNullOrWhiteSpace(entityType) && entityType != "Tümü")
            query = query.Where(x => x.EntityType == entityType);

        var rows = query
            .OrderByDescending(x => x.Id)
            .Take(limit * 2)
            .ToList();

        if (fromUtc.HasValue)
            rows = rows.Where(x => DateTime.TryParse(x.TimestampUtc, out var dt) && dt.ToUniversalTime() >= fromUtc.Value).ToList();

        if (toUtc.HasValue)
            rows = rows.Where(x => DateTime.TryParse(x.TimestampUtc, out var dt) && dt.ToUniversalTime() <= toUtc.Value).ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            rows = rows.Where(x =>
                x.EntitySummary.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.EntityId.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.OldValuesJson.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.NewValuesJson.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return rows.Take(limit)
            .Select(x => new AuditLogEntry(x.Id, x.TimestampUtc, x.UserName, x.UserRole, x.ActionType, x.EntityType, x.EntityId, x.EntitySummary, x.OldValuesJson, x.NewValuesJson))
            .ToList();
    }

    public DashboardSummary GetDashboardSummary()
    {
        using var db = CreateContext();
        var inspections = db.Inspections.AsNoTracking().ToList();
        var todayCount = inspections.Count(x => DateTime.TryParse(x.Date, out var dt) && dt.Date == DateTime.Today);
        var pendingCount = inspections.Count(x => x.Status is "Taslak" or "Bekliyor" or "İnceleniyor");
        var readyCount = inspections.Count(x => x.Status == "Rapor Hazır");
        var criticalCount = db.Findings.AsNoTracking().Count(x => x.Severity == "Kritik");
        var totalCustomers = db.Customers.AsNoTracking().Count();
        var totalVehicles = db.Vehicles.AsNoTracking().Count();
        var hasSample = db.Customers.AsNoTracking().Any(x => x.IsSample) || db.Inspections.AsNoTracking().Any(x => x.IsSample);

        return new DashboardSummary(todayCount, pendingCount, readyCount, criticalCount, totalCustomers, totalVehicles, hasSample);
    }

    // --- Customers ---
    public List<Customer> GetCustomers()
    {
        using var db = CreateContext();
        return db.Customers.AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new Customer(x.Id, x.Name, x.Phone, x.Email, x.Address, x.Note, x.IsSample))
            .ToList();
    }

    public Customer? GetCustomerById(int id)
    {
        using var db = CreateContext();
        var x = db.Customers.AsNoTracking().FirstOrDefault(c => c.Id == id);
        return x == null ? null : new Customer(x.Id, x.Name, x.Phone, x.Email, x.Address, x.Note, x.IsSample);
    }

    public int SaveCustomer(Customer c)
    {
        using var db = CreateContext();
        if (c.Id == 0)
        {
            var entity = new CustomerEntity
            {
                Name = c.Name.Trim(),
                Phone = c.Phone.Trim(),
                Email = c.Email.Trim(),
                Address = c.Address.Trim(),
                Note = c.Note.Trim(),
                IsSample = c.IsSample
            };
            db.Customers.Add(entity);
            db.SaveChanges();

            if (!c.IsSample)
            {
                AppendAudit(db, "Oluşturma", "Müşteri", entity.Id.ToString(), entity.Name, null,
                    new { entity.Name, entity.Phone, entity.Email, entity.Address });
                db.SaveChanges();
            }
            return entity.Id;
        }

        var existing = db.Customers.FirstOrDefault(x => x.Id == c.Id)
            ?? throw new InvalidOperationException("Güncellenecek müşteri kaydı bulunamadı.");
        var oldSnap = new { existing.Name, existing.Phone, existing.Email, existing.Address, existing.Note };

        existing.Name = c.Name.Trim();
        existing.Phone = c.Phone.Trim();
        existing.Email = c.Email.Trim();
        existing.Address = c.Address.Trim();
        existing.Note = c.Note.Trim();

        AppendAudit(db, "Güncelleme", "Müşteri", existing.Id.ToString(), existing.Name, oldSnap,
            new { existing.Name, existing.Phone, existing.Email, existing.Address, existing.Note });
        db.SaveChanges();
        return existing.Id;
    }

    public void DeleteCustomer(int id)
    {
        using var db = CreateContext();
        if (db.Vehicles.Any(v => v.CustomerId == id))
            throw new InvalidOperationException("Bu müşteriye kayıtlı araçlar bulunduğu için silme işlemi engellendi. Önce bağlı araçları silin.");

        var entity = db.Customers.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        var oldSnap = new { entity.Name, entity.Phone, entity.Email };
        db.Customers.Remove(entity);
        AppendAudit(db, "Silme", "Müşteri", id.ToString(), entity.Name, oldSnap, null);
        db.SaveChanges();
    }

    // --- Vehicles ---
    public List<Vehicle> GetVehicles()
    {
        using var db = CreateContext();
        return db.Vehicles.AsNoTracking()
            .OrderBy(x => x.Plate)
            .Select(x => new Vehicle(x.Id, x.CustomerId, x.Plate, x.Brand, x.Model, x.Year, x.Mileage, x.FuelType, x.Transmission, x.EngineInfo, x.Vin, x.Color, x.IsSample))
            .ToList();
    }

    public List<Vehicle> GetVehiclesByCustomer(int customerId)
    {
        using var db = CreateContext();
        return db.Vehicles.AsNoTracking()
            .Where(x => x.CustomerId == customerId)
            .OrderBy(x => x.Plate)
            .Select(x => new Vehicle(x.Id, x.CustomerId, x.Plate, x.Brand, x.Model, x.Year, x.Mileage, x.FuelType, x.Transmission, x.EngineInfo, x.Vin, x.Color, x.IsSample))
            .ToList();
    }

    public Vehicle? GetVehicleById(int id)
    {
        using var db = CreateContext();
        var x = db.Vehicles.AsNoTracking().FirstOrDefault(v => v.Id == id);
        return x == null ? null : new Vehicle(x.Id, x.CustomerId, x.Plate, x.Brand, x.Model, x.Year, x.Mileage, x.FuelType, x.Transmission, x.EngineInfo, x.Vin, x.Color, x.IsSample);
    }

    public int SaveVehicle(Vehicle v)
    {
        using var db = CreateContext();
        var plate = v.Plate.Trim().ToUpperInvariant();

        if (db.Vehicles.Any(x => x.Plate == plate && x.Id != v.Id))
            throw new InvalidOperationException($"'{plate}' plakalı araç zaten sistemde kayıtlı.");

        if (!db.Customers.Any(c => c.Id == v.CustomerId))
            throw new InvalidOperationException("Seçilen müşteri kaydı bulunamadı.");

        if (v.Id == 0)
        {
            var entity = new VehicleEntity
            {
                CustomerId = v.CustomerId,
                Plate = plate,
                Brand = v.Brand.Trim(),
                Model = v.Model.Trim(),
                Year = v.Year,
                Mileage = v.Mileage,
                FuelType = v.FuelType.Trim(),
                Transmission = v.Transmission.Trim(),
                EngineInfo = v.EngineInfo.Trim(),
                Vin = v.Vin.Trim().ToUpperInvariant(),
                Color = v.Color.Trim(),
                IsSample = v.IsSample
            };
            db.Vehicles.Add(entity);
            db.SaveChanges();

            if (!v.IsSample)
            {
                AppendAudit(db, "Oluşturma", "Araç", entity.Id.ToString(), $"{entity.Plate} · {entity.Brand} {entity.Model}", null,
                    new { entity.Plate, entity.Brand, entity.Model, entity.Year, entity.Mileage, entity.CustomerId });
                db.SaveChanges();
            }
            return entity.Id;
        }

        var existing = db.Vehicles.FirstOrDefault(x => x.Id == v.Id)
            ?? throw new InvalidOperationException("Güncellenecek araç kaydı bulunamadı.");
        var oldSnap = new { existing.Plate, existing.Brand, existing.Model, existing.Year, existing.Mileage, existing.CustomerId, existing.Vin };

        existing.CustomerId = v.CustomerId;
        existing.Plate = plate;
        existing.Brand = v.Brand.Trim();
        existing.Model = v.Model.Trim();
        existing.Year = v.Year;
        existing.Mileage = v.Mileage;
        existing.FuelType = v.FuelType.Trim();
        existing.Transmission = v.Transmission.Trim();
        existing.EngineInfo = v.EngineInfo.Trim();
        existing.Vin = v.Vin.Trim().ToUpperInvariant();
        existing.Color = v.Color.Trim();

        AppendAudit(db, "Güncelleme", "Araç", existing.Id.ToString(), $"{existing.Plate} · {existing.Brand} {existing.Model}", oldSnap,
            new { existing.Plate, existing.Brand, existing.Model, existing.Year, existing.Mileage, existing.CustomerId, existing.Vin });
        db.SaveChanges();
        return existing.Id;
    }

    public void DeleteVehicle(int id)
    {
        using var db = CreateContext();
        if (db.Inspections.Any(i => i.VehicleId == id))
            throw new InvalidOperationException("Bu araca ait ekspertiz kayıtları bulunduğu için silme işlemi engellendi.");

        var entity = db.Vehicles.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        var oldSnap = new { entity.Plate, entity.Brand, entity.Model, entity.Year };
        db.Vehicles.Remove(entity);
        AppendAudit(db, "Silme", "Araç", id.ToString(), $"{entity.Plate} · {entity.Brand} {entity.Model}", oldSnap, null);
        db.SaveChanges();
    }

    // --- Inspections ---
    private static Inspection MapInspection(InspectionEntity x) =>
        new(x.Id, x.VehicleId, x.Date, x.Package, x.Status, x.Summary, x.Technician, x.CompletedAt, x.GeneralNote, x.IsSample, x.ReportNumber, x.VerificationHash, x.VerifiedAt);

    public List<Inspection> GetInspections()
    {
        using var db = CreateContext();
        return db.Inspections.AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Select(x => new Inspection(x.Id, x.VehicleId, x.Date, x.Package, x.Status, x.Summary, x.Technician, x.CompletedAt, x.GeneralNote, x.IsSample, x.ReportNumber, x.VerificationHash, x.VerifiedAt))
            .ToList();
    }

    public List<Inspection> GetInspectionsByVehicle(int vehicleId)
    {
        using var db = CreateContext();
        return db.Inspections.AsNoTracking()
            .Where(x => x.VehicleId == vehicleId)
            .OrderByDescending(x => x.Id)
            .Select(x => new Inspection(x.Id, x.VehicleId, x.Date, x.Package, x.Status, x.Summary, x.Technician, x.CompletedAt, x.GeneralNote, x.IsSample, x.ReportNumber, x.VerificationHash, x.VerifiedAt))
            .ToList();
    }

    public Inspection? GetInspectionById(int id)
    {
        using var db = CreateContext();
        var x = db.Inspections.AsNoTracking().FirstOrDefault(i => i.Id == id);
        return x == null ? null : MapInspection(x);
    }

    public Inspection? GetInspectionByReportNumber(string reportNumber)
    {
        if (string.IsNullOrWhiteSpace(reportNumber)) return null;
        var norm = reportNumber.Trim().ToUpperInvariant();
        using var db = CreateContext();
        var x = db.Inspections.AsNoTracking().FirstOrDefault(i => i.ReportNumber == norm);
        return x == null ? null : MapInspection(x);
    }

    public bool ReportNumberExists(string reportNumber, int excludeInspectionId = 0)
    {
        if (string.IsNullOrWhiteSpace(reportNumber)) return false;
        var norm = reportNumber.Trim().ToUpperInvariant();
        using var db = CreateContext();
        return db.Inspections.AsNoTracking().Any(i => i.ReportNumber == norm && i.Id != excludeInspectionId);
    }

    public InspectionDetail? GetInspectionDetail(int id)
    {
        var inspection = GetInspectionById(id);
        if (inspection == null) return null;
        var vehicle = GetVehicleById(inspection.VehicleId);
        if (vehicle == null) return null;
        var customer = GetCustomerById(vehicle.CustomerId);
        if (customer == null) return null;

        return new InspectionDetail(
            inspection,
            vehicle,
            customer,
            GetCheckItems(id),
            GetBodyParts(id),
            GetObdCodes(id),
            GetTireChecks(id),
            GetFindings(id),
            GetFindingPhotos(id));
    }

    public int CreateInspection(int vehicleId, string package, string technician, bool isSample = false)
    {
        using var db = CreateContext();
        var vehicle = db.Vehicles.AsNoTracking().FirstOrDefault(v => v.Id == vehicleId)
            ?? throw new InvalidOperationException("Seçilen araç bulunamadı.");

        var tech = string.IsNullOrWhiteSpace(technician) ? GetBusinessProfile().DefaultTechnician : technician.Trim();
        var inspection = new InspectionEntity
        {
            VehicleId = vehicleId,
            Date = DateTime.Now.ToString("O"),
            Package = package,
            Status = "İnceleniyor",
            Summary = "",
            Technician = tech,
            CompletedAt = "",
            GeneralNote = "",
            IsSample = isSample
        };

        foreach (var (section, name, unit) in InspectionCatalog.DefaultCheckTemplates(package))
        {
            inspection.CheckItems.Add(new CheckItemEntity
            {
                Section = section,
                Name = name,
                Status = "Kontrol Edilmedi",
                Measurement = "",
                Unit = unit,
                Note = ""
            });
        }

        foreach (var pos in InspectionCatalog.TirePositions)
        {
            inspection.TireChecks.Add(new TireCheckEntity
            {
                Position = pos,
                Status = "Kontrol Edilmedi"
            });
        }

        db.Inspections.Add(inspection);
        db.SaveChanges();

        if (!isSample)
        {
            AppendAudit(db, "Oluşturma", "Ekspertiz", inspection.Id.ToString(), $"{vehicle.Plate} · {package} Paket", null,
                new { vehicle.Plate, inspection.Package, inspection.Technician, inspection.Status });
            db.SaveChanges();
        }
        return inspection.Id;
    }

    public void UpdateInspectionMeta(int id, string package, string status, string technician, string generalNote)
    {
        using var db = CreateContext();
        var entity = db.Inspections.FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");
        var oldSnap = new { entity.Package, entity.Status, entity.Technician, entity.GeneralNote };

        entity.Package = package;
        entity.Status = status;
        entity.Technician = technician.Trim();
        entity.GeneralNote = generalNote.Trim();
        if (status == "Rapor Hazır" && string.IsNullOrWhiteSpace(entity.CompletedAt))
            entity.CompletedAt = DateTime.Now.ToString("O");

        AppendAudit(db, "Güncelleme", "Ekspertiz", id.ToString(), $"Ekspertiz #{id:D5}", oldSnap,
            new { entity.Package, entity.Status, entity.Technician, entity.GeneralNote });
        db.SaveChanges();
    }

    public void SaveInspectionSummary(int id, string summary, bool markReady)
    {
        using var db = CreateContext();
        var entity = db.Inspections.FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");
        var oldStatus = entity.Status;
        entity.Summary = summary.Trim();
        if (markReady)
        {
            entity.Status = "Rapor Hazır";
            entity.CompletedAt = DateTime.Now.ToString("O");
        }

        AppendAudit(db, "Güncelleme", "Ekspertiz", id.ToString(), $"Özet güncellendi (#{id:D5})",
            new { Status = oldStatus }, new { entity.Status, SummaryLength = entity.Summary.Length });
        db.SaveChanges();
    }

    public void FinalizeInspectionReport(int id, string reportNumber, string verificationHash, string summary)
    {
        using var db = CreateContext();
        var normNo = reportNumber.Trim().ToUpperInvariant();
        if (db.Inspections.Any(x => x.ReportNumber == normNo && x.Id != id))
            throw new InvalidOperationException($"'{normNo}' rapor numarası başka bir raporda kullanılıyor.");

        var entity = db.Inspections.FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");

        var oldSnap = new { entity.Status, entity.ReportNumber, entity.VerificationHash };
        entity.ReportNumber = normNo;
        entity.VerificationHash = verificationHash;
        entity.VerifiedAt = DateTime.UtcNow.ToString("O");
        entity.Summary = summary.Trim();
        entity.Status = "Rapor Hazır";
        entity.CompletedAt = DateTime.Now.ToString("O");

        AppendAudit(db, "Onay / Mühürleme", "Ekspertiz", id.ToString(), $"{normNo} tamamlandı ve QR mühürlendi", oldSnap,
            new { entity.Status, entity.ReportNumber, HashPrefix = verificationHash[..Math.Min(12, verificationHash.Length)] });
        db.SaveChanges();
    }

    public void DeleteInspection(int id)
    {
        using var db = CreateContext();
        var entity = db.Inspections.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        var oldSnap = new { entity.Id, entity.ReportNumber, entity.Package, entity.Status };
        db.Inspections.Remove(entity);
        AppendAudit(db, "Silme", "Ekspertiz", id.ToString(), string.IsNullOrWhiteSpace(entity.ReportNumber) ? $"Ekspertiz #{id:D5}" : entity.ReportNumber, oldSnap, null);
        db.SaveChanges();
    }

    // --- Technical Checks ---
    public List<CheckItem> GetCheckItems(int inspectionId)
    {
        using var db = CreateContext();
        return db.CheckItems.AsNoTracking()
            .Where(x => x.InspectionId == inspectionId)
            .OrderBy(x => x.Id)
            .Select(x => new CheckItem(x.Id, x.InspectionId, x.Section, x.Name, x.Status, x.Measurement, x.Unit, x.Note))
            .ToList();
    }

    public int AddCheckItem(CheckItem item)
    {
        using var db = CreateContext();
        var entity = new CheckItemEntity
        {
            InspectionId = item.InspectionId,
            Section = item.Section.Trim(),
            Name = item.Name.Trim(),
            Status = item.Status,
            Measurement = item.Measurement.Trim(),
            Unit = item.Unit.Trim(),
            Note = item.Note.Trim()
        };
        db.CheckItems.Add(entity);
        db.SaveChanges();
        return entity.Id;
    }

    public void SaveCheckItem(CheckItem item)
    {
        using var db = CreateContext();
        var entity = db.CheckItems.FirstOrDefault(x => x.Id == item.Id);
        if (entity == null) return;
        entity.Name = item.Name.Trim();
        entity.Status = item.Status;
        entity.Measurement = item.Measurement.Trim();
        entity.Unit = item.Unit.Trim();
        entity.Note = item.Note.Trim();
        db.SaveChanges();
    }

    public void DeleteCheckItem(int id)
    {
        using var db = CreateContext();
        var entity = db.CheckItems.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        db.CheckItems.Remove(entity);
        db.SaveChanges();
    }

    // --- Body & Paint ---
    public List<BodyPart> GetBodyParts(int inspectionId)
    {
        using var db = CreateContext();
        return db.BodyParts.AsNoTracking()
            .Where(x => x.InspectionId == inspectionId)
            .OrderBy(x => x.Id)
            .Select(x => new BodyPart(x.Id, x.InspectionId, x.Name, x.Status, x.Thickness, x.Note))
            .ToList();
    }

    public void SaveBodyPart(BodyPart p)
    {
        using var db = CreateContext();
        var name = p.Name.Trim();
        var existing = db.BodyParts.FirstOrDefault(x => x.InspectionId == p.InspectionId && x.Name == name);
        if (existing == null)
        {
            db.BodyParts.Add(new BodyPartEntity
            {
                InspectionId = p.InspectionId,
                Name = name,
                Status = p.Status,
                Thickness = p.Thickness.Trim(),
                Note = p.Note.Trim()
            });
        }
        else
        {
            existing.Status = p.Status;
            existing.Thickness = p.Thickness.Trim();
            existing.Note = p.Note.Trim();
        }
        db.SaveChanges();
    }

    // --- OBD ---
    public List<ObdCode> GetObdCodes(int inspectionId)
    {
        using var db = CreateContext();
        return db.ObdCodes.AsNoTracking()
            .Where(x => x.InspectionId == inspectionId)
            .OrderBy(x => x.Id)
            .Select(x => new ObdCode(x.Id, x.InspectionId, x.Code, x.SystemName, x.Description, x.Status, x.Note))
            .ToList();
    }

    public int SaveObdCode(ObdCode c)
    {
        using var db = CreateContext();
        var code = c.Code.Trim().ToUpperInvariant();
        if (c.Id == 0)
        {
            var entity = new ObdCodeEntity
            {
                InspectionId = c.InspectionId,
                Code = code,
                SystemName = c.SystemName.Trim(),
                Description = c.Description.Trim(),
                Status = c.Status,
                Note = c.Note.Trim()
            };
            db.ObdCodes.Add(entity);
            db.SaveChanges();
            return entity.Id;
        }

        var existing = db.ObdCodes.FirstOrDefault(x => x.Id == c.Id)
            ?? throw new InvalidOperationException("OBD kaydı bulunamadı.");
        existing.Code = code;
        existing.SystemName = c.SystemName.Trim();
        existing.Description = c.Description.Trim();
        existing.Status = c.Status;
        existing.Note = c.Note.Trim();
        db.SaveChanges();
        return existing.Id;
    }

    public void DeleteObdCode(int id)
    {
        using var db = CreateContext();
        var entity = db.ObdCodes.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        db.ObdCodes.Remove(entity);
        db.SaveChanges();
    }

    // --- Tires ---
    public List<TireCheck> GetTireChecks(int inspectionId)
    {
        using var db = CreateContext();
        var list = db.TireChecks.AsNoTracking()
            .Where(x => x.InspectionId == inspectionId)
            .OrderBy(x => x.Id)
            .ToList();

        if (list.Count == 0 && db.Inspections.Any(i => i.Id == inspectionId))
        {
            foreach (var pos in InspectionCatalog.TirePositions)
                db.TireChecks.Add(new TireCheckEntity { InspectionId = inspectionId, Position = pos, Status = "Kontrol Edilmedi" });
            db.SaveChanges();
            list = db.TireChecks.AsNoTracking().Where(x => x.InspectionId == inspectionId).OrderBy(x => x.Id).ToList();
        }

        return list.Select(x => new TireCheck(x.Id, x.InspectionId, x.Position, x.TreadDepthMm, x.PressurePsi, x.DotCode, x.Status, x.Note)).ToList();
    }

    public void SaveTireCheck(TireCheck t)
    {
        using var db = CreateContext();
        var existing = db.TireChecks.FirstOrDefault(x => x.InspectionId == t.InspectionId && x.Position == t.Position);
        if (existing == null)
        {
            db.TireChecks.Add(new TireCheckEntity
            {
                InspectionId = t.InspectionId,
                Position = t.Position,
                TreadDepthMm = t.TreadDepthMm.Trim(),
                PressurePsi = t.PressurePsi.Trim(),
                DotCode = t.DotCode.Trim(),
                Status = t.Status,
                Note = t.Note.Trim()
            });
        }
        else
        {
            existing.TreadDepthMm = t.TreadDepthMm.Trim();
            existing.PressurePsi = t.PressurePsi.Trim();
            existing.DotCode = t.DotCode.Trim();
            existing.Status = t.Status;
            existing.Note = t.Note.Trim();
        }
        db.SaveChanges();
    }

    // --- Findings & Photos ---
    public List<Finding> GetFindings(int inspectionId)
    {
        using var db = CreateContext();
        return db.Findings.AsNoTracking()
            .Where(x => x.InspectionId == inspectionId)
            .OrderByDescending(x => x.Id)
            .Select(x => new Finding(x.Id, x.InspectionId, x.Category, x.Severity, x.RelatedPart, x.Description, x.Recommendation, x.CreatedAt))
            .ToList();
    }

    public List<Finding> GetRecentCriticalFindings(int limit = 10)
    {
        using var db = CreateContext();
        return db.Findings.AsNoTracking()
            .Where(x => x.Severity == "Kritik" || x.Severity == "Dikkat")
            .OrderBy(x => x.Severity == "Kritik" ? 0 : 1)
            .ThenByDescending(x => x.Id)
            .Take(limit)
            .Select(x => new Finding(x.Id, x.InspectionId, x.Category, x.Severity, x.RelatedPart, x.Description, x.Recommendation, x.CreatedAt))
            .ToList();
    }

    public int SaveFinding(Finding f)
    {
        using var db = CreateContext();
        if (f.Id == 0)
        {
            var entity = new FindingEntity
            {
                InspectionId = f.InspectionId,
                Category = f.Category.Trim(),
                Severity = f.Severity,
                RelatedPart = f.RelatedPart.Trim(),
                Description = f.Description.Trim(),
                Recommendation = f.Recommendation.Trim(),
                CreatedAt = string.IsNullOrWhiteSpace(f.CreatedAt) ? DateTime.Now.ToString("O") : f.CreatedAt
            };
            db.Findings.Add(entity);
            db.SaveChanges();
            AppendAudit(db, "Oluşturma", "Bulgu", entity.Id.ToString(), $"[{entity.Severity}] {entity.RelatedPart}", null,
                new { entity.InspectionId, entity.Category, entity.Severity, entity.RelatedPart });
            db.SaveChanges();
            return entity.Id;
        }

        var existing = db.Findings.FirstOrDefault(x => x.Id == f.Id)
            ?? throw new InvalidOperationException("Bulgu kaydı bulunamadı.");
        var oldSnap = new { existing.Category, existing.Severity, existing.RelatedPart, existing.Description };
        existing.Category = f.Category.Trim();
        existing.Severity = f.Severity;
        existing.RelatedPart = f.RelatedPart.Trim();
        existing.Description = f.Description.Trim();
        existing.Recommendation = f.Recommendation.Trim();

        AppendAudit(db, "Güncelleme", "Bulgu", existing.Id.ToString(), $"[{existing.Severity}] {existing.RelatedPart}", oldSnap,
            new { existing.Category, existing.Severity, existing.RelatedPart, existing.Description });
        db.SaveChanges();
        return existing.Id;
    }

    public void DeleteFinding(int id)
    {
        using var db = CreateContext();
        var entity = db.Findings.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        var oldSnap = new { entity.Category, entity.Severity, entity.RelatedPart };
        db.Findings.Remove(entity);
        AppendAudit(db, "Silme", "Bulgu", id.ToString(), entity.RelatedPart, oldSnap, null);
        db.SaveChanges();
    }

    public List<FindingPhoto> GetFindingPhotos(int inspectionId)
    {
        using var db = CreateContext();
        return db.FindingPhotos.AsNoTracking()
            .Where(x => x.InspectionId == inspectionId)
            .OrderBy(x => x.Id)
            .Select(x => new FindingPhoto(x.Id, x.InspectionId, x.FindingId, x.FilePath, x.Caption, x.CreatedAt))
            .ToList();
    }

    public List<FindingPhoto> GetPhotosByFinding(int findingId)
    {
        using var db = CreateContext();
        return db.FindingPhotos.AsNoTracking()
            .Where(x => x.FindingId == findingId)
            .OrderBy(x => x.Id)
            .Select(x => new FindingPhoto(x.Id, x.InspectionId, x.FindingId, x.FilePath, x.Caption, x.CreatedAt))
            .ToList();
    }

    public int SaveFindingPhoto(FindingPhoto photo)
    {
        using var db = CreateContext();
        if (photo.Id == 0)
        {
            var entity = new FindingPhotoEntity
            {
                InspectionId = photo.InspectionId,
                FindingId = photo.FindingId,
                FilePath = photo.FilePath.Trim(),
                Caption = photo.Caption.Trim(),
                CreatedAt = string.IsNullOrWhiteSpace(photo.CreatedAt) ? DateTime.Now.ToString("O") : photo.CreatedAt
            };
            db.FindingPhotos.Add(entity);
            db.SaveChanges();
            AppendAudit(db, "Oluşturma", "Bulgu Fotoğrafı", entity.Id.ToString(), Path.GetFileName(entity.FilePath), null,
                new { entity.InspectionId, entity.FindingId, entity.Caption });
            db.SaveChanges();
            return entity.Id;
        }

        var existing = db.FindingPhotos.FirstOrDefault(x => x.Id == photo.Id)
            ?? throw new InvalidOperationException("Fotoğraf kaydı bulunamadı.");
        var oldSnap = new { existing.FilePath, existing.Caption };
        existing.FilePath = photo.FilePath.Trim();
        existing.Caption = photo.Caption.Trim();
        AppendAudit(db, "Güncelleme", "Bulgu Fotoğrafı", existing.Id.ToString(), Path.GetFileName(existing.FilePath), oldSnap,
            new { existing.FilePath, existing.Caption });
        db.SaveChanges();
        return existing.Id;
    }

    public void DeleteFindingPhoto(int id)
    {
        using var db = CreateContext();
        var entity = db.FindingPhotos.FirstOrDefault(x => x.Id == id);
        if (entity == null) return;
        var oldSnap = new { entity.InspectionId, entity.FindingId, entity.FilePath, entity.Caption };
        db.FindingPhotos.Remove(entity);
        AppendAudit(db, "Silme", "Bulgu Fotoğrafı", id.ToString(), Path.GetFileName(entity.FilePath), oldSnap, null);
        db.SaveChanges();
    }

    // --- Business Profile ---
    public BusinessProfile GetBusinessProfile()
    {
        using var db = CreateContext();
        var x = db.BusinessProfiles.AsNoTracking().OrderBy(p => p.Id).FirstOrDefault();
        if (x == null) return InspectionCatalog.DefaultBusinessProfile();

        var defBackupDir = InspectionCatalog.DefaultBusinessProfile().BackupDirectory;
        return new BusinessProfile(
            x.Id, x.BusinessName, x.OwnerName, x.Phone, x.Email, x.Address, x.Website,
            x.TaxOffice, x.TaxNumber, x.LogoPath, x.ReportTitle, x.ReportFooter, x.SignatureText,
            x.DefaultTechnician,
            string.IsNullOrWhiteSpace(x.BackupDirectory) ? defBackupDir : x.BackupDirectory,
            x.AutoBackupEnabled,
            x.AutoBackupIntervalMinutes <= 0 ? 30 : x.AutoBackupIntervalMinutes,
            x.LastBackupAt);
    }

    public void SaveBusinessProfile(BusinessProfile p)
    {
        using var db = CreateContext();
        var existing = db.BusinessProfiles.OrderBy(x => x.Id).FirstOrDefault();
        if (existing == null)
        {
            db.BusinessProfiles.Add(new BusinessProfileEntity
            {
                BusinessName = p.BusinessName.Trim(),
                OwnerName = p.OwnerName.Trim(),
                Phone = p.Phone.Trim(),
                Email = p.Email.Trim(),
                Address = p.Address.Trim(),
                Website = p.Website.Trim(),
                TaxOffice = p.TaxOffice.Trim(),
                TaxNumber = p.TaxNumber.Trim(),
                LogoPath = p.LogoPath.Trim(),
                ReportTitle = p.ReportTitle.Trim(),
                ReportFooter = p.ReportFooter.Trim(),
                SignatureText = p.SignatureText.Trim(),
                DefaultTechnician = p.DefaultTechnician.Trim(),
                BackupDirectory = p.BackupDirectory.Trim(),
                AutoBackupEnabled = p.AutoBackupEnabled,
                AutoBackupIntervalMinutes = Math.Max(5, p.AutoBackupIntervalMinutes),
                LastBackupAt = p.LastBackupAt
            });
        }
        else
        {
            var oldSnap = new { existing.BusinessName, existing.ReportTitle, existing.BackupDirectory, existing.AutoBackupEnabled, existing.AutoBackupIntervalMinutes };
            existing.BusinessName = p.BusinessName.Trim();
            existing.OwnerName = p.OwnerName.Trim();
            existing.Phone = p.Phone.Trim();
            existing.Email = p.Email.Trim();
            existing.Address = p.Address.Trim();
            existing.Website = p.Website.Trim();
            existing.TaxOffice = p.TaxOffice.Trim();
            existing.TaxNumber = p.TaxNumber.Trim();
            existing.LogoPath = p.LogoPath.Trim();
            existing.ReportTitle = p.ReportTitle.Trim();
            existing.ReportFooter = p.ReportFooter.Trim();
            existing.SignatureText = p.SignatureText.Trim();
            existing.DefaultTechnician = p.DefaultTechnician.Trim();
            existing.BackupDirectory = p.BackupDirectory.Trim();
            existing.AutoBackupEnabled = p.AutoBackupEnabled;
            existing.AutoBackupIntervalMinutes = Math.Max(5, p.AutoBackupIntervalMinutes);
            AppendAudit(db, "Güncelleme", "İşletme Ayarları", "1", existing.BusinessName, oldSnap,
                new { existing.BusinessName, existing.ReportTitle, existing.BackupDirectory, existing.AutoBackupEnabled, existing.AutoBackupIntervalMinutes });
        }
        db.SaveChanges();
    }

    public void UpdateLastBackupTimestamp(string isoTimestamp)
    {
        using var db = CreateContext();
        var existing = db.BusinessProfiles.OrderBy(x => x.Id).FirstOrDefault();
        if (existing == null) return;
        existing.LastBackupAt = isoTimestamp;
        db.SaveChanges();
    }

    // --- Sample Data Isolation ---
    public bool HasSampleData()
    {
        using var db = CreateContext();
        return db.Customers.AsNoTracking().Any(x => x.IsSample) || db.Inspections.AsNoTracking().Any(x => x.IsSample);
    }

    public void SeedSampleData()
    {
        if (HasSampleData()) return;

        var c1 = SaveCustomer(new Customer(0, "Mehmet Kaya", "0555 123 45 67", "mehmet.kaya@ornek.com", "İstanbul / Kadıköy", "Kurumsal filo müşterisi", IsSample: true));
        var c2 = SaveCustomer(new Customer(0, "Emre Demir", "0532 410 22 18", "emre.demir@ornek.com", "Ankara / Çankaya", "Alım öncesi kontrol", IsSample: true));
        var c3 = SaveCustomer(new Customer(0, "Burak Şahin", "0544 290 17 30", "burak.sahin@ornek.com", "Elazığ / Merkez", "", IsSample: true));
        var c4 = SaveCustomer(new Customer(0, "Can Yılmaz", "0506 885 43 21", "can.yilmaz@ornek.com", "İzmir / Bornova", "Tekrar gelen müşteri", IsSample: true));

        var v1 = SaveVehicle(new Vehicle(0, c1, "34 ACE 320", "BMW", "320i M Sport", 2021, 98450, "Benzin", "Otomatik", "2.0 TwinPower Turbo", "WBA8A110000012345", "Mineral Gri", IsSample: true));
        var v2 = SaveVehicle(new Vehicle(0, c2, "06 ACE 456", "Volkswagen", "Passat Business", 2020, 114200, "Dizel", "Otomatik", "1.6 TDI DSG", "WVWZZZ3CZLE012345", "Derin Siyah", IsSample: true));
        var v3 = SaveVehicle(new Vehicle(0, c3, "23 ACE 789", "Renault", "Megane Touch", 2022, 54800, "Benzin", "Otomatik", "1.3 TCe EDC", "VF1RFB00465432109", "Buz Beyaz", IsSample: true));
        var v4 = SaveVehicle(new Vehicle(0, c4, "35 ACE 200", "Mercedes-Benz", "C200 AMG", 2023, 31200, "Hibrit", "Otomatik", "1.5 EQ Boost", "W1K2050421F123456", "Lacivert", IsSample: true));

        var i1 = CreateInspection(v1, "Premium", "Ahmet Yılmaz", isSample: true);
        foreach (var item in GetCheckItems(i1))
        {
            if (item.Name.Contains("yağ seviyesi", StringComparison.OrdinalIgnoreCase))
                SaveCheckItem(item with { Status = "Normal", Measurement = "5.2", Unit = "L", Note = "Yağ seviyesi ve viskozitesi normal." });
            else if (item.Name.Contains("kaçağı", StringComparison.OrdinalIgnoreCase) && item.Section == "Motor")
                SaveCheckItem(item with { Status = "Dikkat", Note = "Külbütör kapak contasında hafif terleme gözlemlendi." });
            else if (item.Name.Contains("Ön fren", StringComparison.OrdinalIgnoreCase))
                SaveCheckItem(item with { Status = "Sorunlu", Measurement = "22.1", Unit = "mm", Note = "Ön fren disklerinde belirgin aşınma mevcut." });
            else if (item.Name.Contains("Akü", StringComparison.OrdinalIgnoreCase))
                SaveCheckItem(item with { Status = "Normal", Measurement = "12.6", Unit = "V", Note = "Şarj değerleri stabil." });
            else
                SaveCheckItem(item with { Status = "Normal", Note = "Standart değerler içerisinde." });
        }

        SaveBodyPart(new BodyPart(0, i1, "Sol Ön Çamurluk", "Lokal Boyalı", "185", "Çamurluk ağız bölgesinde lokal boya tespit edildi."));
        SaveBodyPart(new BodyPart(0, i1, "Sağ Ön Kapı", "Boyalı", "240", "Dış yüzey tam boyalı, sök-tak izi yok."));
        SaveBodyPart(new BodyPart(0, i1, "Kaput", "Orijinal", "118", "Fabrika değerlerinde."));

        SaveObdCode(new ObdCode(0, i1, "P0420", "Egzoz / Emisyon", "Katalizör sistemi verimliliği eşik değerin altında", "Aktif", "Egzoz ve oksijen sensörü kontrolü önerilir."));
        SaveObdCode(new ObdCode(0, i1, "P0301", "Motor / Ateşleme", "Silindir 1 ateşleme kesintisi kaydı", "Geçmiş", "Anlık arıza vermiyor, geçmiş hafızada kayıtlı."));

        SaveTireCheck(new TireCheck(0, i1, "Sol Ön", "5.2", "34", "2423", "Normal", "Eşit aşınma."));
        SaveTireCheck(new TireCheck(0, i1, "Sağ Ön", "5.1", "34", "2423", "Normal", "Eşit aşınma."));
        SaveTireCheck(new TireCheck(0, i1, "Sol Arka", "4.8", "33", "2223", "Normal", ""));
        SaveTireCheck(new TireCheck(0, i1, "Sağ Arka", "4.7", "33", "2223", "Normal", ""));

        SaveFinding(new Finding(0, i1, "Fren", "Kritik", "Ön Fren Diskleri ve Balatalar", "Ön fren disklerinde kalınlık sınırına yakın aşınma tespit edildi.", "Kısa vadede ön disk ve balata seti yenilenmelidir.", DateTime.Now.ToString("O")));
        SaveFinding(new Finding(0, i1, "Kaporta & Boya", "Dikkat", "Sol Ön Çamurluk / Sağ Ön Kapı", "Sol ön çamurlukta lokal boya (185 µm), sağ ön kapıda boya (240 µm) ölçüldü.", "Şasi ve direklerde işlem bulunmamaktadır.", DateTime.Now.ToString("O")));
        SaveFinding(new Finding(0, i1, "OBD Diagnostik", "Dikkat", "Katalizör / Emisyon (P0420)", "Aktif P0420 emisyon verimlilik kodu okundu.", "Yetkili serviste oksijen sensörü ve katalizör kontrolü önerilir.", DateTime.Now.ToString("O")));

        SaveInspectionSummary(i1, "34 ACE 320 plakalı BMW 320i M Sport aracı için Premium ekspertiz kontrolleri tamamlanmıştır. Motor genel çalışması normal olmakla birlikte külbütör bölgesinde hafif yağ terlemesi ve ön fren disklerinde öncelikli değişim gerektiren aşınma tespit edilmiştir. Kaporta ölçümlerinde sol ön çamurluk lokal boyalı (185 µm), sağ ön kapı boyalı (240 µm) olarak kaydedilmiştir. OBD taramasında P0420 aktif kodu görülmüştür. Nihai değerlendirme ekspertiz uzmanına aittir.", markReady: true);

        var i2 = CreateInspection(v2, "Full", "Ahmet Yılmaz", isSample: true);
        SaveFinding(new Finding(0, i2, "Süspansiyon", "Kritik", "Sol Ön Amortisör", "Sol ön amortisörde yağ sızıntısı ve sönümleme kaybı tespit edildi.", "Çift olarak ön amortisör değişimi önerilir.", DateTime.Now.ToString("O")));

        var i3 = CreateInspection(v3, "Standart", "Mehmet Usta", isSample: true);
        UpdateInspectionMeta(i3, "Standart", "Bekliyor", "Mehmet Usta", "Araç teslim alındı, sıraya eklendi.");

        var i4 = CreateInspection(v4, "Premium", "Ahmet Yılmaz", isSample: true);
        foreach (var item in GetCheckItems(i4))
            SaveCheckItem(item with { Status = "Normal", Note = "Fabrika standartlarında." });
        SaveBodyPart(new BodyPart(0, i4, "Kaput", "Orijinal", "112", "Orijinal"));
        foreach (var pos in InspectionCatalog.TirePositions)
            SaveTireCheck(new TireCheck(0, i4, pos, "6.0", "34", "1824", "Normal", ""));
        SaveInspectionSummary(i4, "35 ACE 200 plakalı Mercedes-Benz C200 AMG aracının tüm mekanik, elektronik ve kaporta kontrolleri fabrika standartlarına uygun gözlemlenmiştir. Nihai değerlendirme ekspertiz uzmanına aittir.", markReady: true);
    }

    public void ClearSampleData()
    {
        using var db = CreateContext();

        var sampleInspections = db.Inspections.Where(x => x.IsSample).ToList();
        if (sampleInspections.Count > 0)
        {
            db.Inspections.RemoveRange(sampleInspections);
            db.SaveChanges();
        }

        var usedVehicleIds = db.Inspections.Select(x => x.VehicleId).Distinct().ToHashSet();
        var sampleVehicles = db.Vehicles.Where(x => x.IsSample).ToList().Where(v => !usedVehicleIds.Contains(v.Id)).ToList();
        if (sampleVehicles.Count > 0)
        {
            db.Vehicles.RemoveRange(sampleVehicles);
            db.SaveChanges();
        }

        var usedCustomerIds = db.Vehicles.Select(x => x.CustomerId).Distinct().ToHashSet();
        var sampleCustomers = db.Customers.Where(x => x.IsSample).ToList().Where(c => !usedCustomerIds.Contains(c.Id)).ToList();
        if (sampleCustomers.Count > 0)
        {
            db.Customers.RemoveRange(sampleCustomers);
            db.SaveChanges();
        }
    }

    public void Dispose() { }
}
