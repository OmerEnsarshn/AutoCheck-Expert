using System.Text;
using AutoCheckExpert.Domain;

namespace AutoCheckExpert.Services;

public sealed record SummaryGenerationResult(string Summary, string ProviderUsed, bool UsedFallback, string? WarningMessage = null);

public interface IReportSummaryService
{
    string BuildStructuredPromptData(InspectionDetail detail);
    string BuildDeterministicSummary(InspectionDetail detail);
    Task<SummaryGenerationResult> GenerateSummaryAsync(InspectionDetail detail, bool useExternalAi = false, CancellationToken cancellationToken = default);
}

/// <summary>
/// Girilen ekspertiz verilerinden gerçek dışı teşhis üretmeden müşteri dostu rapor özeti oluşturan deterministik servis.
/// </summary>
public sealed class ReportSummaryService : IReportSummaryService
{
    public ReportSummaryService()
    {
    }

    public string BuildStructuredPromptData(InspectionDetail detail)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Araç: {detail.Vehicle.Year} {detail.Vehicle.Brand} {detail.Vehicle.Model} | Plaka: {detail.Vehicle.Plate} | KM: {detail.Vehicle.Mileage:N0} | Yakıt: {detail.Vehicle.FuelType} | Vites: {detail.Vehicle.Transmission}");
        sb.AppendLine($"Paket: {detail.Inspection.Package} | Teknisyen: {detail.Inspection.Technician}");

        var checkedItems = detail.CheckItems.Where(x => x.Status != "Kontrol Edilmedi").ToList();
        var issueItems = checkedItems.Where(x => x.Status is "Sorunlu" or "Dikkat").ToList();
        sb.AppendLine($"Teknik Kontroller: {checkedItems.Count}/{detail.CheckItems.Count} kalem kontrol edildi, {issueItems.Count} kalem dikkat/sorunlu.");
        foreach (var item in issueItems)
            sb.AppendLine($"- [{item.Section}] {item.Name}: {item.Status} {item.Measurement} {item.Unit} {item.Note}".Trim());

        var alteredParts = detail.BodyParts.Where(x => x.Status != "Orijinal").ToList();
        sb.AppendLine($"Kaporta & Boya: {alteredParts.Count} parça orijinal dışında işaretlendi.");
        foreach (var part in alteredParts)
            sb.AppendLine($"- {part.Name}: {part.Status} ({(string.IsNullOrWhiteSpace(part.Thickness) ? "ölçüm yok" : part.Thickness + " µm")}) {part.Note}".Trim());

        if (detail.ObdCodes.Count > 0)
        {
            sb.AppendLine($"OBD Hata Kodları ({detail.ObdCodes.Count}):");
            foreach (var code in detail.ObdCodes)
                sb.AppendLine($"- {code.Code} [{code.Status}] ({code.SystemName}): {code.Description}");
        }

        var measuredTires = detail.TireChecks.Where(x => !string.IsNullOrWhiteSpace(x.TreadDepthMm) || x.Status != "Kontrol Edilmedi").ToList();
        if (measuredTires.Count > 0)
        {
            sb.AppendLine("Lastikler:");
            foreach (var tire in measuredTires)
                sb.AppendLine($"- {tire.Position}: Diş {tire.TreadDepthMm} mm, Basınç {tire.PressurePsi} PSI, DOT {tire.DotCode}, Durum: {tire.Status}");
        }

        if (detail.Findings.Count > 0)
        {
            sb.AppendLine($"Önemli Bulgular ({detail.Findings.Count}):");
            foreach (var finding in detail.Findings)
                sb.AppendLine($"- [{finding.Severity}] {finding.Category} / {finding.RelatedPart}: {finding.Description} {finding.Recommendation}".Trim());
        }

        return sb.ToString().Trim();
    }

    public string BuildDeterministicSummary(InspectionDetail detail)
    {
        var sb = new StringBuilder();
        sb.Append($"{detail.Vehicle.Plate} plakalı {detail.Vehicle.Year} model {detail.Vehicle.Brand} {detail.Vehicle.Model} ({detail.Vehicle.Mileage:N0} km) aracı için {detail.Inspection.Package} ekspertiz paketi kapsamında inceleme yapılmıştır. ");

        var checkedItems = detail.CheckItems.Where(x => x.Status != "Kontrol Edilmedi").ToList();
        var uncheckedCount = detail.CheckItems.Count - checkedItems.Count;
        var problemItems = checkedItems.Where(x => x.Status == "Sorunlu").ToList();
        var warningItems = checkedItems.Where(x => x.Status == "Dikkat").ToList();

        if (checkedItems.Count == 0)
        {
            sb.Append("Teknik kontrol kalemleri henüz işaretlenmemiştir. ");
        }
        else if (problemItems.Count == 0 && warningItems.Count == 0)
        {
            sb.Append(uncheckedCount == 0
                ? $"Kontrol edilen {checkedItems.Count} teknik kalemin tamamı normal değerlerde gözlemlenmiştir. "
                : $"Kontrol edilen {checkedItems.Count} teknik kalem normal değerlerde gözlemlenmiştir ({uncheckedCount} kalem henüz kontrol edilmemiştir). ");
        }
        else
        {
            sb.Append($"Toplam {checkedItems.Count} teknik kalem incelenmiş; ");
            if (problemItems.Count > 0)
                sb.Append($"{problemItems.Count} kalemde sorun ({string.Join(", ", problemItems.Take(4).Select(x => x.Name))})");
            if (problemItems.Count > 0 && warningItems.Count > 0)
                sb.Append(" ve ");
            if (warningItems.Count > 0)
                sb.Append($"{warningItems.Count} kalemde dikkat gerektiren durum ({string.Join(", ", warningItems.Take(4).Select(x => x.Name))})");
            sb.Append(" kaydedilmiştir. ");
        }

        if (detail.BodyParts.Count == 0)
        {
            sb.Append("Kaporta ve boya incelemesi henüz kaydedilmemiştir. ");
        }
        else
        {
            var alteredParts = detail.BodyParts.Where(x => x.Status != "Orijinal").ToList();
            if (alteredParts.Count == 0)
            {
                sb.Append("Kontrol edilen kaporta ve boya parçalarında işlem görmüş parça kaydı bulunmamaktadır. ");
            }
            else
            {
                var partSummary = string.Join(", ", alteredParts.Select(p =>
                    string.IsNullOrWhiteSpace(p.Thickness) ? $"{p.Name} ({p.Status})" : $"{p.Name} ({p.Status}, {p.Thickness} µm)"));
                sb.Append($"Kaporta/boya ölçümlerinde şu parçalar işaretlenmiştir: {partSummary}. ");
            }
        }

        var activeObd = detail.ObdCodes.Where(x => x.Status == "Aktif").ToList();
        var historyObd = detail.ObdCodes.Where(x => x.Status != "Aktif").ToList();
        if (detail.ObdCodes.Count == 0)
        {
            sb.Append("OBD diagnostik taramasında kayıtlı hata kodu bulunmamaktadır. ");
        }
        else
        {
            sb.Append($"OBD taramasında {activeObd.Count} aktif ve {historyObd.Count} geçmiş/diğer hata kodu ({string.Join(", ", detail.ObdCodes.Take(5).Select(x => x.Code))}) kaydedilmiştir. ");
        }

        var criticalFindings = detail.Findings.Where(x => x.Severity == "Kritik").ToList();
        var attentionFindings = detail.Findings.Where(x => x.Severity == "Dikkat").ToList();
        if (detail.Findings.Count == 0)
        {
            if (QualityCheckService.HasUncheckedMandatoryControls(detail))
                sb.Append("Ekspertizde henüz kontrol edilmemiş zorunlu alanlar bulunduğundan genel değerlendirme eksik kontroller tamamlandıktan sonra yapılmalıdır. ");
            else if (problemItems.Count == 0 && activeObd.Count == 0)
                sb.Append("Yapılan kontroller kapsamında kayıt altına alınmış olumsuz bir bulgu bulunmamaktadır. ");
        }
        else if (criticalFindings.Count > 0 || attentionFindings.Count > 0)
        {
            sb.Append("Öne çıkan bulgular: ");
            var top = criticalFindings.Concat(attentionFindings).Take(4)
                .Select(f => $"{f.RelatedPart} ({f.Severity}: {f.Description.TrimEnd('.')})");
            sb.Append(string.Join("; ", top) + ". ");
        }

        sb.Append("Bu özet yalnızca teknisyen tarafından kaydedilen ölçüm ve gözlemleri müşterinin anlayabileceği dilde derler; yeni teşhis içermez ve nihai değerlendirme ekspertiz uzmanına aittir.");
        return sb.ToString();
    }

    public Task<SummaryGenerationResult> GenerateSummaryAsync(
        InspectionDetail detail,
        bool useExternalAi = false,
        CancellationToken cancellationToken = default)
    {
        var deterministic = BuildDeterministicSummary(detail);
        return Task.FromResult(new SummaryGenerationResult(deterministic, "Yerel Kurallı Özet Motoru", UsedFallback: false));
    }
}
