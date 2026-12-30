using AutoCheckExpert.Domain;

namespace AutoCheckExpert.Services;

/// <summary>
/// Ekspertiz tamamlanmadan önce seçili pakete (Standart / Full / Premium) göre
/// zorunlu alanları, tutarlılığı ve eksiklikleri denetleyen kalite kontrol motoru.
/// Bulgu eklenmesi zorunlu değildir; araçta olumsuzluk yoksa bulgu olmadan da rapor tamamlanabilir.
/// </summary>
public sealed class QualityCheckService
{
    public QualityCheckResult Evaluate(InspectionDetail detail)
    {
        var issues = new List<QualityCheckIssue>();
        var pkg = detail.Inspection.Package?.Trim() ?? "Standart";
        bool isFullOrPremium = string.Equals(pkg, "Full", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(pkg, "Premium", StringComparison.OrdinalIgnoreCase);
        bool isPremium = string.Equals(pkg, "Premium", StringComparison.OrdinalIgnoreCase);

        // 1. Müşteri, Araç ve Ekspertiz Üst Bilgileri
        if (string.IsNullOrWhiteSpace(detail.Customer.Name) || string.IsNullOrWhiteSpace(detail.Customer.Phone))
            issues.Add(new QualityCheckIssue("Temel Bilgiler", "Müşteri ad soyad ve telefon bilgisi eksiksiz olmalıdır.", true, QualityTargetArea.MetaInfo));

        if (string.IsNullOrWhiteSpace(detail.Vehicle.Plate) || string.IsNullOrWhiteSpace(detail.Vehicle.Brand) || string.IsNullOrWhiteSpace(detail.Vehicle.Model))
            issues.Add(new QualityCheckIssue("Temel Bilgiler", "Araç plaka, marka ve model bilgileri eksiksiz olmalıdır.", true, QualityTargetArea.MetaInfo));

        if (string.IsNullOrWhiteSpace(detail.Inspection.Technician))
            issues.Add(new QualityCheckIssue("Temel Bilgiler", "Sorumlu ekspertiz teknisyeni adı girilmelidir.", true, QualityTargetArea.MetaInfo));

        // 2. Teknik Kontroller (Paket kapsamındaki zorunlu bölümlerde kontrol edilmemiş maddeler)
        var requiredSections = GetRequiredSectionsForPackage(pkg);
        foreach (var sec in requiredSections)
        {
            var secItems = detail.CheckItems.Where(x => string.Equals(x.Section, sec, StringComparison.OrdinalIgnoreCase)).ToList();
            if (secItems.Count == 0) continue;

            var uncheckedCount = secItems.Count(x => x.Status == "Kontrol Edilmedi");
            if (uncheckedCount > 0)
            {
                issues.Add(new QualityCheckIssue(
                    "Teknik Kontroller",
                    $"{sec} bölümünde {uncheckedCount} adet kontrol edilmemiş madde bulunuyor.",
                    IsBlocking: true,
                    QualityTargetArea.TechnicalChecks,
                    TargetSection: sec));
            }
        }

        // Paket dışı ek bölümler varsa yalnızca bilgilendirme uyarısı olarak göster
        foreach (var extraSec in detail.CheckItems.Select(x => x.Section).Distinct(StringComparer.OrdinalIgnoreCase)
                     .Where(s => !requiredSections.Contains(s, StringComparer.OrdinalIgnoreCase)))
        {
            var uncheckedCount = detail.CheckItems.Count(x => string.Equals(x.Section, extraSec, StringComparison.OrdinalIgnoreCase) && x.Status == "Kontrol Edilmedi");
            if (uncheckedCount > 0)
            {
                issues.Add(new QualityCheckIssue(
                    "Teknik Kontroller",
                    $"{extraSec} bölümünde {uncheckedCount} madde kontrol edilmedi ({pkg} paketi için isteğe bağlı).",
                    IsBlocking: false,
                    QualityTargetArea.TechnicalChecks,
                    TargetSection: extraSec));
            }
        }

        // 3. Kaporta & Boya Kontrolü
        if (detail.BodyParts.Count == 0)
        {
            issues.Add(new QualityCheckIssue(
                "Kaporta & Boya",
                "Kaporta ve boya şemasında henüz hiçbir parça kontrol edilip kaydedilmedi. (En az bir parça veya 'Tüm Parçaları Orijinal Yap' ile onaylayın.)",
                IsBlocking: true,
                QualityTargetArea.BodyAndPaint));
        }

        // 4. Lastik Kontrolleri (Full ve Premium paketlerde zorunlu, Standart'ta uyarı)
        var uncheckedTires = detail.TireChecks.Where(t => t.Status == "Kontrol Edilmedi").ToList();
        if (uncheckedTires.Count > 0)
        {
            issues.Add(new QualityCheckIssue(
                "Lastik Kontrolü",
                $"{uncheckedTires.Count} lastiğin durumu henüz kontrol edilmedi ({string.Join(", ", uncheckedTires.Select(t => t.Position))}).",
                IsBlocking: isFullOrPremium,
                QualityTargetArea.TireChecks));
        }

        if (isPremium)
        {
            var missingDepth = detail.TireChecks.Where(t => string.IsNullOrWhiteSpace(t.TreadDepthMm)).ToList();
            if (missingDepth.Count > 0)
            {
                issues.Add(new QualityCheckIssue(
                    "Lastik Kontrolü",
                    $"Premium pakette tüm lastiklerin diş derinliği (mm) ölçülmelidir ({missingDepth.Count} eksik).",
                    IsBlocking: true,
                    QualityTargetArea.TireChecks));
            }
        }

        // 5. OBD Diagnostik Tutarlılık Kontrolü (OBD kodu girilmemiş olması engel değildir)
        foreach (var obd in detail.ObdCodes)
        {
            if (string.IsNullOrWhiteSpace(obd.Description) || obd.Description.Trim().Length < 5)
            {
                issues.Add(new QualityCheckIssue(
                    "OBD Diagnostik",
                    $"OBD '{obd.Code}' kodu için yeterli açıklama girilmemiş.",
                    IsBlocking: true,
                    QualityTargetArea.ObdDiagnostics));
            }
            else if (obd.Status == "Aktif" && string.IsNullOrWhiteSpace(obd.Note) && isFullOrPremium)
            {
                issues.Add(new QualityCheckIssue(
                    "OBD Diagnostik",
                    $"Aktif OBD kodu '{obd.Code}' için teknisyen notu/önerisi girilmesi önerilir.",
                    IsBlocking: false,
                    QualityTargetArea.ObdDiagnostics));
            }
        }

        // 6. Bulgular (Bulgu eklemek ZORUNLU DEĞİLDİR; yalnızca girilmiş kritik bulguların açıklaması boş olmamalıdır)
        var criticalFindings = detail.Findings.Where(f => f.Severity == "Kritik").ToList();
        foreach (var finding in criticalFindings)
        {
            if (string.IsNullOrWhiteSpace(finding.Description))
            {
                issues.Add(new QualityCheckIssue(
                    "Bulgular",
                    $"Kritik bulgu '{finding.RelatedPart}' için açıklama girilmelidir.",
                    IsBlocking: true,
                    QualityTargetArea.Findings));
            }
        }

        // Kritik bulgu bulunması rapor tamamlamayı ENGELLEMEZ; ancak kullanıcıya bilgi uyarısı gösterilir
        if (criticalFindings.Count > 0)
        {
            issues.Add(new QualityCheckIssue(
                "Bulgular",
                $"Bu ekspertizde {criticalFindings.Count} adet kritik bulgu kayıtlıdır ve raporda açıkça vurgulanacaktır.",
                IsBlocking: false,
                QualityTargetArea.Findings));
        }

        // Teknik kontrollerde 'Sorunlu' işaretli madde olup hiç bulgu girilmemişse yalnızca hatırlatma uyarısı ver (engellemez)
        var problemTechCount = detail.CheckItems.Count(x => x.Status == "Sorunlu");
        if (problemTechCount > 0 && detail.Findings.Count == 0)
        {
            issues.Add(new QualityCheckIssue(
                "Bulgular",
                $"Teknik kontrollerde {problemTechCount} adet 'Sorunlu' kalem işaretlenmiş ancak Bulgular sekmesine ek açıklama girilmemiş (isteğe bağlı).",
                IsBlocking: false,
                QualityTargetArea.Findings));
        }

        // 7. Müşteri Özeti (tamamlama sırasında otomatik üretilebildiği için engellemez)
        if (string.IsNullOrWhiteSpace(detail.Inspection.Summary))
        {
            issues.Add(new QualityCheckIssue(
                "AI / Müşteri Özeti",
                "Rapor özeti henüz oluşturulmadı (onay sırasında otomatik özet üretilecektir).",
                IsBlocking: false,
                QualityTargetArea.AiSummary));
        }

        bool passed = !issues.Any(x => x.IsBlocking);
        return new QualityCheckResult(passed, issues);
    }

    public static bool HasUncheckedMandatoryControls(InspectionDetail detail)
    {
        var pkg = detail.Inspection.Package?.Trim() ?? "Standart";
        var requiredSections = GetRequiredSectionsForPackage(pkg);
        bool hasUncheckedTech = detail.CheckItems.Any(x =>
            requiredSections.Contains(x.Section, StringComparer.OrdinalIgnoreCase) &&
            x.Status == "Kontrol Edilmedi");

        bool missingBody = detail.BodyParts.Count == 0;

        bool isFullOrPremium = string.Equals(pkg, "Full", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(pkg, "Premium", StringComparison.OrdinalIgnoreCase);
        bool hasUncheckedTires = isFullOrPremium && detail.TireChecks.Any(t => t.Status == "Kontrol Edilmedi");

        return hasUncheckedTech || missingBody || hasUncheckedTires;
    }

    public static string[] GetRequiredSectionsForPackage(string package) => package.Trim().ToLowerInvariant() switch
    {
        "standart" => ["Motor", "Fren", "Süspansiyon", "Alt Takım"],
        "full" => ["Motor", "Şanzıman", "Fren", "Süspansiyon", "Elektrik", "Alt Takım"],
        _ => ["Motor", "Şanzıman", "Fren", "Süspansiyon", "Elektrik", "Alt Takım"]
    };
}
