using System.Security.Cryptography;
using System.Text;
using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;

namespace AutoCheckExpert.Services;

/// <summary>
/// Benzersiz rapor numarası üretimi, SHA-256 rapor bütünlük mühürleme,
/// QR kod doğrulama içeriği ve çevrimdışı rapor bütünlük doğrulama servisi.
/// </summary>
public sealed class ReportVerificationService
{
    private readonly IAutoCheckRepository repository;

    public ReportVerificationService(IAutoCheckRepository repository)
    {
        this.repository = repository;
    }

    public string GenerateUniqueReportNumber(int inspectionId)
    {
        var existing = repository.GetInspectionById(inspectionId);
        if (existing != null && !string.IsNullOrWhiteSpace(existing.ReportNumber))
            return existing.ReportNumber;

        var year = DateTime.Now.Year;
        var candidate = $"ACE-{year}-{inspectionId:D5}";
        int suffix = 1;
        while (repository.ReportNumberExists(candidate, inspectionId))
        {
            candidate = $"ACE-{year}-{inspectionId:D5}-{suffix:D2}";
            suffix++;
        }
        return candidate;
    }

    /// <summary>
    /// Raporun tüm teknik, kaporta, OBD, lastik, bulgu, fotoğraf ve özet verilerinden
    /// deterministik SHA-256 bütünlük özeti (hash) hesaplar.
    /// </summary>
    public string ComputeIntegrityHash(InspectionDetail detail, string reportNumber, string summaryOverride)
    {
        var sb = new StringBuilder();
        sb.Append("v1|");
        sb.Append(reportNumber.Trim().ToUpperInvariant()).Append('|');
        sb.Append(detail.Inspection.Id).Append('|');
        sb.Append(detail.Inspection.Package).Append('|');
        sb.Append(detail.Inspection.Technician.Trim()).Append('|');
        sb.Append(detail.Customer.Name.Trim()).Append('|');
        sb.Append(detail.Vehicle.Plate.Trim().ToUpperInvariant()).Append('|');
        sb.Append(detail.Vehicle.Brand.Trim()).Append('|');
        sb.Append(detail.Vehicle.Model.Trim()).Append('|');
        sb.Append(detail.Vehicle.Year).Append('|');
        sb.Append(detail.Vehicle.Mileage).Append('|');
        sb.Append(detail.Vehicle.Vin.Trim().ToUpperInvariant()).Append('|');
        sb.Append(summaryOverride.Trim()).Append('|');

        foreach (var c in detail.CheckItems.OrderBy(x => x.Section).ThenBy(x => x.Name))
            sb.Append($"CI:{c.Section}={c.Name}={c.Status}={c.Measurement}={c.Unit}={c.Note};");

        foreach (var b in detail.BodyParts.OrderBy(x => x.Name))
            sb.Append($"BP:{b.Name}={b.Status}={b.Thickness}={b.Note};");

        foreach (var o in detail.ObdCodes.OrderBy(x => x.Code).ThenBy(x => x.Id))
            sb.Append($"OBD:{o.Code}={o.SystemName}={o.Status}={o.Description}={o.Note};");

        foreach (var t in detail.TireChecks.OrderBy(x => x.Position))
            sb.Append($"TR:{t.Position}={t.TreadDepthMm}={t.PressurePsi}={t.DotCode}={t.Status}={t.Note};");

        foreach (var f in detail.Findings.OrderBy(x => x.Id))
            sb.Append($"FN:{f.Category}={f.Severity}={f.RelatedPart}={f.Description}={f.Recommendation};");

        foreach (var p in detail.FindingPhotos.OrderBy(x => x.Id))
            sb.Append($"PH:{p.FindingId}={Path.GetFileName(p.FilePath)}={p.Caption};");

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes);
    }

    public string BuildQrPayload(InspectionDetail detail)
    {
        var reportNo = detail.Inspection.ReportCode;
        var hashShort = string.IsNullOrWhiteSpace(detail.Inspection.VerificationHash)
            ? "TASLAK"
            : detail.Inspection.VerificationHash[..Math.Min(16, detail.Inspection.VerificationHash.Length)];
        var dt = DateTime.TryParse(detail.Inspection.Date, out var parsed) ? parsed.ToString("yyyyMMdd") : DateTime.Now.ToString("yyyyMMdd");

        return $"AUTOCHECK|NO:{reportNo}|PLAKA:{detail.Vehicle.Plate}|TARIH:{dt}|KOD:{hashShort}";
    }

    public string FinalizeAndSeal(int inspectionId, string summary)
    {
        var detail = repository.GetInspectionDetail(inspectionId)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");

        var reportNo = GenerateUniqueReportNumber(inspectionId);
        var hash = ComputeIntegrityHash(detail, reportNo, summary);
        repository.FinalizeInspectionReport(inspectionId, reportNo, hash, summary);
        return reportNo;
    }

    public ReportVerificationResult Verify(string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
            return new ReportVerificationResult(VerificationStatus.NotFound, "Doğrulama Kodu Girilmedi", "Lütfen rapor numarasını (ör. ACE-2026-00001) veya QR kod metnini girin.");

        var trimmed = rawInput.Trim();
        string reportNo = trimmed;
        string? qrHashShort = null;

        // QR Payload formatı: AUTOCHECK|NO:ACE-2026-00001|PLAKA:...|TARIH:...|KOD:ABCD1234...
        if (trimmed.StartsWith("AUTOCHECK|", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var part in trimmed.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.StartsWith("NO:", StringComparison.OrdinalIgnoreCase))
                    reportNo = part[3..].Trim();
                else if (part.StartsWith("KOD:", StringComparison.OrdinalIgnoreCase))
                    qrHashShort = part[4..].Trim().ToUpperInvariant();
            }
        }

        var inspection = repository.GetInspectionByReportNumber(reportNo);
        if (inspection == null && int.TryParse(reportNo.Replace("ACE-", "", StringComparison.OrdinalIgnoreCase), out var legacyId))
            inspection = repository.GetInspectionById(legacyId);

        if (inspection == null)
            return new ReportVerificationResult(VerificationStatus.NotFound, "Rapor Bulunamadı", $"'{reportNo}' numarasına ait herhangi bir ekspertiz raporu yerel veritabanında bulunamadı.");

        var detail = repository.GetInspectionDetail(inspection.Id);
        if (detail == null)
            return new ReportVerificationResult(VerificationStatus.NotFound, "Rapor Detayı Eksik", "Raporun bağlı olduğu araç veya müşteri kaydına ulaşılamadı.");

        if (string.IsNullOrWhiteSpace(inspection.VerificationHash) || string.IsNullOrWhiteSpace(inspection.ReportNumber))
        {
            return new ReportVerificationResult(
                VerificationStatus.NotCompleted,
                "Rapor Henüz Mühürlenmemiş",
                $"{inspection.ReportCode} numaralı ekspertiz henüz kalite kontrolden geçip resmi olarak tamamlanmamıştır (Durum: {inspection.Status}).",
                detail);
        }

        var computedHash = ComputeIntegrityHash(detail, inspection.ReportNumber, detail.Inspection.Summary);
        bool dbHashMatches = string.Equals(inspection.VerificationHash, computedHash, StringComparison.OrdinalIgnoreCase);
        bool qrHashMatches = string.IsNullOrWhiteSpace(qrHashShort) ||
                             computedHash.StartsWith(qrHashShort, StringComparison.OrdinalIgnoreCase);

        if (!dbHashMatches || !qrHashMatches)
        {
            return new ReportVerificationResult(
                VerificationStatus.Tampered,
                "BÜTÜNLÜK UYARISI — Rapor Verileri Değiştirilmiş!",
                $"{inspection.ReportNumber} numaralı rapor onaylandıktan sonra üzerinde değişiklik yapıldığı tespit edildi. Mevcut veriler orijinal mühürle uyuşmuyor.",
                detail,
                inspection.VerificationHash,
                computedHash);
        }

        return new ReportVerificationResult(
            VerificationStatus.Valid,
            "Rapor Doğrulandı — Orijinal ve Değiştirilmemiş",
            $"{inspection.ReportNumber} numaralı rapor bütünlük doğrulamasından başarıyla geçti. Mühürleme sonrası herhangi bir değişiklik yapılmamış.",
            detail,
            inspection.VerificationHash,
            computedHash);
    }
}
