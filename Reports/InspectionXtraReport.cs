using AutoCheckExpert.Domain;
using AutoCheckExpert.UI.Controls;
using AutoCheckExpert.UI.Theme;
using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.BarCode;
using DevExpress.XtraReports.UI;

namespace AutoCheckExpert.Reports;

/// <summary>
/// DevExpress XtraReport tabanlı kurumsal A4 Oto Ekspertiz Raporu.
/// QR kodlu çevrimdışı doğrulama mührü, kaporta haritası görseli ve bulgu fotoğraflarını içerir.
/// </summary>
public sealed class InspectionXtraReport : XtraReport
{
    public InspectionXtraReport(InspectionDetail detail, BusinessProfile profile, string? qrPayload = null)
    {
        PaperKind = DXPaperKind.A4;
        Margins = new System.Drawing.Printing.Margins(45, 45, 40, 45);
        ReportUnit = ReportUnit.HundredthsOfAnInch;

        var topMargin = new TopMarginBand { HeightF = 10 };
        var bottomMargin = new BottomMarginBand { HeightF = 10 };
        var detailBand = new DetailBand();
        var footerBand = new PageFooterBand { HeightF = 54 };

        Bands.AddRange([topMargin, detailBand, footerBand, bottomMargin]);

        float pageW = 737f; // A4 (827) - 90 margins
        float y = 0f;

        // 1. Kurumsal Üst Başlık Bandı + QR Doğrulama Kodu
        var headerPanel = new XRPanel
        {
            BoundsF = new RectangleF(0, y, pageW, 96),
            BackColor = AppTheme.NavyDark,
            Borders = BorderSide.None
        };

        float textLeft = 16f;
        if (!string.IsNullOrWhiteSpace(profile.LogoPath) && File.Exists(profile.LogoPath))
        {
            try
            {
                var picLogo = new XRPictureBox
                {
                    BoundsF = new RectangleF(14, 16, 62, 62),
                    Sizing = ImageSizeMode.ZoomImage,
                    ImageSource = new DevExpress.XtraPrinting.Drawing.ImageSource(LoadUnlockedImage(profile.LogoPath)!)
                };
                headerPanel.Controls.Add(picLogo);
                textLeft = 86f;
            }
            catch { }
        }

        headerPanel.Controls.Add(new XRLabel
        {
            BoundsF = new RectangleF(textLeft, 14, 375, 26),
            Text = profile.BusinessName.ToUpperInvariant(),
            Font = new DXFont("Segoe UI", 13.5f, DXFontStyle.Bold),
            ForeColor = Color.White
        });

        headerPanel.Controls.Add(new XRLabel
        {
            BoundsF = new RectangleF(textLeft, 41, 375, 18),
            Text = string.IsNullOrWhiteSpace(profile.ReportTitle) ? "KURUMSAL OTO EKSPERTİZ RAPORU" : profile.ReportTitle,
            Font = new DXFont("Segoe UI", 9.2f, DXFontStyle.Bold),
            ForeColor = Color.FromArgb(147, 197, 253)
        });

        headerPanel.Controls.Add(new XRLabel
        {
            BoundsF = new RectangleF(textLeft, 63, 385, 22),
            Text = $"{profile.Phone}  ·  {profile.Email}  ·  {profile.Address}",
            Font = new DXFont("Segoe UI", 7.8f),
            ForeColor = Color.FromArgb(203, 213, 225)
        });

        var dtText = DateTime.TryParse(detail.Inspection.Date, out var dt) ? dt.ToString("dd.MM.yyyy HH:mm") : detail.Inspection.Date;
        var hashShort = string.IsNullOrWhiteSpace(detail.Inspection.VerificationHash)
            ? "MÜHÜRLENMEDİ"
            : detail.Inspection.VerificationHash[..Math.Min(12, detail.Inspection.VerificationHash.Length)];

        headerPanel.Controls.Add(new XRLabel
        {
            BoundsF = new RectangleF(pageW - 268, 12, 174, 24),
            Text = detail.Inspection.ReportCode,
            Font = new DXFont("Segoe UI", 11.5f, DXFontStyle.Bold),
            ForeColor = Color.White,
            TextAlignment = TextAlignment.MiddleRight
        });

        headerPanel.Controls.Add(new XRLabel
        {
            BoundsF = new RectangleF(pageW - 268, 38, 174, 48),
            Text = $"Tarih: {dtText}\nDurum: {detail.Inspection.Status}\nDoğrulama: {hashShort}",
            Multiline = true,
            Font = new DXFont("Segoe UI", 7.8f),
            ForeColor = Color.FromArgb(226, 232, 240),
            TextAlignment = TextAlignment.TopRight
        });

        // Gerçek DevExpress QR Kod (çevrimdışı doğrulama verisi)
        var effectiveQr = string.IsNullOrWhiteSpace(qrPayload)
            ? $"AUTOCHECK|NO:{detail.Inspection.ReportCode}|PLAKA:{detail.Vehicle.Plate}|KOD:{hashShort}"
            : qrPayload;

        var qrBox = new XRPanel
        {
            BoundsF = new RectangleF(pageW - 86, 10, 76, 76),
            BackColor = Color.White,
            Borders = BorderSide.None
        };
        var qrBarcode = new XRBarCode
        {
            BoundsF = new RectangleF(4, 4, 68, 68),
            Symbology = new QRCodeGenerator { CompactionMode = QRCodeCompactionMode.Byte, ErrorCorrectionLevel = QRCodeErrorCorrectionLevel.M },
            Text = effectiveQr,
            ShowText = false,
            AutoModule = true,
            BackColor = Color.White,
            ForeColor = Color.Black
        };
        qrBox.Controls.Add(qrBarcode);
        headerPanel.Controls.Add(qrBox);

        detailBand.Controls.Add(headerPanel);
        y += 108f;

        // 2. Müşteri & Araç Kimlik Tablosu
        y = AddSectionTitle(detailBand, "1. MÜŞTERİ VE ARAÇ BİLGİLERİ", y, pageW);
        var infoTable = CreateKeyValueTable(pageW, [
            ("Plaka", detail.Vehicle.Plate, "Müşteri", detail.Customer.Name),
            ("Marka / Model", $"{detail.Vehicle.Year} {detail.Vehicle.Brand} {detail.Vehicle.Model}", "Telefon", detail.Customer.Phone),
            ("Kilometre", $"{detail.Vehicle.Mileage:N0} km", "E-posta", string.IsNullOrWhiteSpace(detail.Customer.Email) ? "—" : detail.Customer.Email),
            ("Yakıt / Vites", $"{detail.Vehicle.FuelType} / {detail.Vehicle.Transmission}", "Paket", detail.Inspection.Package),
            ("Motor / Şasi (VIN)", $"{(string.IsNullOrWhiteSpace(detail.Vehicle.EngineInfo) ? "—" : detail.Vehicle.EngineInfo)} · {(string.IsNullOrWhiteSpace(detail.Vehicle.Vin) ? "—" : detail.Vehicle.Vin)}", "Sorumlu Uzman", string.IsNullOrWhiteSpace(detail.Inspection.Technician) ? profile.DefaultTechnician : detail.Inspection.Technician)
        ]);
        infoTable.LocationF = new PointF(0, y);
        detailBand.Controls.Add(infoTable);
        y += infoTable.HeightF + 16f;

        // 3. Kaporta & Boya Haritası
        y = AddSectionTitle(detailBand, "2. KAPORTA VE BOYA DURUM HARİTASI", y, pageW);
        var partsMap = detail.BodyParts.ToDictionary(p => p.Name, StringComparer.Ordinal);
        var bmp = BodyDiagramRenderer.RenderToBitmap(partsMap, 900, 420);
        var picBody = new XRPictureBox
        {
            BoundsF = new RectangleF(0, y, pageW, 245),
            Sizing = ImageSizeMode.ZoomImage,
            Borders = BorderSide.All,
            BorderColor = AppTheme.BorderColor,
            ImageSource = new DevExpress.XtraPrinting.Drawing.ImageSource(bmp)
        };
        detailBand.Controls.Add(picBody);
        y += 253f;

        var alteredParts = detail.BodyParts.Where(p => p.Status != "Orijinal" || !string.IsNullOrWhiteSpace(p.Thickness) || !string.IsNullOrWhiteSpace(p.Note)).ToList();
        if (alteredParts.Count > 0)
        {
            var bodyTable = CreateDataTable(pageW,
                ["Parça", "Durum", "Kalınlık (µm)", "Teknisyen Notu"],
                [180f, 120f, 100f, pageW - 400f],
                alteredParts.Select(p => new[] { p.Name, p.Status, string.IsNullOrWhiteSpace(p.Thickness) ? "—" : $"{p.Thickness} µm", p.Note }).ToList());
            bodyTable.LocationF = new PointF(0, y);
            detailBand.Controls.Add(bodyTable);
            y += bodyTable.HeightF + 16f;
        }
        else
        {
            y = AddParagraph(detailBand, "Tüm kaporta parçaları orijinal olarak değerlendirilmiş veya ek işlem kaydedilmemiştir.", y, pageW) + 10f;
        }

        // 4. Teknik Kontroller Tablosu
        y = AddSectionTitle(detailBand, "3. TEKNİK KONTROL SONUÇLARI", y, pageW);
        var checkRows = detail.CheckItems
            .Select(x => new[]
            {
                x.Section,
                x.Name,
                x.Status,
                string.IsNullOrWhiteSpace(x.Measurement) ? "—" : $"{x.Measurement} {x.Unit}".Trim(),
                x.Note
            }).ToList();
        var techTable = CreateDataTable(pageW,
            ["Bölüm", "Kontrol Kalemi", "Durum", "Ölçüm", "Not"],
            [95f, 215f, 100f, 85f, pageW - 495f],
            checkRows);
        techTable.LocationF = new PointF(0, y);
        detailBand.Controls.Add(techTable);
        y += techTable.HeightF + 16f;

        // 5. OBD Diagnostik & Lastik Kontrolü
        y = AddSectionTitle(detailBand, "4. OBD DİAGNOSTİK VE LASTİK KONTROLÜ", y, pageW);
        if (detail.ObdCodes.Count > 0)
        {
            var obdTable = CreateDataTable(pageW,
                ["OBD Kodu", "Sistem", "Durum", "Açıklama"],
                [90f, 130f, 85f, pageW - 305f],
                detail.ObdCodes.Select(c => new[] { c.Code, c.SystemName, c.Status, c.Description }).ToList());
            obdTable.LocationF = new PointF(0, y);
            detailBand.Controls.Add(obdTable);
            y += obdTable.HeightF + 10f;
        }
        else
        {
            y = AddParagraph(detailBand, "OBD diagnostik taramasında kayıtlı hata kodu bulunmamaktadır.", y, pageW) + 8f;
        }

        var tireTable = CreateDataTable(pageW,
            ["Lastik", "Diş Derinliği", "Basınç", "DOT", "Durum", "Not"],
            [90f, 95f, 80f, 75f, 105f, pageW - 445f],
            detail.TireChecks.Select(t => new[]
            {
                t.Position,
                string.IsNullOrWhiteSpace(t.TreadDepthMm) ? "—" : $"{t.TreadDepthMm} mm",
                string.IsNullOrWhiteSpace(t.PressurePsi) ? "—" : $"{t.PressurePsi} PSI",
                string.IsNullOrWhiteSpace(t.DotCode) ? "—" : t.DotCode,
                t.Status,
                t.Note
            }).ToList());
        tireTable.LocationF = new PointF(0, y);
        detailBand.Controls.Add(tireTable);
        y += tireTable.HeightF + 16f;

        // 6. Tespit Edilen Bulgular ve Bulgu Fotoğrafları
        y = AddSectionTitle(detailBand, "5. TESPİT EDİLEN ÖNEMLİ BULGULAR", y, pageW);
        if (detail.Findings.Count > 0)
        {
            var findTable = CreateDataTable(pageW,
                ["Önem", "Kategori", "İlgili Parça", "Açıklama ve Öneri"],
                [75f, 115f, 150f, pageW - 340f],
                detail.Findings.Select(f => new[]
                {
                    f.Severity,
                    f.Category,
                    f.RelatedPart,
                    string.IsNullOrWhiteSpace(f.Recommendation) ? f.Description : $"{f.Description} — Öneri: {f.Recommendation}"
                }).ToList());
            findTable.LocationF = new PointF(0, y);
            detailBand.Controls.Add(findTable);
            y += findTable.HeightF + 14f;
        }
        else
        {
            var hasUnchecked = Services.QualityCheckService.HasUncheckedMandatoryControls(detail);
            var hasTechnicalIssues = detail.CheckItems.Any(x => x.Status is "Sorunlu" or "Dikkat") ||
                                     detail.ObdCodes.Any(c => c.Status == "Aktif");

            string emptyFindingsText = hasUnchecked
                ? "Ekspertizde henüz kontrol edilmemiş zorunlu alanlar bulunmaktadır. Tüm zorunlu kontroller tamamlanmadan olumsuz bulgu bulunmadığı beyan edilemez."
                : hasTechnicalIssues
                    ? "Bulgular bölümüne ek kayıt girilmemiştir; ancak yukarıdaki teknik kontrol veya OBD bölümlerinde işaretlenen dikkat/sorunlu kalemler incelemeye alınmalıdır."
                    : "Yapılan kontroller kapsamında kayıt altına alınmış olumsuz bir bulgu bulunmamaktadır.";

            y = AddParagraph(detailBand, emptyFindingsText, y, pageW) + 12f;
        }

        // Bulgu Fotoğrafları Galerisi (2 sütunlu kurumsal yerleşim)
        var validPhotos = detail.FindingPhotos.Where(p => !string.IsNullOrWhiteSpace(p.FilePath) && File.Exists(p.FilePath)).ToList();
        if (validPhotos.Count > 0)
        {
            y = AddSectionTitle(detailBand, $"6. BULGU FOTOĞRAFLARI ({validPhotos.Count})", y, pageW);
            var findingMap = detail.Findings.ToDictionary(f => f.Id);
            float colW = (pageW - 14f) / 2f;
            float cardH = 196f;

            for (int i = 0; i < validPhotos.Count; i++)
            {
                var photo = validPhotos[i];
                var img = LoadUnlockedImage(photo.FilePath);
                if (img == null) continue;

                int col = i % 2;
                float x = col == 0 ? 0f : colW + 14f;
                if (col == 0 && i > 0) y += cardH + 10f;

                findingMap.TryGetValue(photo.FindingId, out var parentFinding);
                var photoPanel = new XRPanel
                {
                    BoundsF = new RectangleF(x, y, colW, cardH),
                    BackColor = Color.White,
                    Borders = BorderSide.All,
                    BorderColor = AppTheme.BorderColor
                };

                photoPanel.Controls.Add(new XRPictureBox
                {
                    BoundsF = new RectangleF(6, 6, colW - 12, 140),
                    Sizing = ImageSizeMode.ZoomImage,
                    ImageSource = new DevExpress.XtraPrinting.Drawing.ImageSource(img)
                });

                var titleText = parentFinding == null ? "Bulgu Fotoğrafı" : $"[{parentFinding.Severity}] {parentFinding.RelatedPart}";
                photoPanel.Controls.Add(new XRLabel
                {
                    BoundsF = new RectangleF(8, 150, colW - 16, 18),
                    Text = titleText,
                    Font = new DXFont("Segoe UI", 8.3f, DXFontStyle.Bold),
                    ForeColor = AppTheme.NavyDark
                });

                photoPanel.Controls.Add(new XRLabel
                {
                    BoundsF = new RectangleF(8, 169, colW - 16, 22),
                    Text = string.IsNullOrWhiteSpace(photo.Caption) ? Path.GetFileName(photo.FilePath) : photo.Caption,
                    Font = new DXFont("Segoe UI", 7.8f),
                    ForeColor = AppTheme.SlateMuted
                });

                detailBand.Controls.Add(photoPanel);
            }
            y += cardH + 16f;
        }

        // 7. Müşteri Özeti ve Doğrulama Notu
        var summarySectionNo = validPhotos.Count > 0 ? "7" : "6";
        y = AddSectionTitle(detailBand, $"{summarySectionNo}. UZMAN / AI MÜŞTERİ ÖZETİ", y, pageW);
        var summaryBox = new XRLabel
        {
            BoundsF = new RectangleF(0, y, pageW, 85),
            CanGrow = true,
            Multiline = true,
            BackColor = AppTheme.AccentBlueSoft,
            Borders = BorderSide.All,
            BorderColor = Color.FromArgb(191, 219, 254),
            Padding = new PaddingInfo(12, 12, 10, 10),
            Font = new DXFont("Segoe UI", 9.5f),
            ForeColor = AppTheme.NavyDark,
            Text = string.IsNullOrWhiteSpace(detail.Inspection.Summary)
                ? "Henüz müşteri özeti oluşturulmamıştır."
                : detail.Inspection.Summary
        };
        detailBand.Controls.Add(summaryBox);
        y += 102f;

        // Yerel QR Doğrulama Bilgilendirme Kutusu + İmza
        var verifyNote = new XRLabel
        {
            BoundsF = new RectangleF(0, y, pageW - 290, 44),
            Multiline = true,
            Font = new DXFont("Segoe UI", 7.8f),
            ForeColor = AppTheme.SlateMuted,
            Text = $"Rapor Doğrulama Kodu: {detail.Inspection.ReportCode}  ·  Bütünlük Özeti: {hashShort}\nBu raporun orijinalliği AutoCheck Expert > Rapor Doğrulama ekranından çevrimdışı doğrulanabilir."
        };
        var sigLabel = new XRLabel
        {
            BoundsF = new RectangleF(pageW - 280, y, 280, 44),
            Multiline = true,
            TextAlignment = TextAlignment.TopRight,
            Font = new DXFont("Segoe UI", 8.8f, DXFontStyle.Bold),
            ForeColor = AppTheme.NavyDark,
            Text = $"Onay / İmza\n{profile.SignatureText}"
        };
        detailBand.Controls.Add(verifyNote);
        detailBand.Controls.Add(sigLabel);
        detailBand.HeightF = y + 54f;

        // Alt Bilgi (PageFooter)
        footerBand.Controls.Add(new XRLine { BoundsF = new RectangleF(0, 2, pageW, 2), ForeColor = AppTheme.BorderColor });
        footerBand.Controls.Add(new XRLabel
        {
            BoundsF = new RectangleF(0, 8, pageW - 95, 38),
            Multiline = true,
            Font = new DXFont("Segoe UI", 7.8f),
            ForeColor = AppTheme.SlateMuted,
            Text = $"{profile.ReportFooter}\n{profile.Website}  ·  Vergi Dairesi: {profile.TaxOffice} / {profile.TaxNumber}"
        });
        footerBand.Controls.Add(new XRPageInfo
        {
            BoundsF = new RectangleF(pageW - 90, 10, 90, 20),
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "Sayfa {0}/{1}",
            TextAlignment = TextAlignment.MiddleRight,
            Font = new DXFont("Segoe UI", 8f, DXFontStyle.Bold),
            ForeColor = AppTheme.SlateMuted
        });
    }

    private static Image? LoadUnlockedImage(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            using var ms = new MemoryStream(bytes);
            return Image.FromStream(ms);
        }
        catch { return null; }
    }

    private static float AddSectionTitle(DetailBand band, string text, float y, float width)
    {
        var lbl = new XRLabel
        {
            BoundsF = new RectangleF(0, y, width, 24),
            Text = text,
            Font = new DXFont("Segoe UI", 10f, DXFontStyle.Bold),
            ForeColor = AppTheme.NavyDark,
            BackColor = AppTheme.SurfaceBg,
            Borders = BorderSide.Left,
            BorderColor = AppTheme.AccentBlue,
            BorderWidth = 3f,
            Padding = new PaddingInfo(8, 4, 2, 2),
            TextAlignment = TextAlignment.MiddleLeft
        };
        band.Controls.Add(lbl);
        return y + 30f;
    }

    private static float AddParagraph(DetailBand band, string text, float y, float width)
    {
        var lbl = new XRLabel
        {
            BoundsF = new RectangleF(0, y, width, 24),
            CanGrow = true,
            Text = text,
            Font = new DXFont("Segoe UI", 9f),
            ForeColor = AppTheme.SlateMuted,
            Padding = new PaddingInfo(4, 4, 2, 2)
        };
        band.Controls.Add(lbl);
        return y + 26f;
    }

    private static XRTable CreateKeyValueTable(float width, (string K1, string V1, string K2, string V2)[] rows)
    {
        var table = new XRTable { WidthF = width, Borders = BorderSide.All, BorderColor = AppTheme.BorderColor };
        table.BeginInit();
        foreach (var r in rows)
        {
            var tr = new XRTableRow { HeightF = 24f };
            tr.Cells.Add(MakeCell(r.K1, 115f, bold: true, back: AppTheme.SurfaceBg));
            tr.Cells.Add(MakeCell(r.V1, width / 2f - 115f, bold: false, back: Color.White));
            tr.Cells.Add(MakeCell(r.K2, 115f, bold: true, back: AppTheme.SurfaceBg));
            tr.Cells.Add(MakeCell(r.V2, width / 2f - 115f, bold: false, back: Color.White));
            table.Rows.Add(tr);
        }
        table.EndInit();
        table.HeightF = rows.Length * 24f;
        return table;
    }

    private static XRTable CreateDataTable(float width, string[] headers, float[] widths, List<string[]> rows)
    {
        var table = new XRTable { WidthF = width, Borders = BorderSide.All, BorderColor = AppTheme.BorderColor };
        table.BeginInit();

        var headRow = new XRTableRow { HeightF = 24f };
        for (int i = 0; i < headers.Length; i++)
            headRow.Cells.Add(MakeCell(headers[i], widths[i], bold: true, back: AppTheme.NavyMid, fore: Color.White));
        table.Rows.Add(headRow);

        for (int r = 0; r < rows.Count; r++)
        {
            var tr = new XRTableRow { HeightF = 22f };
            var bg = r % 2 == 1 ? Color.FromArgb(248, 250, 252) : Color.White;
            for (int c = 0; c < headers.Length; c++)
                tr.Cells.Add(MakeCell(rows[r][c], widths[c], bold: false, back: bg));
            table.Rows.Add(tr);
        }

        table.EndInit();
        table.HeightF = 24f + rows.Count * 22f;
        return table;
    }

    private static XRTableCell MakeCell(string text, float width, bool bold, Color back, Color? fore = null) => new()
    {
        WidthF = width,
        Text = text ?? "",
        Font = new DXFont("Segoe UI", bold ? 8.5f : 8.3f, bold ? DXFontStyle.Bold : DXFontStyle.Regular),
        BackColor = back,
        ForeColor = fore ?? AppTheme.Anthracite,
        Padding = new PaddingInfo(6, 6, 3, 3),
        TextAlignment = TextAlignment.MiddleLeft
    };
}
