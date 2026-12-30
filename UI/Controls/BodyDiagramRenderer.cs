using System.Drawing.Drawing2D;
using AutoCheckExpert.Domain;
using AutoCheckExpert.UI.Theme;

namespace AutoCheckExpert.UI.Controls;

/// <summary>
/// 13 parçalı üstten görünüm araç kaporta/boya şemasını hem canlı ekrana hem de
/// DevExpress XtraReport PDF çıktısına yüksek çözünürlüklü olarak çizen motor.
/// </summary>
public static class BodyDiagramRenderer
{
    public const float LogicalWidth = 760f;
    public const float LogicalHeight = 360f;

    public static (Color Fill, Color Border, Color Text) GetPartPalette(string? status) => status switch
    {
        "Lokal Boyalı" => (Color.FromArgb(254, 243, 199), Color.FromArgb(217, 119, 6), Color.FromArgb(120, 53, 15)),
        "Boyalı" => (Color.FromArgb(253, 224, 150), Color.FromArgb(180, 83, 9), Color.FromArgb(120, 53, 15)),
        "Değişen" => (Color.FromArgb(254, 202, 202), Color.FromArgb(220, 38, 38), Color.FromArgb(127, 29, 29)),
        "Hasarlı" => (Color.FromArgb(248, 155, 155), Color.FromArgb(153, 27, 27), Color.FromArgb(95, 16, 16)),
        _ => (Color.FromArgb(209, 250, 229), Color.FromArgb(16, 185, 129), Color.FromArgb(6, 78, 59))
    };

    public static Dictionary<string, RectangleF> Render(
        Graphics g,
        RectangleF bounds,
        IReadOnlyDictionary<string, BodyPart> parts,
        string? selectedPart = null,
        string? hoveredPart = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var hitRegions = new Dictionary<string, RectangleF>(StringComparer.Ordinal);

        float scale = Math.Min((bounds.Width - 36f) / LogicalWidth, (bounds.Height - 40f) / LogicalHeight);
        if (scale <= 0.1f) return hitRegions;

        float ox = bounds.X + (bounds.Width - LogicalWidth * scale) / 2f;
        float oy = bounds.Y + (bounds.Height - LogicalHeight * scale) / 2f;

        RectangleF R(float x, float y, float w, float h) => new(ox + x * scale, oy + y * scale, w * scale, h * scale);

        // Zemin gölgesi
        using (var shadowBrush = new SolidBrush(Color.FromArgb(22, 15, 29, 48)))
        {
            using var shadowPath = CreateRoundedRect(R(26, 26, 708, 308), 52 * scale);
            g.FillPath(shadowBrush, shadowPath);
        }

        // Dış araç gövde silueti
        using (var bodyPath = CreateRoundedRect(R(34, 34, 692, 292), 46 * scale))
        using (var bodyBrush = new SolidBrush(Color.FromArgb(241, 245, 249)))
        using (var bodyPen = new Pen(Color.FromArgb(148, 163, 184), Math.Max(1.5f, 2f * scale)))
        {
            g.FillPath(bodyBrush, bodyPath);
            g.DrawPath(bodyPen, bodyPath);
        }

        // Tekerlek göstergeleri (üst ve alt kenarlarda)
        using (var wheelBrush = new SolidBrush(Color.FromArgb(30, 41, 59)))
        {
            foreach (var wr in new[] { R(115, 18, 92, 16), R(115, 326, 92, 16), R(538, 18, 92, 16), R(538, 326, 92, 16) })
            {
                using var wp = CreateRoundedRect(wr, 6 * scale);
                g.FillPath(wheelBrush, wp);
            }
        }

        // Yan aynalar
        using (var mirrorBrush = new SolidBrush(Color.FromArgb(71, 85, 105)))
        {
            using var m1 = CreateRoundedRect(R(228, 16, 28, 18), 6 * scale);
            using var m2 = CreateRoundedRect(R(228, 326, 28, 18), 6 * scale);
            g.FillPath(mirrorBrush, m1);
            g.FillPath(mirrorBrush, m2);
        }

        // Ön cam ve arka cam detayları
        using (var glassBrush = new SolidBrush(Color.FromArgb(219, 234, 254)))
        using (var glassPen = new Pen(Color.FromArgb(147, 197, 253), Math.Max(1f, 1.5f * scale)))
        {
            using var frontGlass = CreateRoundedRect(R(218, 108, 48, 144), 10 * scale);
            using var rearGlass = CreateRoundedRect(R(500, 112, 42, 136), 10 * scale);
            g.FillPath(glassBrush, frontGlass);
            g.DrawPath(glassPen, frontGlass);
            g.FillPath(glassBrush, rearGlass);
            g.DrawPath(glassPen, rearGlass);
        }

        // Farlar ve stoplar
        using (var headLight = new SolidBrush(Color.FromArgb(254, 240, 138)))
        using (var tailLight = new SolidBrush(Color.FromArgb(248, 113, 113)))
        {
            g.FillEllipse(headLight, R(42, 66, 14, 34));
            g.FillEllipse(headLight, R(42, 260, 14, 34));
            g.FillEllipse(tailLight, R(704, 68, 14, 34));
            g.FillEllipse(tailLight, R(704, 258, 14, 34));
        }

        // 13 Seçilebilir Parça
        var specs = new (string Name, float X, float Y, float W, float H, float Radius)[]
        {
            ("Ön Tampon",        44, 104,  48, 152, 14),
            ("Kaput",            98, 106, 114, 148, 10),
            ("Sol Ön Çamurluk",  98,  44, 126,  56, 12),
            ("Sağ Ön Çamurluk",  98, 260, 126,  56, 12),
            ("Sol Ön Kapı",     230,  44, 132,  56,  8),
            ("Sağ Ön Kapı",     230, 260, 132,  56,  8),
            ("Sol Arka Kapı",   368,  44, 128,  56,  8),
            ("Sağ Arka Kapı",   368, 260, 128,  56,  8),
            ("Sol Arka Çamurluk",502, 44, 134,  56, 12),
            ("Sağ Arka Çamurluk",502,260, 134,  56, 12),
            ("Tavan",           272, 106, 222, 148, 10),
            ("Bagaj Kapağı",    548, 106, 114, 148, 10),
            ("Arka Tampon",     668, 104,  48, 152, 14)
        };

        using var labelFont = new Font("Segoe UI Semibold", Math.Max(7f, 9f * scale), FontStyle.Bold);
        using var subFont = new Font("Segoe UI", Math.Max(6.5f, 8f * scale), FontStyle.Regular);

        foreach (var s in specs)
        {
            var rect = R(s.X, s.Y, s.W, s.H);
            hitRegions[s.Name] = rect;

            parts.TryGetValue(s.Name, out var bp);
            var st = bp?.Status ?? "Orijinal";
            var (fill, border, textCol) = GetPartPalette(st);

            bool isSelected = string.Equals(s.Name, selectedPart, StringComparison.Ordinal);
            bool isHovered = string.Equals(s.Name, hoveredPart, StringComparison.Ordinal);

            using var path = CreateRoundedRect(rect, s.Radius * scale);
            using var brush = new SolidBrush(isHovered && !isSelected ? ControlPaint.Light(fill, 0.12f) : fill);
            g.FillPath(brush, path);

            var penColor = isSelected ? AppTheme.AccentBlue : (isHovered ? AppTheme.NavyDark : border);
            float penWidth = isSelected ? Math.Max(2.5f, 3.2f * scale) : Math.Max(1.2f, 1.6f * scale);
            using var pen = new Pen(penColor, penWidth);
            g.DrawPath(pen, path);

            var displayText = string.IsNullOrWhiteSpace(bp?.Thickness)
                ? s.Name
                : $"{s.Name}\n{bp.Thickness} µm";

            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var textBrush = new SolidBrush(textCol);
            g.DrawString(displayText, string.IsNullOrWhiteSpace(bp?.Thickness) ? labelFont : subFont, textBrush, rect, sf);
        }

        // Yön göstergesi
        using var dirFont = new Font("Segoe UI Semibold", Math.Max(7.5f, 8.5f * scale), FontStyle.Bold);
        using var dirBrush = new SolidBrush(AppTheme.SlateMuted);
        g.DrawString("◄ ÖN", dirFont, dirBrush, ox + 12 * scale, oy + 4 * scale);
        g.DrawString("ARKA ►", dirFont, dirBrush, ox + (LogicalWidth - 62) * scale, oy + 4 * scale);

        return hitRegions;
    }

    public static Bitmap RenderToBitmap(IReadOnlyDictionary<string, BodyPart> parts, int width = 900, int height = 420)
    {
        var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        Render(g, new RectangleF(0, 0, width, height), parts);
        return bmp;
    }

    private static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        var path = new GraphicsPath();
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
