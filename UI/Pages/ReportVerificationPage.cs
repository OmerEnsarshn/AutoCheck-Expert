using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Pages;

/// <summary>
/// İnternet bağlantısı gerektirmeyen yerel QR kod ve rapor numarası bütünlük doğrulama ekranı.
/// Onay sonrası raporda değişiklik yapılıp yapılmadığını SHA-256 özetiyle anında tespit eder.
/// </summary>
public sealed class ReportVerificationPage : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly VehicleService vehicleService;
    private readonly Action<int> onOpenReport;

    private readonly TextEdit txtInput = new();
    private readonly Panel resultCard = new() { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(20), AutoScroll = true };
    private readonly GridControl sealedGrid = new() { Dock = DockStyle.Fill };
    private readonly GridView sealedView;

    public ReportVerificationPage(
        InspectionService inspectionService,
        VehicleService vehicleService,
        Action<int> onOpenReport)
    {
        this.inspectionService = inspectionService;
        this.vehicleService = vehicleService;
        this.onOpenReport = onOpenReport;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        var split = new SplitContainerControl { Dock = DockStyle.Fill, BackColor = AppTheme.SurfaceBg };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 360, minLeftWidth: 480, minRightWidth: 300, maxRightWidth: 410, maxRightRatio: 0.34);
        split.Panel1.Padding = new Padding(0, 0, 10, 0);
        split.Panel2.Padding = new Padding(4, 0, 0, 0);

        // Sol: Doğrulama Giriş Kutusu + Sonuç Paneli
        var leftRoot = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.SurfaceBg };

        var searchCard = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = AppTheme.CardBg, Padding = new Padding(18, 14, 18, 14) };
        var lblPrompt = new LabelControl
        {
            Text = "Rapor Numarası (ör. ACE-2026-00001) veya QR Kod Metnini Girin / Yapıştırın",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 22
        };
        lblPrompt.Appearance.Font = AppTheme.BodyBoldFont;
        lblPrompt.Appearance.ForeColor = AppTheme.NavyDark;
        lblPrompt.Appearance.Options.UseFont = true;
        lblPrompt.Appearance.Options.UseForeColor = true;

        var inputRow = new Panel { Dock = DockStyle.Bottom, Height = 40, BackColor = AppTheme.CardBg };
        txtInput.Dock = DockStyle.Fill;
        txtInput.Properties.NullValuePrompt = "Örn. ACE-2026-00001 veya AUTOCHECK|NO:ACE-2026-00001|...";
        txtInput.Properties.Appearance.Font = new Font("Consolas", 10.5f);
        txtInput.Properties.Appearance.Options.UseFont = true;
        txtInput.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) RunVerify(); };

        var btnVerify = new SimpleButton { Text = "✓  Raporu Doğrula", Width = 165, Dock = DockStyle.Right };
        AppTheme.StylePrimaryButton(btnVerify);
        btnVerify.Click += (_, _) => RunVerify();

        inputRow.Controls.Add(txtInput);
        inputRow.Controls.Add(new Panel { Width = 10, Dock = DockStyle.Right });
        inputRow.Controls.Add(btnVerify);
        txtInput.BringToFront();

        searchCard.Controls.Add(inputRow);
        searchCard.Controls.Add(lblPrompt);
        AppTheme.ApplyBorder(searchCard);

        AppTheme.ApplyBorder(resultCard);
        leftRoot.Controls.Add(resultCard);
        leftRoot.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12, BackColor = AppTheme.SurfaceBg });
        leftRoot.Controls.Add(searchCard);
        resultCard.BringToFront();

        // Sağ: Mühürlenmiş Raporlar Hızlı Seçim Listesi
        var rightCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(14) };
        var lblRight = new LabelControl { Text = "MÜHÜRLENMİŞ RAPORLAR (Tıklayıp Doğrulayın)", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26 };
        lblRight.Appearance.Font = AppTheme.CaptionBoldFont;
        lblRight.Appearance.ForeColor = AppTheme.SlateMuted;
        lblRight.Appearance.Options.UseFont = true;
        lblRight.Appearance.Options.UseForeColor = true;

        sealedView = new GridView(sealedGrid);
        AppTheme.ConfigureGrid(sealedGrid, sealedView, editable: false);
        sealedView.OptionsFind.AlwaysVisible = true;
        sealedView.RowClick += (_, _) =>
        {
            if (sealedView.GetFocusedRow() is SealedRow r)
            {
                txtInput.Text = r.ReportNumber;
                RunVerify();
            }
        };

        rightCard.Controls.Add(sealedGrid);
        rightCard.Controls.Add(lblRight);
        sealedGrid.BringToFront();
        AppTheme.ApplyBorder(rightCard);

        split.Panel1.Controls.Add(leftRoot);
        split.Panel2.Controls.Add(rightCard);
        Controls.Add(split);

        LoadSealedReports();
        ShowPlaceholder();
    }

    private void LoadSealedReports()
    {
        var vehicles = vehicleService.GetAll().ToDictionary(v => v.Id);
        var list = inspectionService.GetAll()
            .Where(i => !string.IsNullOrWhiteSpace(i.ReportNumber))
            .Select(i =>
            {
                vehicles.TryGetValue(i.VehicleId, out var v);
                var dt = DateTime.TryParse(i.VerifiedAt, out var parsed) ? parsed.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "—";
                return new SealedRow(i.ReportNumber, v?.Plate ?? "—", i.Package, dt);
            }).ToList();

        sealedGrid.DataSource = list;
        sealedView.PopulateColumns();
        if (sealedView.Columns[nameof(SealedRow.ReportNumber)] != null) sealedView.Columns[nameof(SealedRow.ReportNumber)].Caption = "Rapor No";
        if (sealedView.Columns[nameof(SealedRow.Plate)] != null) sealedView.Columns[nameof(SealedRow.Plate)].Caption = "Plaka";
        if (sealedView.Columns[nameof(SealedRow.Package)] != null) sealedView.Columns[nameof(SealedRow.Package)].Caption = "Paket";
        if (sealedView.Columns[nameof(SealedRow.VerifiedAt)] != null) sealedView.Columns[nameof(SealedRow.VerifiedAt)].Caption = "Mühür Tarihi";
        sealedView.BestFitColumns();
    }

    private void ShowPlaceholder()
    {
        resultCard.Controls.Clear();
        var lbl = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "Çevrimdışı Rapor Bütünlük Doğrulaması\n\nBir rapor numarası girin, QR kod okuyucudan tarayın veya sağdaki mühürlü raporlardan birine tıklayın.\nSistem mevcut verilerin SHA-256 bütünlük özetini yeniden hesaplayıp orijinal mühürle karşılaştırır."
        };
        lbl.Appearance.Font = AppTheme.BodyFont;
        lbl.Appearance.ForeColor = AppTheme.SlateMuted;
        lbl.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lbl.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        lbl.Appearance.Options.UseTextOptions = true;
        resultCard.Controls.Add(lbl);
    }

    private void RunVerify()
    {
        var result = inspectionService.VerifyReport(txtInput.Text);
        RenderResult(result);
    }

    private void RenderResult(ReportVerificationResult res)
    {
        resultCard.SuspendLayout();
        resultCard.Controls.Clear();

        var (bg, fg, icon) = res.Status switch
        {
            VerificationStatus.Valid => (AppTheme.SuccessBg, AppTheme.SuccessText, "✓"),
            VerificationStatus.Tampered => (AppTheme.DangerBg, AppTheme.DangerText, "⚑"),
            VerificationStatus.NotCompleted => (AppTheme.WarningBg, AppTheme.WarningText, "▲"),
            _ => (AppTheme.SubtleSurface, AppTheme.SlateMuted, "ℹ")
        };

        var banner = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = bg, Padding = new Padding(16, 12, 16, 12) };
        var lblTitle = new LabelControl { Text = $"{icon}  {res.Title}", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26 };
        lblTitle.Appearance.Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
        lblTitle.Appearance.ForeColor = fg;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;

        var lblDesc = new LabelControl { Text = res.DetailMessage, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        lblDesc.Appearance.Font = AppTheme.BodyFont;
        lblDesc.Appearance.ForeColor = fg;
        lblDesc.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        lblDesc.Appearance.Options.UseFont = true;
        lblDesc.Appearance.Options.UseForeColor = true;
        lblDesc.Appearance.Options.UseTextOptions = true;

        banner.Controls.Add(lblDesc);
        banner.Controls.Add(lblTitle);
        lblDesc.BringToFront();

        if (res.InspectionDetail != null)
        {
            var d = res.InspectionDetail;
            var infoPanel = new Panel { Dock = DockStyle.Top, Height = 230, Padding = new Padding(0, 14, 0, 0), BackColor = AppTheme.CardBg };

            var rows = new (string K, string V)[]
            {
                ("Rapor Numarası", d.Inspection.ReportCode),
                ("Araç & Plaka", $"{d.Vehicle.Plate} · {d.Vehicle.Year} {d.Vehicle.FullName} ({d.Vehicle.Mileage:N0} km)"),
                ("Müşteri / Teknisyen", $"{d.Customer.Name}  ·  Teknisyen: {d.Inspection.Technician}"),
                ("Paket / Durum", $"{d.Inspection.Package} Paket  ·  {AppTheme.FormatStatusBadge(d.Inspection.Status)}"),
                ("Kayıtlı Mühür (SHA-256)", string.IsNullOrWhiteSpace(res.StoredHash) ? "—" : res.StoredHash[..Math.Min(32, res.StoredHash.Length)] + "..."),
                ("Güncel Hesaplanan (SHA-256)", string.IsNullOrWhiteSpace(res.ComputedHash) ? "—" : res.ComputedHash[..Math.Min(32, res.ComputedHash.Length)] + "...")
            };

            var tbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = rows.Length, BackColor = AppTheme.CardBg };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            for (int i = 0; i < rows.Length; i++)
            {
                tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
                var lk = new LabelControl { Text = rows[i].K, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
                lk.Appearance.Font = AppTheme.CaptionBoldFont;
                lk.Appearance.ForeColor = AppTheme.SlateMuted;
                lk.Appearance.TextOptions.VAlignment = VertAlignment.Center;
                lk.Appearance.Options.UseFont = true;
                lk.Appearance.Options.UseForeColor = true;
                lk.Appearance.Options.UseTextOptions = true;

                var lv = new LabelControl { Text = rows[i].V, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
                lv.Appearance.Font = i >= 4 ? new Font("Consolas", 9f) : AppTheme.BodyBoldFont;
                lv.Appearance.ForeColor = res.Status == VerificationStatus.Tampered && i == 5 ? AppTheme.DangerText : AppTheme.NavyDark;
                lv.Appearance.TextOptions.VAlignment = VertAlignment.Center;
                lv.Appearance.Options.UseFont = true;
                lv.Appearance.Options.UseForeColor = true;
                lv.Appearance.Options.UseTextOptions = true;

                tbl.Controls.Add(lk, 0, i);
                tbl.Controls.Add(lv, 1, i);
            }

            infoPanel.Controls.Add(tbl);

            var btnRow = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 12, 0, 0), BackColor = AppTheme.CardBg };
            var btnOpen = new SimpleButton { Text = "Rapor Önizlemesini Aç →", Width = 195, Dock = DockStyle.Left };
            AppTheme.StylePrimaryButton(btnOpen);
            btnOpen.Click += (_, _) => onOpenReport(d.Inspection.Id);
            btnRow.Controls.Add(btnOpen);

            resultCard.Controls.Add(btnRow);
            resultCard.Controls.Add(infoPanel);
        }

        resultCard.Controls.Add(banner);
        resultCard.ResumeLayout();
    }

    private sealed record SealedRow(string ReportNumber, string Plate, string Package, string VerifiedAt);
}
