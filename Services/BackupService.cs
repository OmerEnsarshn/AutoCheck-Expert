using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;
using Microsoft.Data.Sqlite;

namespace AutoCheckExpert.Services;

/// <summary>
/// SQLite Online Backup API ile uygulama açıkken güvenli canlı yedekleme ve
/// geri yükleme öncesi otomatik güvenlik yedekli geri yükleme servisi.
/// </summary>
public sealed class BackupService
{
    private readonly IAutoCheckRepository repository;
    private readonly object syncRoot = new();

    public BackupService(IAutoCheckRepository repository)
    {
        this.repository = repository;
    }

    public string GetBackupDirectory()
    {
        var profile = repository.GetBusinessProfile();
        var dir = string.IsNullOrWhiteSpace(profile.BackupDirectory)
            ? InspectionCatalog.DefaultBusinessProfile().BackupDirectory
            : profile.BackupDirectory;
        Directory.CreateDirectory(dir);
        return dir;
    }

    public BackupFileInfo CreateBackup(bool isAutomatic = false, string? customPrefix = null)
    {
        lock (syncRoot)
        {
            if (repository.Options.Provider != DatabaseProviderType.Sqlite)
                throw new NotSupportedException("Otomatik dosya yedekleme şu anda yalnızca SQLite sağlayıcısı için desteklenmektedir. SQL Server yedeklemesi SQL Server Management / BACKUP DATABASE üzerinden yönetilmelidir.");

            var sourcePath = repository.Options.ResolvedSqlitePath;
            if (!File.Exists(sourcePath))
                throw new FileNotFoundException("Aktif veritabanı dosyası bulunamadı.", sourcePath);

            var backupDir = GetBackupDirectory();
            var prefix = customPrefix ?? (isAutomatic ? "auto_backup" : "manual_backup");
            var fileName = $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}.db";
            var destPath = Path.Combine(backupDir, fileName);

            // SQLite Online Backup API: uygulama açıkken kilitlenme veya bozulma olmadan tutarlı anlık görüntü alır
            using (var source = new SqliteConnection($"Data Source={sourcePath};Mode=ReadOnly"))
            using (var destination = new SqliteConnection($"Data Source={destPath}"))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }

            SqliteConnection.ClearAllPools();

            var fi = new FileInfo(destPath);
            var nowIso = DateTime.Now.ToString("O");
            repository.UpdateLastBackupTimestamp(nowIso);
            repository.AddAuditLog(
                isAutomatic ? "Otomatik Yedekleme" : "Manuel Yedekleme",
                "Veritabanı",
                fileName,
                $"Veritabanı yedeği alındı ({fi.Length / 1024.0:N1} KB)",
                null,
                new { FileName = fileName, Directory = backupDir, SizeBytes = fi.Length });

            PruneOldBackups(backupDir, maxKeep: 30);

            return new BackupFileInfo(fi.Name, fi.FullName, fi.CreationTime, fi.Length, fileName.StartsWith("pre_restore_", StringComparison.OrdinalIgnoreCase));
        }
    }

    public List<BackupFileInfo> ListBackups()
    {
        var dir = GetBackupDirectory();
        if (!Directory.Exists(dir)) return [];

        return Directory.GetFiles(dir, "*.db")
            .Select(p => new FileInfo(p))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => new BackupFileInfo(
                f.Name,
                f.FullName,
                f.LastWriteTime,
                f.Length,
                f.Name.StartsWith("pre_restore_", StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public BackupFileInfo RestoreFromBackup(string backupFilePath)
    {
        lock (syncRoot)
        {
            if (repository.Options.Provider != DatabaseProviderType.Sqlite)
                throw new NotSupportedException("Dosyadan geri yükleme yalnızca SQLite sağlayıcısı için desteklenmektedir.");

            if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
                throw new FileNotFoundException("Geri yüklenecek yedek dosyası bulunamadı.", backupFilePath);

            // 1. Seçilen yedek dosyasının geçerli bir AutoCheck SQLite veritabanı olduğunu doğrula
            ValidateBackupDatabase(backupFilePath);

            // 2. Geri yüklemeden önce mevcut veritabanının güvenlik yedeğini al!
            var safetyBackup = CreateBackup(isAutomatic: false, customPrefix: "pre_restore");

            // 3. Bağlantı havuzlarını temizleyip yedekten aktif veritabanına güvenli kopyalama yap
            var targetPath = repository.Options.ResolvedSqlitePath;
            SqliteConnection.ClearAllPools();

            using (var source = new SqliteConnection($"Data Source={backupFilePath};Mode=ReadOnly"))
            using (var destination = new SqliteConnection($"Data Source={targetPath}"))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }

            SqliteConnection.ClearAllPools();

            // 4. Eski sürümden alınan bir yedekse şemayı veri kaybı olmadan güncel hâle getir
            DatabaseInitializer.Initialize(repository.Options);

            repository.AddAuditLog(
                "Geri Yükleme",
                "Veritabanı",
                Path.GetFileName(backupFilePath),
                $"Veritabanı '{Path.GetFileName(backupFilePath)}' yedeğinden geri yüklendi. Güvenlik yedeği: {safetyBackup.FileName}",
                new { PreRestoreBackup = safetyBackup.FileName },
                new { RestoredFrom = Path.GetFileName(backupFilePath) });

            return safetyBackup;
        }
    }

    private static void ValidateBackupDatabase(string path)
    {
        try
        {
            using var conn = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Customers','Vehicles','Inspections');";
            var count = Convert.ToInt32(cmd.ExecuteScalar());
            if (count < 3)
                throw new InvalidOperationException("Seçilen dosya geçerli bir AutoCheck Expert veritabanı yedeği değil.");
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("Yedek dosyası okunamadı veya bozuk: " + ex.Message, ex);
        }
    }

    private static void PruneOldBackups(string dir, int maxKeep)
    {
        try
        {
            var oldAuto = Directory.GetFiles(dir, "auto_backup_*.db")
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(maxKeep)
                .ToList();

            foreach (var f in oldAuto)
                f.Delete();
        }
        catch { }
    }
}
