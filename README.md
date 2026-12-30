# AutoCheck Expert

**Desktop-based Vehicle Inspection and Reporting Automation System**

AutoCheck Expert, oto ekspertiz işletmeleri için **C# (.NET 10.0)**, **DevExpress WinForms 26.1** ve **Entity Framework Core 9 (SQLite & SQL Server)** kullanılarak katmanlı mimariyle geliştirilmiş kapsamlı bir masaüstü oto ekspertiz ve araç raporlama otomasyon sistemidir.

---

## Projenin Amacı

Oto ekspertiz istasyonlarındaki müşteri ve araç kabulünden teknik kontrollere, 13 parçalı interaktif kaporta-boya ölçümlerinden OBD-II hata kodu ve fotoğraflı bulgu takibine, paket bazlı kalite kontrol kilidinden QR kodlu ve SHA-256 bütünlük mühürlü kurumsal A4 PDF rapor üretimine kadar tüm süreci tek bir güvenilir masaüstü uygulamasında standartlaştırmaktır.

---

## Kullanılan Teknolojiler

| Kategori | Teknoloji / Kütüphane |
| --- | --- |
| Programlama Dili & Çatı | C#, .NET 10.0 (`net10.0-windows`, Windows Forms) |
| Arayüz & Raporlama | DevExpress WinForms 26.1 (WXI Tema, GridControl, LayoutControl, ChartControl, XtraReport, XRBarCode) |
| ORM & Veritabanı | Entity Framework Core 9.0.4 (SQLite & SQL Server çoklu sağlayıcı) |
| Grafik & Şema | GDI+ (`BodyDiagramRenderer` — 13 parçalı etkileşimli kaporta haritası) |
| Rapor Bütünlüğü | SHA-256 Kriptografik Özet + QR Kod (`QRCodeGenerator`) |
| Yedekleme | SQLite Online Backup API (canlı yedekleme + `pre_restore` korumalı geri yükleme) |

---

## Temel Özellikler ve Modüller

- **Operasyon Merkezi (Dashboard):** Günlük ekspertiz adedi, bekleyen/hazır rapor sayıları, kritik bulgular, DevExpress `ChartControl` durum dağılımı ve son işlemler listesi.
- **Müşteri ve Araç Yönetimi:** Arama destekli `GridControl` tabloları, plaka tekilliği, VIN/yıl/kilometre doğrulamaları, müşteri-araç bağlantıları ve tek tıkla ekspertiz başlatma.
- **Ekspertiz Çalışma Alanı:** `Standart`, `Full` ve `Premium` paket şablonları, canlı ilerleme çubuğu (`ProgressBarControl`), bölüm bazlı teknik kontroller ve özel kontrol maddesi ekleme.
- **İnteraktif Kaporta & Boya Şeması:** 13 parçalı üstten görünüm araç haritası, fareyle parça seçimi, durum (`Orijinal`, `Lokal Boyalı`, `Boyalı`, `Değişen`, `Hasarlı`) ve boya kalınlığı (µm) girişi.
- **OBD Diagnostik, Lastik Kontrolü ve Fotoğraflı Bulgular:** `P/B/C/U` format doğrulamalı OBD-II kayıtları, 4 lastik ölçümü (diş derinliği, PSI, DOT), kategori/önem dereceli bulgular ve dosya sisteminde saklanan çoklu bulgu fotoğrafları.
- **Kalite Kontrol Kilidi:** Paket bazlı zorunlu alan denetimi; eksik kontroller tamamlanmadan rapor mühürlenmesini engeller ve tıklanabilir eksik listesiyle ilgili sekmeye yönlendirir.
- **QR Mühürlü Kurumsal PDF Raporlama & Çevrimdışı Doğrulama:** Benzersiz rapor numarası (`ACE-YYYY-NNNNN`), SHA-256 bütünlük mührü, kaporta şeması ve bulgu fotoğraflı A4 PDF çıktısı ile internet gerektirmeyen **Rapor Doğrulama** ekranı (sonradan değişiklik / tamper tespiti).
- **Canlı Yedekleme, Geri Yükleme & İşlem Geçmişi (Audit Log):** Uygulama açıkken periyodik/manuel yedekleme, geri yükleme öncesi otomatik `pre_restore` güvenlik yedeği ve filtrelenebilir salt-okunur işlem geçmişi.
- **İşletme Ayarları:** Firma bilgileri, kurumsal logo, rapor başlığı/alt bilgisi ve veritabanı bağlantı testi.

---

## Proje Mimarisi

```text
AutoCheckExpert/
├── Domain/        # Değişmez (immutable) domain record modelleri ve kataloglar
├── Data/          # EF Core DbContext, Entity sınıfları, DatabaseInitializer, Repository
├── Services/      # İş kuralları, doğrulama, kalite kontrol, SHA-256 mühürleme, yedekleme, özetleme
├── Reports/       # DevExpress InspectionXtraReport (QR kodlu A4 PDF rapor)
├── UI/
│   ├── Theme/     # AppTheme (WXI kurumsal renk ve bileşen stilleri)
│   ├── Pages/     # Dashboard, Müşteriler, Araçlar, Ekspertiz, Rapor, Doğrulama, Audit Log, Ayarlar
│   ├── Controls/  # BodyDiagramRenderer, FindingsPanel, ObdPanel, TireCheckPanel
│   └── Dialogs/   # Müşteri, Araç, Bulgu, OBD ve Kalite Kontrol pencereleri
├── MainForm.cs
├── Program.cs
└── appsettings.json
```

---

## Kurulum ve Çalıştırma

### Gereksinimler
- Windows 10 / 11
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- DevExpress WinForms 26.1

### Derleme ve Başlatma
```powershell
dotnet build AutoCheckExpert.csproj
dotnet run --project AutoCheckExpert.csproj
```

### Veritabanı Yapılandırması
- Varsayılan olarak sıfır kurulumlu **SQLite** kullanılır (`%LOCALAPPDATA%\AutoCheckExpert\autocheck.db`).
- **SQL Server / LocalDB** kullanımı için `appsettings.json` dosyasındaki `Database:Provider` değerini `"SqlServer"` yapıp `SqlServerConnectionString` alanını kendi sunucunuza göre düzenleyebilirsiniz.

### Otomatik Uçtan Uca Doğrulama Testi
```powershell
.\bin\Debug\net10.0-windows\AutoCheckExpert.exe --self-test
```

---

## Geliştirici

- **250542022 Ömer Ensar Şahin** — Fırat Üniversitesi, Teknoloji Fakültesi, Yazılım Mühendisliği Bölümü (YMH219 Nesne Tabanlı Programlama)
