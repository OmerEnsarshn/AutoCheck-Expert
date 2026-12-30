using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Dialogs;
using AutoCheckExpert.UI.Pages;
using AutoCheckExpert.UI.Theme;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert;

public sealed class MainForm : XtraForm
{
    private readonly IAutoCheckRepository repository;
    private readonly CustomerService customerService;
    private readonly VehicleService vehicleService;
    private readonly InspectionService inspectionService;
    private readonly IReportSummaryService summaryService;
    private readonly BackupService backupService;
    private readonly System.Windows.Forms.Timer autoBackupTimer = new();

    private readonly Panel workspace = new() { Dock = DockStyle.Fill, BackColor = AppTheme.SurfaceBg, Padding = new Padding(20, 16, 20, 18) };
    private readonly AccordionControl navigation = new() { Dock = DockStyle.Fill };
    private readonly LabelControl lblPageTitle = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 34 };
    private readonly LabelControl lblPageSub = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
    private readonly FlowLayoutPanel actionBar = new() { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Padding = new Padding(12, 16, 0, 0), BackColor = AppTheme.CardBg };
    private readonly LabelControl lblDbStatus = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.None, Height = 52, Padding = new Padding(16, 10, 12, 10) };

    private readonly Dictionary<string, AccordionControlElement> navItems = new(StringComparer.Ordinal);
    private int currentId;

    public MainForm(
        IAutoCheckRepository repository,
        CustomerService customerService,
        VehicleService vehicleService,
        InspectionService inspectionService,
        IReportSummaryService reportSummaryService,
        BackupService backupService)
    {
        this.repository = repository;
        this.customerService = customerService;
        this.vehicleService = vehicleService;
        this.inspectionService = inspectionService;
        summaryService = reportSummaryService;
        this.backupService = backupService;

        var profile = inspectionService.GetBusinessProfile();
        if (!string.IsNullOrWhiteSpace(profile.DefaultTechnician))
            CurrentUserContext.UserName = profile.DefaultTechnician;

        Text = "AutoCheck Expert | Oto Ekspertiz ve Araç Raporlama Sistemi";
        MinimumSize = new Size(1120, 720);
        Size = new Size(1440, 880);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = AppTheme.SurfaceBg;

        var side = BuildSidebar();
        var topBar = BuildTopBar();

        // WinForms Dock sırası: önce Fill, sonra Top, sonra Left (Fill en önde olmalı)
        Controls.Add(workspace);
        Controls.Add(topBar);
        Controls.Add(side);
        workspace.BringToFront();

        autoBackupTimer.Tick += (_, _) => RunAutomaticBackupTick();
        ConfigureAutoBackupTimer();

        ShowDashboard();
    }

    private void ConfigureAutoBackupTimer()
    {
        autoBackupTimer.Stop();
        var profile = inspectionService.GetBusinessProfile();
        if (profile.AutoBackupEnabled && repository.Options.Provider == DatabaseProviderType.Sqlite)
        {
            int minutes = Math.Max(5, profile.AutoBackupIntervalMinutes);
            autoBackupTimer.Interval = minutes * 60 * 1000;
            autoBackupTimer.Start();
        }
    }

    private void RunAutomaticBackupTick()
    {
        try
        {
            backupService.CreateBackup(isAutomatic: true);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                $"Otomatik veritabanı yedeklemesi başarısız oldu:\n{ex.Message}\n\nYedekleme klasörünü İşletme Ayarları ekranından kontrol edebilirsiniz.",
                "Otomatik Yedekleme Uyarısı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private Panel BuildSidebar()
    {
        var side = new Panel { Dock = DockStyle.Left, Width = 244, BackColor = AppTheme.NavyDark };

        var brandPanel = new Panel { Dock = DockStyle.Top, Height = 86, BackColor = AppTheme.NavyDark, Padding = new Padding(18, 16, 16, 12) };
        var lblBrand = new LabelControl { Text = "AutoCheck Expert", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 30 };
        lblBrand.Appearance.Font = new Font("Segoe UI Semibold", 14f, FontStyle.Bold);
        lblBrand.Appearance.ForeColor = Color.White;
        lblBrand.Appearance.Options.UseFont = true;
        lblBrand.Appearance.Options.UseForeColor = true;

        var lblTag = new LabelControl { Text = "OTO EKSPERTİZ OTOMASYONU", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        lblTag.Appearance.Font = new Font("Segoe UI Semibold", 7.8f, FontStyle.Bold);
        lblTag.Appearance.ForeColor = Color.FromArgb(147, 197, 253);
        lblTag.Appearance.Options.UseFont = true;
        lblTag.Appearance.Options.UseForeColor = true;

        var brandLine = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.NavyBorder };
        brandPanel.Controls.Add(lblTag);
        brandPanel.Controls.Add(lblBrand);
        brandPanel.Controls.Add(brandLine);

        // KRİTİK: WXI açık teması AccordionControl arka planını beyaza boyamasın diye Flat + koyu lacivert sabitlenir
        navigation.LookAndFeel.UseDefaultLookAndFeel = false;
        navigation.LookAndFeel.Style = LookAndFeelStyle.Flat;
        navigation.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        navigation.ViewType = AccordionControlViewType.Standard;
        navigation.ScrollBarMode = ScrollBarMode.Auto;
        navigation.BackColor = AppTheme.NavyDark;
        navigation.Appearance.AccordionControl.BackColor = AppTheme.NavyDark;
        navigation.Appearance.AccordionControl.ForeColor = Color.White;
        navigation.Appearance.AccordionControl.Options.UseBackColor = true;
        navigation.Appearance.AccordionControl.Options.UseForeColor = true;

        var grpOps = AddNavGroup("OPERASYON");
        AddNavItem(grpOps, "dashboard", "▦   Dashboard", ShowDashboard);
        AddNavItem(grpOps, "inspections", "☷   Ekspertizler", ShowInspections);
        AddNavItem(grpOps, "new", "＋  Yeni Ekspertiz", () => Guard(() => NewInspection()));

        var grpRecords = AddNavGroup("KAYIT YÖNETİMİ");
        AddNavItem(grpRecords, "customers", "◉   Müşteriler", ShowCustomers);
        AddNavItem(grpRecords, "vehicles", "◈   Araçlar", ShowVehicles);

        var grpReports = AddNavGroup("RAPOR & SİSTEM");
        AddNavItem(grpReports, "reports", "▤   Raporlar", ShowInspections);
        AddNavItem(grpReports, "verify", "✓   Rapor Doğrulama", ShowReportVerification);
        AddNavItem(grpReports, "audit", "◷   İşlem Geçmişi", ShowAuditLog);
        AddNavItem(grpReports, "settings", "⚙   İşletme Ayarları", ShowBusinessSettings);

        lblDbStatus.Text = $"●  {repository.StorageDescription}";
        lblDbStatus.Appearance.Font = new Font("Segoe UI", 8.2f);
        lblDbStatus.Appearance.ForeColor = Color.FromArgb(191, 219, 254);
        lblDbStatus.Appearance.BackColor = Color.FromArgb(10, 20, 34);
        lblDbStatus.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblDbStatus.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        lblDbStatus.Appearance.Options.UseFont = true;
        lblDbStatus.Appearance.Options.UseForeColor = true;
        lblDbStatus.Appearance.Options.UseBackColor = true;
        lblDbStatus.Appearance.Options.UseTextOptions = true;

        var bottomLine = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.NavyBorder };

        side.Controls.Add(navigation);
        side.Controls.Add(bottomLine);
        side.Controls.Add(lblDbStatus);
        side.Controls.Add(brandPanel);
        navigation.BringToFront();
        return side;
    }

    private AccordionControlElement AddNavGroup(string caption)
    {
        var group = new AccordionControlElement { Text = caption, Style = ElementStyle.Group, Expanded = true };
        group.Appearance.Normal.BackColor = AppTheme.NavyDark;
        group.Appearance.Normal.ForeColor = Color.FromArgb(148, 163, 184);
        group.Appearance.Normal.Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold);
        group.Appearance.Normal.Options.UseBackColor = true;
        group.Appearance.Normal.Options.UseForeColor = true;
        group.Appearance.Normal.Options.UseFont = true;

        group.Appearance.Hovered.BackColor = AppTheme.NavyDark;
        group.Appearance.Hovered.ForeColor = Color.FromArgb(203, 213, 225);
        group.Appearance.Hovered.Options.UseBackColor = true;
        group.Appearance.Hovered.Options.UseForeColor = true;

        navigation.Elements.Add(group);
        return group;
    }

    private void AddNavItem(AccordionControlElement group, string key, string title, Action action)
    {
        var item = new AccordionControlElement { Text = title, Style = ElementStyle.Item, Height = 38 };
        ApplyNavItemStyle(item, active: false);
        item.Click += (_, _) => action();
        group.Elements.Add(item);
        navItems[key] = item;
    }

    private void SetActiveNav(string key)
    {
        foreach (var (k, el) in navItems)
            ApplyNavItemStyle(el, active: k == key);
        navigation.Invalidate();
    }

    private static void ApplyNavItemStyle(AccordionControlElement item, bool active)
    {
        item.Appearance.Normal.BackColor = active ? AppTheme.AccentBlue : AppTheme.NavyDark;
        item.Appearance.Normal.ForeColor = active ? Color.White : Color.FromArgb(226, 232, 240);
        item.Appearance.Normal.Font = AppTheme.BodyBoldFont;
        item.Appearance.Normal.Options.UseBackColor = true;
        item.Appearance.Normal.Options.UseForeColor = true;
        item.Appearance.Normal.Options.UseFont = true;

        item.Appearance.Hovered.BackColor = active ? AppTheme.AccentBlueHover : AppTheme.NavyMid;
        item.Appearance.Hovered.ForeColor = Color.White;
        item.Appearance.Hovered.Options.UseBackColor = true;
        item.Appearance.Hovered.Options.UseForeColor = true;

        item.Appearance.Pressed.BackColor = AppTheme.AccentBlue;
        item.Appearance.Pressed.ForeColor = Color.White;
        item.Appearance.Pressed.Options.UseBackColor = true;
        item.Appearance.Pressed.Options.UseForeColor = true;
    }

    private Panel BuildTopBar()
    {
        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = AppTheme.CardBg,
            Padding = new Padding(22, 12, 20, 10)
        };

        var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        lblPageTitle.Appearance.Font = AppTheme.PageTitleFont;
        lblPageTitle.Appearance.ForeColor = AppTheme.NavyDark;
        lblPageTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblPageTitle.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lblPageTitle.Appearance.Options.UseFont = true;
        lblPageTitle.Appearance.Options.UseForeColor = true;
        lblPageTitle.Appearance.Options.UseTextOptions = true;

        lblPageSub.Appearance.Font = AppTheme.CaptionFont;
        lblPageSub.Appearance.ForeColor = AppTheme.SlateMuted;
        lblPageSub.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblPageSub.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lblPageSub.Appearance.Options.UseFont = true;
        lblPageSub.Appearance.Options.UseForeColor = true;
        lblPageSub.Appearance.Options.UseTextOptions = true;

        titleStack.Controls.Add(lblPageSub);
        titleStack.Controls.Add(lblPageTitle);

        topBar.Controls.Add(titleStack);
        topBar.Controls.Add(actionBar);
        titleStack.BringToFront();

        topBar.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderColor);
            e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
        };
        return topBar;
    }

    private void SetPage(string navKey, string title, string subtitle)
    {
        SetActiveNav(navKey);
        workspace.SuspendLayout();
        workspace.Controls.Clear();
        actionBar.Controls.Clear();
        lblPageTitle.Text = title;
        lblPageSub.Text = subtitle;
        workspace.ResumeLayout();
    }

    private SimpleButton AddAction(string text, Action action, bool primary = false, bool danger = false, int width = 152)
    {
        var btn = new SimpleButton { Text = text, Width = width, Margin = new Padding(8, 0, 0, 0) };
        if (primary) AppTheme.StylePrimaryButton(btn);
        else if (danger) AppTheme.StyleDangerButton(btn);
        else AppTheme.StyleSecondaryButton(btn);
        btn.Click += (_, _) => Guard(action);
        actionBar.Controls.Add(btn);
        return btn;
    }

    private static void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { XtraMessageBox.Show(ex.Message, "İşlem Tamamlanamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    public void ShowDashboard()
    {
        SetPage("dashboard", "Operasyon Merkezi", "Günlük ekspertiz durumu, kritik bulgular ve son işlemler");
        if (!inspectionService.HasSampleData())
            AddAction("Örnek Veri Yükle", () => { inspectionService.SeedSampleData(); ShowDashboard(); }, width: 150);
        else
            AddAction("Örnek Verileri Temizle", () => { inspectionService.ClearSampleData(); ShowDashboard(); }, danger: true, width: 176);

        AddAction("＋ Yeni Ekspertiz", () => NewInspection(), primary: true, width: 158);

        var page = new DashboardPage(
            inspectionService,
            customerService,
            vehicleService,
            OpenInspection,
            () => Guard(() => NewInspection()),
            ShowInspections);
        workspace.Controls.Add(page);
    }

    public void ShowCustomers()
    {
        SetPage("customers", "Müşteri Yönetimi", "Müşteri kayıtları, iletişim bilgileri, araç bağlantıları ve ekspertiz geçmişi");
        var page = new CustomersPage(customerService, vehicleService, inspectionService, OpenInspection, () => { });
        AddAction("Düzenle", page.EditSelected, width: 108);
        AddAction("Sil", page.DeleteSelected, danger: true, width: 88);
        AddAction("＋ Yeni Müşteri", page.AddNewCustomer, primary: true, width: 154);
        workspace.Controls.Add(page);
    }

    public void ShowVehicles()
    {
        SetPage("vehicles", "Araç Yönetimi", "Araç teknik kayıtları, müşteri eşleştirmeleri ve araç bazlı ekspertiz geçmişi");
        var page = new VehiclesPage(
            vehicleService,
            customerService,
            inspectionService,
            OpenInspection,
            vehicleId => Guard(() => NewInspection(vehicleId)),
            () => { });

        AddAction("Düzenle", page.EditSelected, width: 108);
        AddAction("Sil", page.DeleteSelected, danger: true, width: 88);
        AddAction("＋ Yeni Araç", page.AddNewVehicle, primary: true, width: 148);
        workspace.Controls.Add(page);
    }

    public void ShowInspections()
    {
        SetPage("inspections", "Ekspertiz Kayıtları", "Tüm ekspertiz işlemlerini arayın, detayını açın veya yönetin");
        var inspections = inspectionService.GetAll();
        var vehicles = vehicleService.GetAll().ToDictionary(v => v.Id);
        var customers = customerService.GetAll().ToDictionary(c => c.Id);

        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);

        var rows = inspections.Select(i =>
        {
            vehicles.TryGetValue(i.VehicleId, out var v);
            Customer? c = v != null && customers.TryGetValue(v.CustomerId, out var cust) ? cust : null;
            return new InspectionListRow(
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
        if (view.Columns[nameof(InspectionListRow.Id)] != null) view.Columns[nameof(InspectionListRow.Id)].Visible = false;
        if (view.Columns[nameof(InspectionListRow.ReportCode)] != null) view.Columns[nameof(InspectionListRow.ReportCode)].Caption = "Rapor No";
        if (view.Columns[nameof(InspectionListRow.Plate)] != null) view.Columns[nameof(InspectionListRow.Plate)].Caption = "Plaka";
        if (view.Columns[nameof(InspectionListRow.Vehicle)] != null) view.Columns[nameof(InspectionListRow.Vehicle)].Caption = "Araç";
        if (view.Columns[nameof(InspectionListRow.Customer)] != null) view.Columns[nameof(InspectionListRow.Customer)].Caption = "Müşteri";
        if (view.Columns[nameof(InspectionListRow.Package)] != null) view.Columns[nameof(InspectionListRow.Package)].Caption = "Paket";
        if (view.Columns[nameof(InspectionListRow.Technician)] != null) view.Columns[nameof(InspectionListRow.Technician)].Caption = "Teknisyen";
        if (view.Columns[nameof(InspectionListRow.Status)] != null) view.Columns[nameof(InspectionListRow.Status)].Caption = "Durum";
        if (view.Columns[nameof(InspectionListRow.Date)] != null) view.Columns[nameof(InspectionListRow.Date)].Caption = "Tarih";
        view.BestFitColumns();

        view.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(InspectionListRow.Status) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(InspectionListRow.Status))
            {
                var (bg, fg) = AppTheme.GetStatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
            else if (e.Column.FieldName == nameof(InspectionListRow.Plate))
            {
                e.Appearance.Font = AppTheme.BodyBoldFont;
                e.Appearance.ForeColor = AppTheme.NavyDark;
            }
        };

        view.DoubleClick += (_, _) =>
        {
            if (view.GetFocusedRow() is InspectionListRow row)
                Guard(() => OpenInspection(row.Id));
        };

        AddAction("Seçiliyi Aç", () =>
        {
            if (view.GetFocusedRow() is InspectionListRow row) OpenInspection(row.Id);
        }, width: 118);

        AddAction("Sil", () =>
        {
            if (view.GetFocusedRow() is InspectionListRow row &&
                XtraMessageBox.Show($"{row.ReportCode} ({row.Plate}) ekspertiz kaydı silinsin mi?", "Ekspertiz Silme", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                inspectionService.Delete(row.Id);
                ShowInspections();
            }
        }, danger: true, width: 88);

        AddAction("＋ Yeni Ekspertiz", () => NewInspection(), primary: true, width: 158);

        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(12) };
        card.Controls.Add(grid);
        AppTheme.ApplyBorder(card);
        workspace.Controls.Add(card);
    }

    private void NewInspection(int? preselectedVehicleId = null)
    {
        var vehicles = vehicleService.GetAll();
        if (vehicles.Count == 0)
            throw new InvalidOperationException("Önce müşteri ve araç kaydı oluşturun.");
        var customers = customerService.GetAll();
        var profile = inspectionService.GetBusinessProfile();

        using var dlg = new XtraForm
        {
            Text = "Yeni Ekspertiz Oluştur",
            Size = new Size(540, 440),
            MinimumSize = new Size(500, 420),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = AppTheme.CardBg
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = AppTheme.NavyDark, Padding = new Padding(20, 12, 20, 10) };
        var hTitle = new LabelControl { Text = "Yeni Ekspertiz Başlat", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26 };
        hTitle.Appearance.Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
        hTitle.Appearance.ForeColor = Color.White;
        hTitle.Appearance.Options.UseFont = true;
        hTitle.Appearance.Options.UseForeColor = true;
        var hSub = new LabelControl { Text = "Müşteri, araç, paket ve sorumlu teknisyeni seçerek ekspertizi açın.", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        hSub.Appearance.Font = AppTheme.CaptionFont;
        hSub.Appearance.ForeColor = Color.FromArgb(191, 219, 254);
        hSub.Appearance.Options.UseFont = true;
        hSub.Appearance.Options.UseForeColor = true;
        header.Controls.Add(hSub);
        header.Controls.Add(hTitle);

        var customer = new SearchLookUpEdit();
        customer.Properties.DataSource = customers;
        customer.Properties.DisplayMember = nameof(Customer.Name);
        customer.Properties.ValueMember = nameof(Customer.Id);
        customer.Properties.NullText = "Müşteri seçin...";

        var vehicle = new SearchLookUpEdit();
        vehicle.Properties.DisplayMember = nameof(Vehicle.Plate);
        vehicle.Properties.ValueMember = nameof(Vehicle.Id);
        vehicle.Properties.NullText = "Araç seçin...";

        var pkg = new ComboBoxEdit();
        pkg.Properties.Items.AddRange(InspectionCatalog.Packages);
        pkg.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        pkg.SelectedIndex = 2;

        var technician = new TextEdit { Text = profile.DefaultTechnician };
        var info = new LabelControl { AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(10, 8, 10, 8) };
        info.Appearance.BackColor = AppTheme.AccentBlueSoft;
        info.Appearance.ForeColor = AppTheme.NavyDark;
        info.Appearance.Font = AppTheme.BodyBoldFont;
        info.Appearance.Options.UseBackColor = true;
        info.Appearance.Options.UseForeColor = true;
        info.Appearance.Options.UseFont = true;

        void FilterVehicles(int? targetVehicleId = null)
        {
            int id = customer.EditValue is int n ? n : 0;
            var list = vehicles.Where(v => v.CustomerId == id).ToList();
            vehicle.Properties.DataSource = list;
            vehicle.EditValue = targetVehicleId.HasValue && list.Any(v => v.Id == targetVehicleId.Value)
                ? targetVehicleId.Value
                : list.FirstOrDefault()?.Id;
        }

        customer.EditValueChanged += (_, _) => FilterVehicles();
        vehicle.EditValueChanged += (_, _) =>
        {
            var v = vehicles.FirstOrDefault(x => Equals(x.Id, vehicle.EditValue));
            info.Text = v == null
                ? "Bu müşteriye kayıtlı araç bulunmuyor."
                : $"{v.Plate}  ·  {v.Year} {v.Brand} {v.Model}  ·  {v.Mileage:N0} km  ·  {v.FuelType}";
        };

        var layout = new DevExpress.XtraLayout.LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(18, 18, 14, 10);

        void AddRow(string caption, Control ctrl)
        {
            var item = root.AddItem(caption, ctrl);
            item.TextLocation = Locations.Top;
            item.AppearanceItemCaption.Font = AppTheme.BodyBoldFont;
            item.AppearanceItemCaption.ForeColor = AppTheme.Anthracite;
            item.AppearanceItemCaption.Options.UseFont = true;
            item.AppearanceItemCaption.Options.UseForeColor = true;
            item.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 4, 6);
        }

        AddRow("Müşteri *", customer);
        AddRow("Araç *", vehicle);
        AddRow("Ekspertiz Paketi *", pkg);
        AddRow("Sorumlu Teknisyen", technician);
        var infoItem = root.AddItem("", info);
        infoItem.TextVisible = false;
        infoItem.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 8, 4);
        layout.EndUpdate();

        if (preselectedVehicleId.HasValue && vehicles.FirstOrDefault(v => v.Id == preselectedVehicleId.Value) is { } preVeh)
        {
            customer.EditValue = preVeh.CustomerId;
            FilterVehicles(preVeh.Id);
        }
        else
        {
            customer.EditValue = customers.First().Id;
            FilterVehicles();
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = AppTheme.SurfaceBg, Padding = new Padding(18, 11, 18, 11) };
        var start = new SimpleButton { Text = "Ekspertizi Başlat", Width = 155, Dock = DockStyle.Right, DialogResult = DialogResult.OK };
        var cancel = new SimpleButton { Text = "Vazgeç", Width = 96, Dock = DockStyle.Right, DialogResult = DialogResult.Cancel };
        AppTheme.StylePrimaryButton(start);
        AppTheme.StyleSecondaryButton(cancel);
        footer.Controls.Add(cancel);
        footer.Controls.Add(new Panel { Width = 10, Dock = DockStyle.Right });
        footer.Controls.Add(start);

        dlg.Controls.Add(layout);
        dlg.Controls.Add(footer);
        dlg.Controls.Add(header);
        layout.BringToFront();
        dlg.AcceptButton = start;
        dlg.CancelButton = cancel;

        if (dlg.ShowDialog(this) == DialogResult.OK && vehicle.EditValue is int vehicleId)
            OpenInspection(inspectionService.StartInspection(vehicleId, pkg.Text, technician.Text));
    }

    public void OpenInspection(int id) => OpenInspection(id, null);

    public void OpenInspection(int id, QualityCheckIssue? navigateToIssue)
    {
        currentId = id;
        var detail = inspectionService.GetDetail(id) ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");

        SetPage(
            "inspections",
            $"Ekspertiz {detail.Inspection.ReportCode} — {detail.Vehicle.Plate}",
            $"{detail.Vehicle.Year} {detail.Vehicle.FullName}  ·  Müşteri: {detail.Customer.Name}  ·  {detail.Inspection.Package} Paket");

        var workspacePage = new InspectionWorkspacePage(repository, inspectionService, id);

        AddAction("✓ Kalite Kontrol", () =>
        {
            workspacePage.CommitAllChanges();
            var qc = inspectionService.RunQualityCheck(id);
            using var dlg = new QualityCheckDialog(detail.Inspection.ReportCode, detail.Inspection.Package, qc, allowFinalizeAction: true);
            var res = dlg.ShowDialog(this);
            if (res == DialogResult.Retry && dlg.SelectedIssueToNavigate != null)
            {
                if (dlg.SelectedIssueToNavigate.TargetArea == QualityTargetArea.AiSummary)
                    ShowReportPreview();
                else
                    workspacePage.NavigateToIssue(dlg.SelectedIssueToNavigate);
            }
            else if (res == DialogResult.OK && dlg.ApprovedToComplete)
            {
                var fresh = inspectionService.GetDetail(id)!;
                var summary = string.IsNullOrWhiteSpace(fresh.Inspection.Summary)
                    ? summaryService.BuildDeterministicSummary(fresh)
                    : fresh.Inspection.Summary;
                var reportNo = inspectionService.CompleteAndSealReport(id, summary);
                XtraMessageBox.Show($"Ekspertiz onaylandı ve QR koduyla mühürlendi.\nRapor No: {reportNo}", "Tamamlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ShowReportPreview();
            }
        }, width: 146);

        AddAction("Kurumsal Rapor & PDF", () => { workspacePage.CommitAllChanges(); ShowReportPreview(); }, width: 170);
        AddAction("Kaydet", () =>
        {
            workspacePage.CommitAllChanges();
            XtraMessageBox.Show("Tüm ekspertiz değişiklikleri kaydedildi.", "Kaydedildi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }, primary: true, width: 108);

        workspace.Controls.Add(workspacePage);

        if (navigateToIssue != null)
        {
            if (navigateToIssue.TargetArea == QualityTargetArea.AiSummary)
                ShowReportPreview();
            else
                workspacePage.NavigateToIssue(navigateToIssue);
        }
    }

    public void ShowReportPreview()
    {
        var detail = inspectionService.GetDetail(currentId) ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");
        SetPage(
            "reports",
            $"Kurumsal Rapor Önizleme — {detail.Inspection.ReportCode}",
            $"{detail.Vehicle.Plate} · {detail.Vehicle.FullName} · QR mühürlü A4 önizleme, yazdırma ve PDF dışa aktarma");

        var page = new ReportPreviewPage(
            inspectionService,
            summaryService,
            currentId,
            issue => OpenInspection(currentId, issue));

        AddAction("← Ekspertize Dön", () => OpenInspection(currentId), width: 148);
        AddAction("Yazdır", page.PrintReport, width: 92);
        AddAction("✓ Onayla & Mühürle", page.CompleteWithQualityCheck, width: 162);
        AddAction("PDF Olarak Kaydet", page.ExportPdf, primary: true, width: 160);

        workspace.Controls.Add(page);
    }

    public void ShowReportVerification()
    {
        SetPage("verify", "Yerel Rapor Doğrulama", "QR kod veya rapor numarası ile çevrimdışı bütünlük doğrulaması");
        var page = new ReportVerificationPage(
            inspectionService,
            vehicleService,
            id => { currentId = id; ShowReportPreview(); });
        workspace.Controls.Add(page);
    }

    public void ShowAuditLog()
    {
        SetPage("audit", "İşlem Geçmişi (Audit Log)", "Salt-okunur sistem ve kayıt değişiklik geçmişi");
        var page = new AuditLogPage(inspectionService);
        AddAction("Yenile", page.Reload, width: 100);
        workspace.Controls.Add(page);
    }

    public void ShowBusinessSettings()
    {
        SetPage("settings", "İşletme Ayarları & Yedekleme", "Firma bilgileri, logo, rapor şablonu, otomatik yedekleme ve geri yükleme");
        var page = new BusinessSettingsPage(
            inspectionService,
            backupService,
            repository,
            ConfigureAutoBackupTimer,
            ShowDashboard);
        AddAction("Ayarları Kaydet", page.SaveSettings, primary: true, width: 152);
        workspace.Controls.Add(page);
    }

    private sealed record InspectionListRow(int Id, string ReportCode, string Plate, string Vehicle, string Customer, string Package, string Technician, string Status, string Date);
}
