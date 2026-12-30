using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AutoCheckExpert;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
            return RunSelfTest();

        ApplicationConfiguration.Initialize();
        AppTheme.InitializeDevExpressTheme();

        try
        {
            var dbOptions = DatabaseOptions.Load();
            using IAutoCheckRepository repository = new EfAutoCheckRepository(dbOptions);
            var photoStorage = new PhotoStorageService();
            var qualityService = new QualityCheckService();
            var verificationService = new ReportVerificationService(repository);
            var backupService = new BackupService(repository);

            var customerService = new CustomerService(repository);
            var vehicleService = new VehicleService(repository);
            var inspectionService = new InspectionService(repository, photoStorage, qualityService, verificationService);
            IReportSummaryService summaryService = new ReportSummaryService();

            Application.Run(new MainForm(repository, customerService, vehicleService, inspectionService, summaryService, backupService));
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "AutoCheck Expert", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static int RunSelfTest()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"autocheck_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var tempDb = Path.Combine(tempDir, "main.db");
        var legacyDb = Path.Combine(tempDir, "legacy.db");
        var photoRoot = Path.Combine(tempDir, "photos");
        var backupRoot = Path.Combine(tempDir, "backups");
        var sampleImg1 = Path.Combine(tempDir, "sample1.png");
        var sampleImg2 = Path.Combine(tempDir, "sample2.png");

        try
        {
            // Test için iki gerçek PNG görüntüsü üret
            using (var b1 = new Bitmap(160, 100))
            using (var g1 = Graphics.FromImage(b1))
            {
                g1.Clear(Color.SteelBlue);
                b1.Save(sampleImg1, System.Drawing.Imaging.ImageFormat.Png);
            }
            using (var b2 = new Bitmap(160, 100))
            using (var g2 = Graphics.FromImage(b2))
            {
                g2.Clear(Color.DarkOrange);
                b2.Save(sampleImg2, System.Drawing.Imaging.ImageFormat.Png);
            }

            // 1. Yeni EF Core SQLite + Tüm Mevcut Modüllerin Uçtan Uca Testi
            using (var repo = new EfAutoCheckRepository(DatabaseOptions.Load(tempDb)))
            {
                var photoStorage = new PhotoStorageService(photoRoot);
                var qualityService = new QualityCheckService();
                var verificationService = new ReportVerificationService(repo);
                var backupService = new BackupService(repo);

                var customerService = new CustomerService(repo);
                var vehicleService = new VehicleService(repo);
                var inspectionService = new InspectionService(repo, photoStorage, qualityService, verificationService);
                var summaryService = new ReportSummaryService();

                var profile = inspectionService.GetBusinessProfile();
                inspectionService.SaveBusinessProfile(profile with { BackupDirectory = backupRoot });

                var cid = customerService.Save(new Customer(0, "Gerçek Müşteri", "0555 222 33 44", "gercek@autocheck.local", "Elazığ", "Aktif"));
                var vid = vehicleService.Save(new Vehicle(0, cid, "23 EFC 001", "Honda", "Civic", 2022, 38500, "Benzin", "Otomatik", "1.5 VTEC", "JHMFC1650NX012345", "Gri"));
                var iid = inspectionService.StartInspection(vid, "Premium", "Ahmet Yılmaz");

                // 1a. Eksik kontroller varken kalite kontrolü başarısız olmalı ve rapor mühürleme engellenmeli
                var qcBefore = inspectionService.RunQualityCheck(iid);
                if (qcBefore.Passed || qcBefore.BlockingCount == 0)
                    throw new Exception("Eksik ekspertizde kalite kontrolü başarısız olmalıydı.");

                var incompleteSummary = summaryService.BuildDeterministicSummary(inspectionService.GetDetail(iid)!);
                if (incompleteSummary.Contains("olumsuz bir bulgu bulunmamaktadır", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Eksik kontroller varken araç kusursuzmuş gibi özet üretilmemeli.");

                bool blockedSeal = false;
                try { inspectionService.CompleteAndSealReport(iid, "Erken özet"); } catch { blockedSeal = true; }
                if (!blockedSeal)
                    throw new Exception("Kalite kontrolü geçmeden rapor mühürleme engellenmedi.");

                // 1b. Hiç bulgu eklemeden, tüm zorunlu kontroller tamamlandığında ekspertiz tamamlanabilmeli
                var cleanInspectionId = inspectionService.StartInspection(vid, "Full", "Ahmet Yılmaz");
                var cleanDetail0 = inspectionService.GetDetail(cleanInspectionId)!;
                foreach (var item in cleanDetail0.CheckItems)
                    inspectionService.SaveCheckItem(item with { Status = "Normal", Note = "Normal" });
                inspectionService.SaveBodyPart(new BodyPart(0, cleanInspectionId, "Kaput", "Orijinal", "115", "Orijinal"));
                foreach (var pos in InspectionCatalog.TirePositions)
                    inspectionService.SaveTireCheck(new TireCheck(0, cleanInspectionId, pos, "6.0", "34", "2024", "Normal", ""));

                var qcClean = inspectionService.RunQualityCheck(cleanInspectionId);
                if (!qcClean.Passed)
                    throw new Exception($"Hiç bulgu olmadan tüm zorunlu kontroller tamamlanınca kalite kontrol geçmeliydi: {string.Join("; ", qcClean.Issues.Select(x => x.Message))}");

                var cleanDetail = inspectionService.GetDetail(cleanInspectionId)!;
                var cleanSummary = summaryService.BuildDeterministicSummary(cleanDetail);
                if (!cleanSummary.Contains("Yapılan kontroller kapsamında kayıt altına alınmış olumsuz bir bulgu bulunmamaktadır.", StringComparison.Ordinal))
                    throw new Exception("Bulgu yokken ve tüm kontroller tamken özet beklenen ifadeyi içermiyor.");

                var cleanReportNo = inspectionService.CompleteAndSealReport(cleanInspectionId, cleanSummary);
                if (string.IsNullOrWhiteSpace(cleanReportNo))
                    throw new Exception("Bulgusuz tamamlanan ekspertize rapor numarası üretilemedi.");

                // 1c. Kritik bulgu + fotoğraflı bulgu CRUD testi
                var detail0 = inspectionService.GetDetail(iid)!;
                foreach (var item in detail0.CheckItems)
                    inspectionService.SaveCheckItem(item with { Status = "Normal", Note = "Kontrol edildi." });
                inspectionService.SaveBodyPart(new BodyPart(0, iid, "Kaput", "Orijinal", "112", "Temiz"));
                inspectionService.SaveObdCode(new ObdCode(0, iid, "P0420", "Egzoz", "Katalizör verimlilik uyarısı", "Aktif", "Kontrol önerilir"));
                foreach (var pos in InspectionCatalog.TirePositions)
                    inspectionService.SaveTireCheck(new TireCheck(0, iid, pos, "5.4", "34", "2423", "Normal", ""));

                var fid = inspectionService.SaveFinding(new Finding(0, iid, "Fren", "Kritik", "Ön Fren Diski", "Ön fren disklerinde belirgin aşınma tespit edildi.", "Değişim önerilir", ""));

                var photoId = inspectionService.AddFindingPhoto(iid, fid, sampleImg1, "Ön disk yakın çekim");
                var photos = inspectionService.GetPhotosByFinding(fid);
                if (photos.Count != 1 || !File.Exists(photos[0].FilePath))
                    throw new Exception("Bulgu fotoğrafı kaydedilemedi.");

                inspectionService.UpdateFindingPhotoCaption(photos[0], "Güncellenmiş disk açıklaması");
                inspectionService.ReplaceFindingPhoto(photos[0], sampleImg2);
                var replaced = inspectionService.GetPhotosByFinding(fid)[0];
                if (!File.Exists(replaced.FilePath) || replaced.Caption != "Güncellenmiş disk açıklaması")
                    throw new Exception("Bulgu fotoğrafı değiştirme/güncelleme başarısız.");

                // 1d. Kalite Kontrol + QR Mühürleme + PDF
                var qcAfter = inspectionService.RunQualityCheck(iid);
                if (!qcAfter.Passed)
                    throw new Exception($"Tüm alanlar dolu olmasına rağmen kalite kontrolü geçemedi: {string.Join("; ", qcAfter.Issues.Select(x => x.Message))}");

                var detailBeforeSeal = inspectionService.GetDetail(iid)!;
                var summary = summaryService.BuildDeterministicSummary(detailBeforeSeal);
                var reportNo = inspectionService.CompleteAndSealReport(iid, summary);
                if (string.IsNullOrWhiteSpace(reportNo))
                    throw new Exception("Benzersiz rapor numarası üretilemedi.");

                var sealedDetail = inspectionService.GetDetail(iid)!;
                var qrPayload = inspectionService.BuildQrPayload(sealedDetail);

                var pdfPath = Path.Combine(tempDir, "report.pdf");
                using (var report = new AutoCheckExpert.Reports.InspectionXtraReport(sealedDetail, inspectionService.GetBusinessProfile(), qrPayload))
                {
                    report.ExportToPdf(pdfPath);
                    var fi = new FileInfo(pdfPath);
                    if (!fi.Exists || fi.Length < 8000)
                        throw new Exception("QR ve fotoğraflı DevExpress PDF çıktısı beklenen boyutta üretilemedi.");
                }

                // 1e. Çevrimdışı Rapor Bütünlük Doğrulama + Tamper Yakalama Testi
                var verifyOk = inspectionService.VerifyReport(qrPayload);
                if (verifyOk.Status != VerificationStatus.Valid)
                    throw new Exception($"Mühürlü rapor geçerli doğrulanmalıydı, gelen: {verifyOk.Status}");

                var firstItem = sealedDetail.CheckItems[0];
                inspectionService.SaveCheckItem(firstItem with { Note = "SONRADAN DEĞİŞTİRİLDİ" });
                var verifyTampered = inspectionService.VerifyReport(reportNo);
                if (verifyTampered.Status != VerificationStatus.Tampered)
                    throw new Exception($"Rapor verisi değiştirildikten sonra Tampered tespit edilmeliydi, gelen: {verifyTampered.Status}");

                // 1f. Canlı Yedekleme + Pre-Restore Güvenli Geri Yükleme Testi
                var backupInfo = backupService.CreateBackup(isAutomatic: false);
                if (!File.Exists(backupInfo.FullPath))
                    throw new Exception("Canlı SQLite yedek dosyası oluşturulamadı.");

                customerService.Save(new Customer(0, "Yedek Sonrası Müşteri", "0500 111 22 33", ""));
                if (customerService.GetAll().Count != 2)
                    throw new Exception("Yedek sonrası müşteri eklenemedi.");

                var preRestoreBackup = backupService.RestoreFromBackup(backupInfo.FullPath);
                if (!File.Exists(preRestoreBackup.FullPath) || !preRestoreBackup.IsPreRestoreBackup)
                    throw new Exception("Geri yükleme öncesi güvenlik yedeği (pre_restore) alınmadı.");

                if (customerService.GetAll().Count != 1)
                    throw new Exception("Yedekten geri yükleme sonrası eski veri durumu geri gelmedi.");

                // 1g. Audit Log & Fotoğraf temizliği
                var auditLogs = inspectionService.GetAuditLogs();
                if (!auditLogs.Any(a => a.ActionType == "Geri Yükleme") || !auditLogs.Any(a => a.ActionType == "Onay / Mühürleme"))
                    throw new Exception("İşlem geçmişi (Audit Log) beklenen kayıtları içermiyor.");

                var photoToDelete = inspectionService.GetPhotosByFinding(fid)[0];
                inspectionService.DeleteFindingPhoto(photoToDelete);
                if (File.Exists(photoToDelete.FilePath))
                    throw new Exception("Silinen fotoğraf dosyası diskten temizlenmedi.");

                // 1h. MainForm tüm mevcut ekranların hatasız açılma doğrulaması
                using (var form = new MainForm(repo, customerService, vehicleService, inspectionService, summaryService, backupService))
                {
                    form.ShowDashboard();
                    form.ShowCustomers();
                    form.ShowVehicles();
                    form.ShowInspections();
                    form.OpenInspection(iid);
                    form.ShowReportPreview();
                    form.ShowReportVerification();
                    form.ShowAuditLog();
                    form.ShowBusinessSettings();
                }
            }

            // 2. Eski şemadan (veri kayıpsız) EF Core yükseltme testi
            using (var conn = new SqliteConnection($"Data Source={legacyDb}"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE Customers(Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Phone TEXT NOT NULL, Email TEXT NOT NULL);
                    CREATE TABLE Vehicles(Id INTEGER PRIMARY KEY, CustomerId INTEGER NOT NULL REFERENCES Customers(Id), Plate TEXT NOT NULL UNIQUE, Brand TEXT NOT NULL, Model TEXT NOT NULL, Year INTEGER NOT NULL, Mileage INTEGER NOT NULL);
                    CREATE TABLE Inspections(Id INTEGER PRIMARY KEY, VehicleId INTEGER NOT NULL REFERENCES Vehicles(Id), Date TEXT NOT NULL, Package TEXT NOT NULL, Status TEXT NOT NULL, Summary TEXT NOT NULL DEFAULT '');
                    CREATE TABLE CheckItems(Id INTEGER PRIMARY KEY, InspectionId INTEGER NOT NULL REFERENCES Inspections(Id) ON DELETE CASCADE, Section TEXT NOT NULL, Name TEXT NOT NULL, Status TEXT NOT NULL, Measurement TEXT NOT NULL, Unit TEXT NOT NULL, Note TEXT NOT NULL);
                    CREATE TABLE BodyParts(Id INTEGER PRIMARY KEY, InspectionId INTEGER NOT NULL REFERENCES Inspections(Id) ON DELETE CASCADE, Name TEXT NOT NULL, Status TEXT NOT NULL, Thickness TEXT NOT NULL, Note TEXT NOT NULL);
                    INSERT INTO Customers(Id, Name, Phone, Email) VALUES(1, 'Eski Müşteri', '0532 000 11 22', 'eski@ornek.com');
                    INSERT INTO Vehicles(Id, CustomerId, Plate, Brand, Model, Year, Mileage) VALUES(1, 1, '34 ESK 100', 'Ford', 'Focus', 2019, 88000);
                    INSERT INTO Inspections(Id, VehicleId, Date, Package, Status, Summary) VALUES(1, 1, '2026-01-10T10:00:00', 'Full', 'İnceleniyor', 'Eski özet');
                """;
                cmd.ExecuteNonQuery();
            }

            using (var migratedRepo = new EfAutoCheckRepository(DatabaseOptions.Load(legacyDb)))
            {
                var oldCustomer = migratedRepo.GetCustomerById(1);
                var oldVehicle = migratedRepo.GetVehicleById(1);
                var oldInspection = migratedRepo.GetInspectionDetail(1);
                if (oldCustomer?.Name != "Eski Müşteri" || oldVehicle?.Plate != "34 ESK 100" || oldInspection == null)
                    throw new Exception("Eski SQLite veritabanından veri kayıpsız yükseltme başarısız.");
            }

            // 3. SQL Server sağlayıcı yapılandırma testi
            var sqlOptions = new DatabaseOptions
            {
                Provider = DatabaseProviderType.SqlServer,
                SqlServerConnectionString = "Server=(localdb)\\MSSQLLocalDB;Database=AutoCheckExpertDb;Trusted_Connection=True;TrustServerCertificate=True;"
            };
            using (var sqlCtx = new AutoCheckDbContext(sqlOptions))
            {
                if (!sqlCtx.Database.IsSqlServer())
                    throw new Exception("SQL Server sağlayıcı yapılandırması doğrulanamadı.");
            }

            // 4. SplitContainerControl sol/sağ oran doğrulama testi
            using (var split = new DevExpress.XtraEditors.SplitContainerControl())
            {
                AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 330, minLeftWidth: 520, minRightWidth: 280, maxRightWidth: 380, maxRightRatio: 0.30);
                split.Size = new Size(1160, 700);
                int expectedLeft1160 = split.Width - split.SplitterPosition;
                if (split.FixedPanel != DevExpress.XtraEditors.SplitFixedPanel.Panel2 || split.SplitterPosition > 350 || expectedLeft1160 < 800)
                    throw new Exception($"1160px genişlikte SplitContainerControl oranları hatalı: Left={expectedLeft1160}, Right={split.SplitterPosition}");

                split.Size = new Size(880, 620);
                int expectedLeft880 = split.Width - split.SplitterPosition;
                if (split.SplitterPosition > 300 || expectedLeft880 < 580)
                    throw new Exception($"880px genişlikte SplitContainerControl oranları hatalı: Left={expectedLeft880}, Right={split.SplitterPosition}");
            }

            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "autocheck_selftest_error.txt"), ex.ToString());
            return 1;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
