using System.Data;
using AutoCheckExpert.Domain;
using Microsoft.EntityFrameworkCore;

namespace AutoCheckExpert.Data;

/// <summary>
/// İlk açılışta veritabanını otomatik hazırlayan ve mevcut SQLite verilerini kaybetmeden
/// yeni EF Core şemasına yükselten başlatıcı/migrasyon yöneticisi.
/// </summary>
public static class DatabaseInitializer
{
    public static void Initialize(DatabaseOptions options)
    {
        try
        {
            using var context = new AutoCheckDbContext(options);

            if (options.Provider == DatabaseProviderType.Sqlite)
            {
                context.Database.EnsureCreated();
                UpgradeLegacySqliteSchema(context);
            }
            else
            {
                context.Database.EnsureCreated();
            }

            EnsureDefaultBusinessProfile(context);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Veritabanı hazırlanamadı ({options.DisplaySummary}). Bağlantı ayarlarını kontrol edin.\nDetay: {ex.Message}",
                ex);
        }
    }

    public static (bool Success, string Message) TestConnection(DatabaseOptions options)
    {
        try
        {
            using var context = new AutoCheckDbContext(options);
            var canConnect = context.Database.CanConnect();
            return canConnect
                ? (true, $"{options.DisplaySummary} bağlantısı başarılı.")
                : (false, $"{options.DisplaySummary} bağlantısı kurulamadı.");
        }
        catch (Exception ex)
        {
            return (false, $"{options.DisplaySummary} bağlantı hatası: {ex.Message}");
        }
    }

    private static void UpgradeLegacySqliteSchema(AutoCheckDbContext context)
    {
        var conn = context.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            conn.Open();

        ExecuteSql(conn, "PRAGMA foreign_keys = ON;");

        foreach (var createSql in new[]
        {
            """
            CREATE TABLE IF NOT EXISTS ObdCodes(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InspectionId INTEGER NOT NULL REFERENCES Inspections(Id) ON DELETE CASCADE,
                Code TEXT NOT NULL,
                SystemName TEXT NOT NULL DEFAULT 'Motor / ECU',
                Description TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Aktif',
                Note TEXT NOT NULL DEFAULT ''
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS TireChecks(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InspectionId INTEGER NOT NULL REFERENCES Inspections(Id) ON DELETE CASCADE,
                Position TEXT NOT NULL,
                TreadDepthMm TEXT NOT NULL DEFAULT '',
                PressurePsi TEXT NOT NULL DEFAULT '',
                DotCode TEXT NOT NULL DEFAULT '',
                Status TEXT NOT NULL DEFAULT 'Kontrol Edilmedi',
                Note TEXT NOT NULL DEFAULT ''
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS Findings(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InspectionId INTEGER NOT NULL REFERENCES Inspections(Id) ON DELETE CASCADE,
                Category TEXT NOT NULL,
                Severity TEXT NOT NULL,
                RelatedPart TEXT NOT NULL,
                Description TEXT NOT NULL,
                Recommendation TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS FindingPhotos(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InspectionId INTEGER NOT NULL REFERENCES Inspections(Id),
                FindingId INTEGER NOT NULL REFERENCES Findings(Id) ON DELETE CASCADE,
                FilePath TEXT NOT NULL,
                Caption TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS AuditLogs(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TimestampUtc TEXT NOT NULL,
                UserName TEXT NOT NULL,
                UserRole TEXT NOT NULL DEFAULT '',
                ActionType TEXT NOT NULL,
                EntityType TEXT NOT NULL,
                EntityId TEXT NOT NULL DEFAULT '',
                EntitySummary TEXT NOT NULL DEFAULT '',
                OldValuesJson TEXT NOT NULL DEFAULT '',
                NewValuesJson TEXT NOT NULL DEFAULT ''
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS BusinessProfiles(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BusinessName TEXT NOT NULL,
                OwnerName TEXT NOT NULL DEFAULT '',
                Phone TEXT NOT NULL DEFAULT '',
                Email TEXT NOT NULL DEFAULT '',
                Address TEXT NOT NULL DEFAULT '',
                Website TEXT NOT NULL DEFAULT '',
                TaxOffice TEXT NOT NULL DEFAULT '',
                TaxNumber TEXT NOT NULL DEFAULT '',
                LogoPath TEXT NOT NULL DEFAULT '',
                ReportTitle TEXT NOT NULL DEFAULT '',
                ReportFooter TEXT NOT NULL DEFAULT '',
                SignatureText TEXT NOT NULL DEFAULT '',
                DefaultTechnician TEXT NOT NULL DEFAULT '',
                BackupDirectory TEXT NOT NULL DEFAULT '',
                AutoBackupEnabled INTEGER NOT NULL DEFAULT 1,
                AutoBackupIntervalMinutes INTEGER NOT NULL DEFAULT 30,
                LastBackupAt TEXT NOT NULL DEFAULT ''
            );
            """
        })
        {
            ExecuteSql(conn, createSql);
        }

        // Eski şemadan gelen tablolara eksik sütunları veri kaybı olmadan ekle
        EnsureColumn(conn, "Customers", "Address", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Customers", "Note", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Customers", "IsSample", "INTEGER NOT NULL DEFAULT 0");

        EnsureColumn(conn, "Vehicles", "FuelType", "TEXT NOT NULL DEFAULT 'Benzin'");
        EnsureColumn(conn, "Vehicles", "Transmission", "TEXT NOT NULL DEFAULT 'Otomatik'");
        EnsureColumn(conn, "Vehicles", "EngineInfo", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Vehicles", "Vin", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Vehicles", "Color", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Vehicles", "IsSample", "INTEGER NOT NULL DEFAULT 0");

        EnsureColumn(conn, "Inspections", "Technician", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Inspections", "CompletedAt", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Inspections", "GeneralNote", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Inspections", "IsSample", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(conn, "Inspections", "ReportNumber", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Inspections", "VerificationHash", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "Inspections", "VerifiedAt", "TEXT NOT NULL DEFAULT ''");

        EnsureColumn(conn, "BusinessProfiles", "BackupDirectory", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(conn, "BusinessProfiles", "AutoBackupEnabled", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumn(conn, "BusinessProfiles", "AutoBackupIntervalMinutes", "INTEGER NOT NULL DEFAULT 30");
        EnsureColumn(conn, "BusinessProfiles", "LastBackupAt", "TEXT NOT NULL DEFAULT ''");

        ExecuteSql(conn, "CREATE UNIQUE INDEX IF NOT EXISTS IX_BodyParts_Inspection_Name ON BodyParts(InspectionId, Name);");
        ExecuteSql(conn, "CREATE UNIQUE INDEX IF NOT EXISTS IX_TireChecks_Inspection_Position ON TireChecks(InspectionId, Position);");
        ExecuteSql(conn, "CREATE UNIQUE INDEX IF NOT EXISTS IX_Inspections_ReportNumber_NonEmpty ON Inspections(ReportNumber) WHERE ReportNumber <> '';");
        ExecuteSql(conn, "CREATE INDEX IF NOT EXISTS IX_AuditLogs_TimestampUtc ON AuditLogs(TimestampUtc);");
    }

    private static void EnsureColumn(IDbConnection conn, string table, string column, string definition)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({table});";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                return;
        }
        reader.Close();
        ExecuteSql(conn, $"ALTER TABLE {table} ADD COLUMN {column} {definition};");
    }

    private static void ExecuteSql(IDbConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static void EnsureDefaultBusinessProfile(AutoCheckDbContext context)
    {
        if (context.BusinessProfiles.Any()) return;

        var d = InspectionCatalog.DefaultBusinessProfile();
        context.BusinessProfiles.Add(new BusinessProfileEntity
        {
            BusinessName = d.BusinessName,
            OwnerName = d.OwnerName,
            Phone = d.Phone,
            Email = d.Email,
            Address = d.Address,
            Website = d.Website,
            TaxOffice = d.TaxOffice,
            TaxNumber = d.TaxNumber,
            LogoPath = d.LogoPath,
            ReportTitle = d.ReportTitle,
            ReportFooter = d.ReportFooter,
            SignatureText = d.SignatureText,
            DefaultTechnician = d.DefaultTechnician,
            BackupDirectory = d.BackupDirectory,
            AutoBackupEnabled = d.AutoBackupEnabled,
            AutoBackupIntervalMinutes = d.AutoBackupIntervalMinutes,
            LastBackupAt = d.LastBackupAt
        });
        context.SaveChanges();
    }
}
