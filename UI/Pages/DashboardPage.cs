using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Pages;

public sealed class DashboardPage : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly CustomerService customerService;
    private readonly VehicleService vehicleService;
    private readonly Action<int> onOpenInspection;
    private readonly Action onNewInspection;
    private readonly Action onShowAllInspections;

    public DashboardPage(
        InspectionService inspectionService,
        CustomerService customerService,
        VehicleService vehicleService,
        Action<int> onOpenInspection,
        Action onNewInspection,
        Action onShowAllInspections)
    {
        this.inspectionService = inspectionService;
        this.customerService = customerService;
        this.vehicleService = vehicleService;
        this.onOpenInspection = onOpenInspection;
        this.onNewInspection = onNewInspection;
        this.onShowAllInspections = onShowAllInspections;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        BuildContent();
    }

    private void BuildContent()
    {
        var summary = inspectionService.GetDashboardSummary();
        var inspections = inspectionService.GetAll();
        var vehicles = vehicleService.GetAll().ToDictionary(v => v.Id);
        var customers = customerService.GetAll().ToDictionary(c => c.Id);
        var criticalFindings = inspectionService.GetRecentCriticalFindings(6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.SurfaceBg,
            Padding = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 276));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. Üst KPI Kartları (4 dengeli sütun, sağ boşluk sadece ilk 3 kartta)
        var kpiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 14)
        };
        for (int i = 0; i < 4; i++)
            kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        kpiRow.Controls.Add(BuildKpiCard("▦  BUGÜNKÜ EKSPERTİZLER", summary.TodayCount.ToString(), "Bugün oluşturulan kayıtlar", AppTheme.AccentBlue, isLast: false), 0, 0);
        kpiRow.Controls.Add(BuildKpiCard("◷  BEKLEYEN / DEVAM EDEN", summary.PendingCount.ToString(), "İnceleme veya onay aşamasında", AppTheme.WarningText, isLast: false), 1, 0);
        kpiRow.Controls.Add(BuildKpiCard("✓  TAMAMLANAN RAPORLAR", summary.ReadyCount.ToString(), "Teslime hazır ekspertiz raporları", AppTheme.SuccessText, isLast: false), 2, 0);
        kpiRow.Controls.Add(BuildKpiCard("⚑  KRİTİK BULGULAR", summary.CriticalFindingsCount.ToString(), $"{summary.TotalCustomers} müşteri · {summary.TotalVehicles} araç", AppTheme.DangerText, isLast: true), 3, 0);
        root.Controls.Add(kpiRow, 0, 0);

        // 2. Orta Bölüm: Sol Durum Dağılım Grafiği + Sağ Önemli Bulgular
        var midRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 14)
        };
        midRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        midRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));

        midRow.Controls.Add(BuildStatusChartCard(inspections), 0, 0);
        midRow.Controls.Add(BuildAlertsCard(criticalFindings, inspections, vehicles), 1, 0);
        root.Controls.Add(midRow, 0, 1);

        // 3. Alt Bölüm: Son Ekspertiz İşlemleri
        root.Controls.Add(BuildRecentInspectionsCard(inspections, vehicles, customers), 0, 2);

        Controls.Add(root);
    }

    private static Panel BuildKpiCard(string title, string value, string subtitle, Color accentColor, bool isLast)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CardBg,
            Margin = new Padding(0, 0, isLast ? 0 : 12, 0),
            Padding = new Padding(16, 10, 16, 10)
        };

        var topStripe = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = accentColor };

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.CardBg,
            Padding = new Padding(0, 6, 0, 0)
        };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));

        var lblTitle = new LabelControl { Text = title, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        lblTitle.Appearance.Font = AppTheme.CaptionBoldFont;
        lblTitle.Appearance.ForeColor = AppTheme.SlateMuted;
        lblTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;
        lblTitle.Appearance.Options.UseTextOptions = true;

        var lblValue = new LabelControl { Text = value, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        lblValue.Appearance.Font = AppTheme.KpiNumberFont;
        lblValue.Appearance.ForeColor = AppTheme.NavyDark;
        lblValue.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblValue.Appearance.Options.UseFont = true;
        lblValue.Appearance.Options.UseForeColor = true;
        lblValue.Appearance.Options.UseTextOptions = true;

        var lblSub = new LabelControl { Text = subtitle, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = AppTheme.SlateMuted;
        lblSub.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;
        lblSub.Appearance.Options.UseTextOptions = true;

        body.Controls.Add(lblTitle, 0, 0);
        body.Controls.Add(lblValue, 0, 1);
        body.Controls.Add(lblSub, 0, 2);

        card.Controls.Add(body);
        card.Controls.Add(topStripe);
        body.BringToFront();
        AppTheme.ApplyBorder(card);
        return card;
    }

    private static Panel BuildStatusChartCard(IReadOnlyList<Inspection> inspections)
    {
        var (card, contentHost, _) = CreateCard("Operasyon Durum Dağılımı", "Veritabanındaki güncel ekspertiz kayıtları", new Padding(0, 0, 12, 0));

        var chart = new ChartControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        chart.BorderOptions.Visibility = DefaultBoolean.False;
        chart.Legend.Visibility = DefaultBoolean.False;

        var series = new Series("Ekspertizler", ViewType.Bar);
        var items = new (string Label, Color Color)[]
        {
            ("Bekliyor", Color.FromArgb(245, 158, 11)),
            ("İnceleniyor", AppTheme.AccentBlue),
            ("Rapor Hazır", Color.FromArgb(22, 163, 74)),
            ("Taslak", Color.FromArgb(148, 163, 184))
        };

        foreach (var item in items)
        {
            var pt = new SeriesPoint(item.Label, inspections.Count(x => x.Status == item.Label))
            {
                Color = item.Color
            };
            series.Points.Add(pt);
        }

        if (series.View is SideBySideBarSeriesView barView)
        {
            barView.ColorEach = true;
            barView.BarWidth = 0.48;
            barView.FillStyle.FillMode = FillMode.Solid;
        }

        series.LabelsVisibility = DefaultBoolean.True;
        series.Label.Font = AppTheme.BodyBoldFont;
        series.Label.TextColor = AppTheme.NavyDark;
        chart.Series.Add(series);

        if (chart.Diagram is XYDiagram diagram)
        {
            diagram.DefaultPane.BorderVisible = false;
            diagram.DefaultPane.BackColor = AppTheme.CardBg;
            diagram.AxisY.NumericScaleOptions.GridSpacing = 1;
            diagram.AxisY.NumericScaleOptions.AutoGrid = false;
            diagram.AxisY.GridLines.Color = AppTheme.SurfaceBg;
            diagram.AxisX.Label.Font = AppTheme.BodyBoldFont;
            diagram.AxisX.Label.TextColor = AppTheme.Anthracite;
            diagram.AxisY.Label.Font = AppTheme.CaptionFont;
            diagram.AxisY.Label.TextColor = AppTheme.SlateMuted;
        }

        contentHost.Controls.Add(chart);
        return card;
    }

    private Panel BuildAlertsCard(
        IReadOnlyList<Finding> findings,
        IReadOnlyList<Inspection> inspections,
        IReadOnlyDictionary<int, Vehicle> vehicles)
    {
        var (card, contentHost, _) = CreateCard("Önemli Bulgular & Aksiyon Bekleyenler", "Çift tıklayarak ilgili ekspertize gidin", new Padding(0));

        if (findings.Count == 0)
        {
            var empty = new LabelControl
            {
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None,
                Text = "Henüz kritik veya dikkat seviyesinde kayıtlı bulgu bulunmuyor.\nYeni ekspertiz başlatabilir veya üst çubuktan örnek veri yükleyebilirsiniz."
            };
            empty.Appearance.Font = AppTheme.BodyFont;
            empty.Appearance.ForeColor = AppTheme.SlateMuted;
            empty.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            empty.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            empty.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            empty.Appearance.Options.UseFont = true;
            empty.Appearance.Options.UseForeColor = true;
            empty.Appearance.Options.UseTextOptions = true;
            contentHost.Controls.Add(empty);
            return card;
        }

        var inspectionLookup = inspections.ToDictionary(i => i.Id);
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.OptionsFind.AlwaysVisible = false;
        view.RowHeight = 34;

        var rows = findings.Select(f =>
        {
            inspectionLookup.TryGetValue(f.InspectionId, out var insp);
            Vehicle? veh = insp != null && vehicles.TryGetValue(insp.VehicleId, out var v) ? v : null;
            return new FindingRow(f.InspectionId, f.Severity, veh?.Plate ?? $"#{f.InspectionId}", f.RelatedPart, f.Description);
        }).ToList();

        grid.DataSource = rows;
        view.PopulateColumns();
        if (view.Columns[nameof(FindingRow.InspectionId)] != null) view.Columns[nameof(FindingRow.InspectionId)].Visible = false;
        if (view.Columns[nameof(FindingRow.Severity)] != null) { view.Columns[nameof(FindingRow.Severity)].Caption = "Seviye"; view.Columns[nameof(FindingRow.Severity)].Width = 86; }
        if (view.Columns[nameof(FindingRow.Plate)] != null) { view.Columns[nameof(FindingRow.Plate)].Caption = "Plaka"; view.Columns[nameof(FindingRow.Plate)].Width = 96; }
        if (view.Columns[nameof(FindingRow.Part)] != null) view.Columns[nameof(FindingRow.Part)].Caption = "Parça / Sistem";
        if (view.Columns[nameof(FindingRow.Description)] != null) view.Columns[nameof(FindingRow.Description)].Caption = "Özet";

        view.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(FindingRow.Severity) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(FindingRow.Severity))
            {
                var (bg, fg) = AppTheme.GetStatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
            else if (e.Column.FieldName == nameof(FindingRow.Plate))
            {
                e.Appearance.Font = AppTheme.BodyBoldFont;
                e.Appearance.ForeColor = AppTheme.NavyDark;
            }
        };

        view.DoubleClick += (_, _) =>
        {
            if (view.GetFocusedRow() is FindingRow row)
                onOpenInspection(row.InspectionId);
        };

        contentHost.Controls.Add(grid);
        return card;
    }

    private Panel BuildRecentInspectionsCard(
        IReadOnlyList<Inspection> inspections,
        IReadOnlyDictionary<int, Vehicle> vehicles,
        IReadOnlyDictionary<int, Customer> customers)
    {
        var (card, contentHost, rightActions) = CreateCard("Son Ekspertiz İşlemleri", "Detayları açmak için satıra çift tıklayın", new Padding(0));

        var btnAll = new SimpleButton { Text = "Tüm Ekspertizler", Width = 140, Margin = new Padding(8, 0, 0, 0) };
        AppTheme.StyleSecondaryButton(btnAll);
        btnAll.Click += (_, _) => onShowAllInspections();

        var btnNew = new SimpleButton { Text = "＋ Yeni Ekspertiz", Width = 146, Margin = new Padding(8, 0, 0, 0) };
        AppTheme.StylePrimaryButton(btnNew);
        btnNew.Click += (_, _) => onNewInspection();

        rightActions.Controls.Add(btnAll);
        rightActions.Controls.Add(btnNew);

        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);

        var rows = inspections.Take(12).Select(i =>
        {
            vehicles.TryGetValue(i.VehicleId, out var v);
            Customer? c = v != null && customers.TryGetValue(v.CustomerId, out var cust) ? cust : null;
            return new InspectionSummaryRow(
                i.Id,
                i.ReportCode,
                v?.Plate ?? "—",
                v?.FullName ?? "—",
                c?.Name ?? "—",
                i.Package,
                string.IsNullOrWhiteSpace(i.Technician) ? "—" : i.Technician,
                i.Status,
                DateTime.TryParse(i.Date, out var dt) ? dt.ToString("dd.MM.yyyy HH:mm") : i.Date);
        }).ToList();

        grid.DataSource = rows;
        view.PopulateColumns();
        if (view.Columns[nameof(InspectionSummaryRow.Id)] != null) view.Columns[nameof(InspectionSummaryRow.Id)].Visible = false;
        if (view.Columns[nameof(InspectionSummaryRow.ReportCode)] != null) view.Columns[nameof(InspectionSummaryRow.ReportCode)].Caption = "Rapor No";
        if (view.Columns[nameof(InspectionSummaryRow.Plate)] != null) view.Columns[nameof(InspectionSummaryRow.Plate)].Caption = "Plaka";
        if (view.Columns[nameof(InspectionSummaryRow.Vehicle)] != null) view.Columns[nameof(InspectionSummaryRow.Vehicle)].Caption = "Araç";
        if (view.Columns[nameof(InspectionSummaryRow.Customer)] != null) view.Columns[nameof(InspectionSummaryRow.Customer)].Caption = "Müşteri";
        if (view.Columns[nameof(InspectionSummaryRow.Package)] != null) view.Columns[nameof(InspectionSummaryRow.Package)].Caption = "Paket";
        if (view.Columns[nameof(InspectionSummaryRow.Technician)] != null) view.Columns[nameof(InspectionSummaryRow.Technician)].Caption = "Teknisyen";
        if (view.Columns[nameof(InspectionSummaryRow.Status)] != null) view.Columns[nameof(InspectionSummaryRow.Status)].Caption = "Durum";
        if (view.Columns[nameof(InspectionSummaryRow.Date)] != null) view.Columns[nameof(InspectionSummaryRow.Date)].Caption = "Tarih";
        view.BestFitColumns();

        view.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(InspectionSummaryRow.Status) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(InspectionSummaryRow.Status))
            {
                var (bg, fg) = AppTheme.GetStatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
            else if (e.Column.FieldName == nameof(InspectionSummaryRow.Plate))
            {
                e.Appearance.Font = AppTheme.BodyBoldFont;
                e.Appearance.ForeColor = AppTheme.NavyDark;
            }
        };

        view.DoubleClick += (_, _) =>
        {
            if (view.GetFocusedRow() is InspectionSummaryRow row)
                onOpenInspection(row.Id);
        };

        contentHost.Controls.Add(grid);
        return card;
    }

    private static (Panel Card, Panel ContentHost, FlowLayoutPanel RightActions) CreateCard(string title, string subtitle, Padding margin)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CardBg,
            Margin = margin,
            Padding = new Padding(14)
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = AppTheme.CardBg, Padding = new Padding(0, 0, 0, 8) };
        var titlePanel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        var rightActions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = AppTheme.CardBg, Padding = new Padding(8, 2, 0, 0) };

        var lblTitle = new LabelControl { Text = title, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 22 };
        lblTitle.Appearance.Font = AppTheme.SectionTitleFont;
        lblTitle.Appearance.ForeColor = AppTheme.NavyDark;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;

        var lblSub = new LabelControl { Text = subtitle, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = AppTheme.SlateMuted;
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;

        titlePanel.Controls.Add(lblSub);
        titlePanel.Controls.Add(lblTitle);

        header.Controls.Add(titlePanel);
        header.Controls.Add(rightActions);
        titlePanel.BringToFront();

        var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        card.Controls.Add(contentHost);
        card.Controls.Add(header);
        contentHost.BringToFront();
        AppTheme.ApplyBorder(card);

        return (card, contentHost, rightActions);
    }

    private sealed record FindingRow(int InspectionId, string Severity, string Plate, string Part, string Description);
    private sealed record InspectionSummaryRow(int Id, string ReportCode, string Plate, string Vehicle, string Customer, string Package, string Technician, string Status, string Date);
}
