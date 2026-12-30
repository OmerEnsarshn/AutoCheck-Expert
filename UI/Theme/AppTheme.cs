using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.UserSkins;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Theme;

/// <summary>
/// AutoCheck Expert kurumsal renk paleti, WCAG uyumlu kontrast standartları,
/// tipografi ve DevExpress 26.1 WXI uyumlu bileşen stilleri.
/// </summary>
public static class AppTheme
{
    // Kurumsal Lacivert / Antrasit / Beyaz / Dengeli Vurgu Paleti
    public static readonly Color NavyDark = Color.FromArgb(15, 29, 48);      // #0F1D30 - Sol navigasyon & koyu başlık
    public static readonly Color NavyMid = Color.FromArgb(26, 49, 80);       // #1A3150 - Hover / ikincil koyu yüzey
    public static readonly Color NavyBorder = Color.FromArgb(37, 63, 98);    // #253F62 - Koyu yüzey ayırıcısı
    public static readonly Color Anthracite = Color.FromArgb(15, 23, 42);    // #0F172A - Yüksek kontrastlı ana metin
    public static readonly Color SlateMuted = Color.FromArgb(71, 85, 105);   // #475569 - WCAG AA uyumlu ikincil metin
    public static readonly Color SurfaceBg = Color.FromArgb(241, 245, 249);  // #F1F5F9 - Çalışma alanı zemini
    public static readonly Color CardBg = Color.White;                       // #FFFFFF - Kart & form yüzeyi
    public static readonly Color SubtleSurface = Color.FromArgb(248, 250, 252); // #F8FAFC - Hafif vurgu alanı
    public static readonly Color BorderColor = Color.FromArgb(203, 213, 225);// #CBD5E1 - Net ama zarif çerçeve
    public static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);   // #2563EB - Ana aksiyon rengi
    public static readonly Color AccentBlueHover = Color.FromArgb(29, 78, 216);
    public static readonly Color AccentBlueSoft = Color.FromArgb(239, 246, 255);

    // Semantik Durum Renkleri (yüksek kontrastlı metin + yumuşak zemin)
    public static readonly Color SuccessText = Color.FromArgb(20, 83, 45);
    public static readonly Color SuccessBg = Color.FromArgb(220, 252, 231);
    public static readonly Color WarningText = Color.FromArgb(146, 64, 14);
    public static readonly Color WarningBg = Color.FromArgb(254, 243, 199);
    public static readonly Color DangerText = Color.FromArgb(153, 27, 27);
    public static readonly Color DangerBg = Color.FromArgb(254, 226, 226);
    public static readonly Color InfoText = Color.FromArgb(30, 64, 175);
    public static readonly Color InfoBg = Color.FromArgb(219, 234, 254);

    // Tipografi
    public static readonly Font PageTitleFont = new("Segoe UI Semibold", 16.5f, FontStyle.Bold);
    public static readonly Font SectionTitleFont = new("Segoe UI Semibold", 11f, FontStyle.Bold);
    public static readonly Font BodyFont = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font BodyBoldFont = new("Segoe UI Semibold", 9.5f, FontStyle.Bold);
    public static readonly Font CaptionFont = new("Segoe UI", 8.5f, FontStyle.Regular);
    public static readonly Font CaptionBoldFont = new("Segoe UI Semibold", 8.2f, FontStyle.Bold);
    public static readonly Font KpiNumberFont = new("Segoe UI Semibold", 22f, FontStyle.Bold);

    public static void InitializeDevExpressTheme()
    {
        BonusSkins.Register();
        SkinManager.EnableFormSkins();
        WindowsFormsSettings.DefaultFont = BodyFont;
        WindowsFormsSettings.DefaultMenuFont = BodyFont;
        WindowsFormsSettings.AllowAutoScale = DefaultBoolean.True;
        WindowsFormsSettings.ForceDirectXPaint();

        try
        {
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);
        }
        catch
        {
            UserLookAndFeel.Default.SetSkinStyle("Office 2019 Colorful");
        }
    }

    public static void StylePrimaryButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Flat;
        button.Appearance.BackColor = AccentBlue;
        button.Appearance.ForeColor = Color.White;
        button.Appearance.BorderColor = AccentBlue;
        button.Appearance.Font = BodyBoldFont;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = AccentBlueHover;
        button.AppearanceHovered.ForeColor = Color.White;
        button.AppearanceHovered.BorderColor = AccentBlueHover;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        button.AppearancePressed.BackColor = NavyMid;
        button.AppearancePressed.ForeColor = Color.White;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseForeColor = true;
        button.Cursor = Cursors.Hand;
        button.Height = 36;
    }

    public static void StyleSecondaryButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Flat;
        button.Appearance.BackColor = Color.White;
        button.Appearance.ForeColor = Anthracite;
        button.Appearance.BorderColor = BorderColor;
        button.Appearance.Font = BodyBoldFont;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = SubtleSurface;
        button.AppearanceHovered.ForeColor = NavyDark;
        button.AppearanceHovered.BorderColor = AccentBlue;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;
        button.Cursor = Cursors.Hand;
        button.Height = 36;
    }

    public static void StyleDangerButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Flat;
        button.Appearance.BackColor = DangerBg;
        button.Appearance.ForeColor = DangerText;
        button.Appearance.BorderColor = Color.FromArgb(252, 165, 165);
        button.Appearance.Font = BodyBoldFont;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = Color.FromArgb(254, 202, 202);
        button.AppearanceHovered.ForeColor = DangerText;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.Cursor = Cursors.Hand;
        button.Height = 36;
    }

    public static void ConfigureGrid(GridControl grid, GridView view, bool editable = false)
    {
        grid.MainView = view;
        if (!grid.ViewCollection.Contains(view))
            grid.ViewCollection.Add(view);

        view.OptionsBehavior.Editable = editable;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        view.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        view.OptionsFind.AlwaysVisible = true;
        view.OptionsFind.FindNullPrompt = "Kayıtlarda ara...";
        view.OptionsSelection.EnableAppearanceFocusedCell = editable;
        view.RowHeight = 38;
        view.ColumnPanelRowHeight = 40;

        view.Appearance.HeaderPanel.Font = CaptionBoldFont;
        view.Appearance.HeaderPanel.ForeColor = SlateMuted;
        view.Appearance.HeaderPanel.BackColor = SubtleSurface;
        view.Appearance.HeaderPanel.Options.UseFont = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseBackColor = true;

        view.Appearance.Row.Font = BodyFont;
        view.Appearance.Row.ForeColor = Anthracite;
        view.Appearance.Row.BackColor = Color.White;
        view.Appearance.Row.Options.UseFont = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.Row.Options.UseBackColor = true;

        view.Appearance.EvenRow.BackColor = SubtleSurface;
        view.Appearance.EvenRow.ForeColor = Anthracite;
        view.Appearance.EvenRow.Options.UseBackColor = true;
        view.Appearance.EvenRow.Options.UseForeColor = true;

        view.Appearance.FocusedRow.BackColor = AccentBlueSoft;
        view.Appearance.FocusedRow.ForeColor = NavyDark;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;

        view.Appearance.HideSelectionRow.BackColor = AccentBlueSoft;
        view.Appearance.HideSelectionRow.ForeColor = NavyDark;
        view.Appearance.HideSelectionRow.Options.UseBackColor = true;
        view.Appearance.HideSelectionRow.Options.UseForeColor = true;
    }

    public static (Color Back, Color Fore) GetStatusColors(string? status) => status switch
    {
        "Normal" or "Orijinal" or "Rapor Hazır" or "Silindi" => (SuccessBg, SuccessText),
        "Dikkat" or "Lokal Boyalı" or "Boyalı" or "Geçmiş" or "Bekliyor" => (WarningBg, WarningText),
        "Sorunlu" or "Kritik" or "Değişen" or "Hasarlı" or "Aktif" => (DangerBg, DangerText),
        _ => (InfoBg, InfoText)
    };

    /// <summary>
    /// Durumu yalnızca renge bağlı bırakmadan sembol + metin olarak biçimlendirir.
    /// </summary>
    public static string FormatStatusBadge(string? status) => status switch
    {
        "Rapor Hazır" => "✓ Rapor Hazır",
        "İnceleniyor" => "◉ İnceleniyor",
        "Bekliyor" => "◷ Bekliyor",
        "Taslak" => "○ Taslak",
        "Normal" => "✓ Normal",
        "Orijinal" => "✓ Orijinal",
        "Dikkat" => "▲ Dikkat",
        "Lokal Boyalı" => "▲ Lokal Boyalı",
        "Boyalı" => "▲ Boyalı",
        "Sorunlu" => "✕ Sorunlu",
        "Kritik" => "⚑ Kritik",
        "Değişen" => "✕ Değişen",
        "Hasarlı" => "✕ Hasarlı",
        "Aktif" => "● Aktif",
        "Geçmiş" => "◷ Geçmiş",
        "Silindi" => "✓ Silindi",
        "Bilgi" => "ℹ Bilgi",
        "Kontrol Edilmedi" => "— Kontrol Edilmedi",
        _ => status ?? "—"
    };

    /// <summary>
    /// SplitContainerControl sağ detay panelinin pencere boyutuna göre orantılı ve kompakt kalmasını sağlar.
    /// NOT: DevExpress SplitContainerControl'de FixedPanel = Panel2 iken SplitterPosition sağ panelin (Panel2) genişliğidir.
    /// </summary>
    public static void ConfigureResponsiveRightPanel(
        SplitContainerControl split,
        int rightPanelWidth,
        int minLeftWidth = 460,
        int minRightWidth = 280,
        int maxRightWidth = 400,
        double maxRightRatio = 0.33)
    {
        split.FixedPanel = SplitFixedPanel.Panel2;
        split.Panel1.MinSize = minLeftWidth;
        split.Panel2.MinSize = minRightWidth;

        void ApplyPosition()
        {
            if (split.Width <= 0) return;
            int maxByLeft = Math.Max(minRightWidth, split.Width - minLeftWidth - 8);
            int maxByRatio = Math.Max(minRightWidth, (int)(split.Width * maxRightRatio));
            int upperBound = Math.Min(maxRightWidth, Math.Min(maxByLeft, maxByRatio));
            int targetRightWidth = Math.Clamp(rightPanelWidth, minRightWidth, Math.Max(minRightWidth, upperBound));

            if (split.SplitterPosition != targetRightWidth)
                split.SplitterPosition = targetRightWidth;
        }

        split.SplitterPosition = Math.Clamp(rightPanelWidth, minRightWidth, maxRightWidth);
        split.HandleCreated += (_, _) => ApplyPosition();
        split.SizeChanged += (_, _) => ApplyPosition();
    }

    public static void ApplyBorder(Control control)
    {
        control.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, control.Width - 1, control.Height - 1);
        };
    }
}
