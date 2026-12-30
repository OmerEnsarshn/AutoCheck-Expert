using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Dialogs;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Pages;

public sealed class CustomersPage : UserControl
{
    private readonly CustomerService customerService;
    private readonly VehicleService vehicleService;
    private readonly InspectionService inspectionService;
    private readonly Action<int> onOpenInspection;
    private readonly Action onDataChanged;

    private readonly GridControl grid = new() { Dock = DockStyle.Fill };
    private readonly GridView view;
    private readonly Panel detailHost = new() { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(18), AutoScroll = true };
    private FlowLayoutPanel? currentStack;

    private List<CustomerRow> rows = [];
    private Dictionary<int, Customer> customerMap = [];
    private Dictionary<int, List<Vehicle>> vehiclesByCustomer = [];
    private Dictionary<int, List<Inspection>> inspectionsByVehicle = [];

    public CustomersPage(
        CustomerService customerService,
        VehicleService vehicleService,
        InspectionService inspectionService,
        Action<int> onOpenInspection,
        Action onDataChanged)
    {
        this.customerService = customerService;
        this.vehicleService = vehicleService;
        this.inspectionService = inspectionService;
        this.onOpenInspection = onOpenInspection;
        this.onDataChanged = onDataChanged;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.FocusedRowChanged += (_, _) => RenderDetail();
        view.DoubleClick += (_, _) => EditSelected();
        detailHost.Resize += (_, _) => SyncDetailWidths();

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SurfaceBg
        };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 330, minLeftWidth: 520, minRightWidth: 280, maxRightWidth: 370, maxRightRatio: 0.30);
        split.Panel1.Padding = new Padding(0, 0, 10, 0);
        split.Panel2.Padding = new Padding(4, 0, 0, 0);

        var leftCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(12) };
        leftCard.Controls.Add(grid);
        AppTheme.ApplyBorder(leftCard);

        var rightCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        rightCard.Controls.Add(detailHost);
        AppTheme.ApplyBorder(rightCard);

        split.Panel1.Controls.Add(leftCard);
        split.Panel2.Controls.Add(rightCard);
        Controls.Add(split);

        Reload();
    }

    public void AddNewCustomer()
    {
        using var dlg = new CustomerEditDialog();
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultCustomer == null) return;

        var id = customerService.Save(dlg.ResultCustomer);
        Reload(id);
        onDataChanged();
    }

    public void EditSelected()
    {
        var selected = GetSelectedCustomer();
        if (selected == null) return;

        using var dlg = new CustomerEditDialog(selected);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultCustomer == null) return;

        customerService.Save(dlg.ResultCustomer);
        Reload(selected.Id);
        onDataChanged();
    }

    public void DeleteSelected()
    {
        var selected = GetSelectedCustomer();
        if (selected == null)
        {
            XtraMessageBox.Show("Lütfen silmek istediğiniz müşteriyi seçin.", "Müşteri Sil", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (XtraMessageBox.Show(
                $"'{selected.Name}' müşterisini silmek istiyor musunuz?\nBağlı araç varsa veri bütünlüğü için silme engellenir.",
                "Müşteri Silme Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            customerService.Delete(selected.Id);
            Reload();
            onDataChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Silme Engellendi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void AddVehicleForCustomer(Customer customer)
    {
        using var dlg = new VehicleEditDialog(customerService.GetAll(), vehicle: null, preselectedCustomerId: customer.Id);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultVehicle == null) return;

        try
        {
            vehicleService.Save(dlg.ResultVehicle);
            Reload(customer.Id);
            onDataChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Araç Kaydedilemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public void Reload(int? focusCustomerId = null)
    {
        var customers = customerService.GetAll();
        var vehicles = vehicleService.GetAll();
        var inspections = inspectionService.GetAll();

        customerMap = customers.ToDictionary(c => c.Id);
        vehiclesByCustomer = vehicles.GroupBy(v => v.CustomerId).ToDictionary(g => g.Key, g => g.ToList());
        inspectionsByVehicle = inspections.GroupBy(i => i.VehicleId).ToDictionary(g => g.Key, g => g.ToList());

        rows = customers.Select(c =>
        {
            var cVehicles = vehiclesByCustomer.GetValueOrDefault(c.Id) ?? [];
            var lastDate = cVehicles
                .SelectMany(v => inspectionsByVehicle.GetValueOrDefault(v.Id) ?? [])
                .OrderByDescending(i => i.Id)
                .Select(i => DateTime.TryParse(i.Date, out var dt) ? dt.ToString("dd.MM.yyyy") : i.Date)
                .FirstOrDefault() ?? "—";

            return new CustomerRow(
                c.Id,
                c.Name,
                c.Phone,
                string.IsNullOrWhiteSpace(c.Email) ? "—" : c.Email,
                string.IsNullOrWhiteSpace(c.Address) ? "—" : c.Address,
                cVehicles.Count,
                lastDate,
                c.IsSample ? "Örnek" : "Gerçek");
        }).ToList();

        grid.DataSource = rows;
        view.PopulateColumns();
        view.OptionsView.ColumnAutoWidth = true;
        if (view.Columns[nameof(CustomerRow.Id)] != null) view.Columns[nameof(CustomerRow.Id)].Visible = false;
        if (view.Columns[nameof(CustomerRow.Name)] != null) { var c = view.Columns[nameof(CustomerRow.Name)]; c.Caption = "Ad Soyad"; c.MinWidth = 135; }
        if (view.Columns[nameof(CustomerRow.Phone)] != null) { var c = view.Columns[nameof(CustomerRow.Phone)]; c.Caption = "Telefon"; c.MinWidth = 112; c.MaxWidth = 140; }
        if (view.Columns[nameof(CustomerRow.Email)] != null) { var c = view.Columns[nameof(CustomerRow.Email)]; c.Caption = "E-posta"; c.MinWidth = 135; }
        if (view.Columns[nameof(CustomerRow.Address)] != null) { var c = view.Columns[nameof(CustomerRow.Address)]; c.Caption = "Adres"; c.MinWidth = 110; }
        if (view.Columns[nameof(CustomerRow.VehicleCount)] != null) { var c = view.Columns[nameof(CustomerRow.VehicleCount)]; c.Caption = "Araç"; c.MinWidth = 48; c.MaxWidth = 64; }
        if (view.Columns[nameof(CustomerRow.LastInspection)] != null) { var c = view.Columns[nameof(CustomerRow.LastInspection)]; c.Caption = "Son Ekspertiz"; c.MinWidth = 88; c.MaxWidth = 110; }
        if (view.Columns[nameof(CustomerRow.RecordType)] != null) { var c = view.Columns[nameof(CustomerRow.RecordType)]; c.Caption = "Kayıt"; c.MinWidth = 58; c.MaxWidth = 76; }

        if (focusCustomerId.HasValue)
        {
            int idx = rows.FindIndex(r => r.Id == focusCustomerId.Value);
            if (idx >= 0) view.FocusedRowHandle = view.GetRowHandle(idx);
        }

        RenderDetail();
    }

    private Customer? GetSelectedCustomer() =>
        view.GetFocusedRow() is CustomerRow row && customerMap.TryGetValue(row.Id, out var c) ? c : null;

    private void SyncDetailWidths()
    {
        if (currentStack == null) return;
        int w = Math.Max(220, detailHost.ClientSize.Width - 40);
        foreach (Control ctrl in currentStack.Controls)
            ctrl.Width = w;
    }

    private void RenderDetail()
    {
        detailHost.SuspendLayout();
        detailHost.Controls.Clear();
        currentStack = null;

        var c = GetSelectedCustomer();
        if (c == null)
        {
            var empty = new LabelControl { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Text = "Detayları görüntülemek için listeden bir müşteri seçin." };
            empty.Appearance.ForeColor = AppTheme.SlateMuted;
            empty.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            empty.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            empty.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            empty.Appearance.Options.UseForeColor = true;
            empty.Appearance.Options.UseTextOptions = true;
            detailHost.Controls.Add(empty);
            detailHost.ResumeLayout();
            return;
        }

        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = AppTheme.CardBg
        };
        currentStack = stack;

        var lblTag = new LabelControl { Text = c.IsSample ? "◉ ÖRNEK MÜŞTERİ PROFİLİ" : "◉ MÜŞTERİ PROFİLİ", AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        lblTag.Appearance.Font = AppTheme.CaptionBoldFont;
        lblTag.Appearance.ForeColor = AppTheme.AccentBlue;
        lblTag.Appearance.Options.UseFont = true;
        lblTag.Appearance.Options.UseForeColor = true;

        var lblName = new LabelControl { Text = c.Name, AutoSizeMode = LabelAutoSizeMode.None, Height = 30, Margin = new Padding(0, 4, 0, 12) };
        lblName.Appearance.Font = new Font("Segoe UI Semibold", 15f, FontStyle.Bold);
        lblName.Appearance.ForeColor = AppTheme.NavyDark;
        lblName.Appearance.Options.UseFont = true;
        lblName.Appearance.Options.UseForeColor = true;

        stack.Controls.Add(lblTag);
        stack.Controls.Add(lblName);

        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 14) };
        var btnAddVeh = new SimpleButton { Text = "＋ Araç Ekle", Width = 114, Margin = new Padding(0, 0, 6, 4) };
        var btnEdit = new SimpleButton { Text = "Düzenle", Width = 88, Margin = new Padding(0, 0, 6, 4) };
        var btnDel = new SimpleButton { Text = "Sil", Width = 66, Margin = new Padding(0, 0, 0, 4) };
        AppTheme.StylePrimaryButton(btnAddVeh);
        AppTheme.StyleSecondaryButton(btnEdit);
        AppTheme.StyleDangerButton(btnDel);
        btnEdit.Click += (_, _) => EditSelected();
        btnAddVeh.Click += (_, _) => AddVehicleForCustomer(c);
        btnDel.Click += (_, _) => DeleteSelected();
        actions.Controls.Add(btnAddVeh);
        actions.Controls.Add(btnEdit);
        actions.Controls.Add(btnDel);
        stack.Controls.Add(actions);

        stack.Controls.Add(BuildInfoLine("Telefon", c.Phone));
        stack.Controls.Add(BuildInfoLine("E-posta", string.IsNullOrWhiteSpace(c.Email) ? "—" : c.Email));
        stack.Controls.Add(BuildInfoLine("Adres", string.IsNullOrWhiteSpace(c.Address) ? "—" : c.Address));
        if (!string.IsNullOrWhiteSpace(c.Note))
            stack.Controls.Add(BuildInfoLine("Not", c.Note));

        var vehicles = vehiclesByCustomer.GetValueOrDefault(c.Id) ?? [];
        stack.Controls.Add(BuildSectionHeading($"KAYITLI ARAÇLAR ({vehicles.Count})"));
        if (vehicles.Count == 0)
            stack.Controls.Add(BuildMutedNote("Bu müşteriye henüz araç kaydedilmemiş."));
        else
            foreach (var v in vehicles)
                stack.Controls.Add(BuildMiniCard($"{v.Plate}  ·  {v.Brand} {v.Model}", $"{v.Year} · {v.Mileage:N0} km · {v.FuelType} · {v.Transmission}"));

        var history = vehicles
            .SelectMany(v => (inspectionsByVehicle.GetValueOrDefault(v.Id) ?? []).Select(i => (Vehicle: v, Inspection: i)))
            .OrderByDescending(x => x.Inspection.Id)
            .ToList();

        stack.Controls.Add(BuildSectionHeading($"EKSPERTİZ GEÇMİŞİ ({history.Count})"));
        if (history.Count == 0)
        {
            stack.Controls.Add(BuildMutedNote("Bu müşteri için henüz ekspertiz kaydı bulunmuyor."));
        }
        else
        {
            foreach (var item in history.Take(8))
            {
                var dt = DateTime.TryParse(item.Inspection.Date, out var parsed) ? parsed.ToString("dd.MM.yyyy") : item.Inspection.Date;
                var card = BuildMiniCard(
                    $"{item.Inspection.ReportCode} · {item.Vehicle.Plate} · {AppTheme.FormatStatusBadge(item.Inspection.Status)}",
                    $"{dt} · {item.Inspection.Package} Paket · {item.Inspection.Technician}",
                    clickable: true);
                card.Click += (_, _) => onOpenInspection(item.Inspection.Id);
                foreach (Control child in card.Controls)
                    child.Click += (_, _) => onOpenInspection(item.Inspection.Id);
                stack.Controls.Add(card);
            }
        }

        detailHost.Controls.Add(stack);
        SyncDetailWidths();
        detailHost.ResumeLayout();
    }

    private static Panel BuildInfoLine(string label, string value)
    {
        var p = new Panel { Height = 48, Margin = new Padding(0, 0, 0, 8), BackColor = AppTheme.SubtleSurface, Padding = new Padding(12, 6, 12, 6) };
        var l1 = new LabelControl { Text = label, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 15 };
        l1.Appearance.Font = AppTheme.CaptionFont;
        l1.Appearance.ForeColor = AppTheme.SlateMuted;
        l1.Appearance.Options.UseFont = true;
        l1.Appearance.Options.UseForeColor = true;

        var l2 = new LabelControl { Text = value, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
        l2.Appearance.Font = AppTheme.BodyBoldFont;
        l2.Appearance.ForeColor = AppTheme.Anthracite;
        l2.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        l2.Appearance.Options.UseFont = true;
        l2.Appearance.Options.UseForeColor = true;
        l2.Appearance.Options.UseTextOptions = true;

        p.Controls.Add(l2);
        p.Controls.Add(l1);
        return p;
    }

    private static LabelControl BuildSectionHeading(string text)
    {
        var lbl = new LabelControl { Text = text, AutoSizeMode = LabelAutoSizeMode.None, Height = 20, Margin = new Padding(0, 14, 0, 6) };
        lbl.Appearance.Font = AppTheme.CaptionBoldFont;
        lbl.Appearance.ForeColor = AppTheme.SlateMuted;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        return lbl;
    }

    private static LabelControl BuildMutedNote(string text)
    {
        var lbl = new LabelControl { Text = text, AutoSizeMode = LabelAutoSizeMode.None, Height = 20, Margin = new Padding(0, 0, 0, 8) };
        lbl.Appearance.Font = AppTheme.CaptionFont;
        lbl.Appearance.ForeColor = AppTheme.SlateMuted;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        return lbl;
    }

    private static Panel BuildMiniCard(string title, string sub, bool clickable = false)
    {
        var p = new Panel
        {
            Height = 52,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = clickable ? AppTheme.AccentBlueSoft : AppTheme.SubtleSurface,
            Padding = new Padding(12, 7, 12, 7),
            Cursor = clickable ? Cursors.Hand : Cursors.Default
        };

        var l1 = new LabelControl { Text = title, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
        l1.Appearance.Font = AppTheme.BodyBoldFont;
        l1.Appearance.ForeColor = AppTheme.NavyDark;
        l1.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        l1.Appearance.Options.UseFont = true;
        l1.Appearance.Options.UseForeColor = true;
        l1.Appearance.Options.UseTextOptions = true;

        var l2 = new LabelControl { Text = sub, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 17 };
        l2.Appearance.Font = AppTheme.CaptionFont;
        l2.Appearance.ForeColor = AppTheme.SlateMuted;
        l2.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        l2.Appearance.Options.UseFont = true;
        l2.Appearance.Options.UseForeColor = true;
        l2.Appearance.Options.UseTextOptions = true;

        p.Controls.Add(l2);
        p.Controls.Add(l1);
        return p;
    }

    private sealed record CustomerRow(int Id, string Name, string Phone, string Email, string Address, int VehicleCount, string LastInspection, string RecordType);
}
