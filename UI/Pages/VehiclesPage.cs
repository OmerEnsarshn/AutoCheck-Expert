using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Dialogs;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Pages;

public sealed class VehiclesPage : UserControl
{
    private readonly VehicleService vehicleService;
    private readonly CustomerService customerService;
    private readonly InspectionService inspectionService;
    private readonly Action<int> onOpenInspection;
    private readonly Action<int> onStartInspectionForVehicle;
    private readonly Action onDataChanged;

    private readonly GridControl grid = new() { Dock = DockStyle.Fill };
    private readonly GridView view;
    private readonly Panel detailHost = new() { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(18), AutoScroll = true };
    private FlowLayoutPanel? currentStack;

    private List<VehicleRow> rows = [];
    private Dictionary<int, Vehicle> vehicleMap = [];
    private Dictionary<int, Customer> customerMap = [];
    private Dictionary<int, List<Inspection>> inspectionsByVehicle = [];

    public VehiclesPage(
        VehicleService vehicleService,
        CustomerService customerService,
        InspectionService inspectionService,
        Action<int> onOpenInspection,
        Action<int> onStartInspectionForVehicle,
        Action onDataChanged)
    {
        this.vehicleService = vehicleService;
        this.customerService = customerService;
        this.inspectionService = inspectionService;
        this.onOpenInspection = onOpenInspection;
        this.onStartInspectionForVehicle = onStartInspectionForVehicle;
        this.onDataChanged = onDataChanged;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.FocusedRowChanged += (_, _) => RenderDetail();
        view.DoubleClick += (_, _) => EditSelected();
        detailHost.Resize += (_, _) => SyncDetailWidths();
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(VehicleRow.Plate))
            {
                e.Appearance.Font = AppTheme.BodyBoldFont;
                e.Appearance.ForeColor = AppTheme.NavyDark;
            }
        };

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SurfaceBg
        };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 330, minLeftWidth: 540, minRightWidth: 280, maxRightWidth: 370, maxRightRatio: 0.30);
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

    public void AddNewVehicle()
    {
        var customers = customerService.GetAll();
        if (customers.Count == 0)
        {
            XtraMessageBox.Show("Araç eklemeden önce en az bir müşteri kaydı oluşturmalısınız.", "Müşteri Gerekli", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new VehicleEditDialog(customers);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultVehicle == null) return;

        try
        {
            var id = vehicleService.Save(dlg.ResultVehicle);
            Reload(id);
            onDataChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Araç Kaydedilemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public void EditSelected()
    {
        var selected = GetSelectedVehicle();
        if (selected == null) return;

        using var dlg = new VehicleEditDialog(customerService.GetAll(), selected);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultVehicle == null) return;

        try
        {
            vehicleService.Save(dlg.ResultVehicle);
            Reload(selected.Id);
            onDataChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Araç Güncellenemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public void DeleteSelected()
    {
        var selected = GetSelectedVehicle();
        if (selected == null)
        {
            XtraMessageBox.Show("Lütfen silmek istediğiniz aracı seçin.", "Araç Sil", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (XtraMessageBox.Show(
                $"'{selected.Plate}' plakalı aracı silmek istiyor musunuz?\nBağlı ekspertiz kaydı varsa silme işlemi engellenir.",
                "Araç Silme Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            vehicleService.Delete(selected.Id);
            Reload();
            onDataChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Silme Engellendi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public void Reload(int? focusVehicleId = null)
    {
        var vehicles = vehicleService.GetAll();
        var customers = customerService.GetAll();
        var inspections = inspectionService.GetAll();

        vehicleMap = vehicles.ToDictionary(v => v.Id);
        customerMap = customers.ToDictionary(c => c.Id);
        inspectionsByVehicle = inspections.GroupBy(i => i.VehicleId).ToDictionary(g => g.Key, g => g.ToList());

        rows = vehicles.Select(v =>
        {
            customerMap.TryGetValue(v.CustomerId, out var owner);
            var count = inspectionsByVehicle.GetValueOrDefault(v.Id)?.Count ?? 0;
            return new VehicleRow(
                v.Id,
                v.Plate,
                v.Brand,
                v.Model,
                v.Year,
                $"{v.Mileage:N0} km",
                v.FuelType,
                v.Transmission,
                owner?.Name ?? "—",
                count);
        }).ToList();

        grid.DataSource = rows;
        view.PopulateColumns();
        view.OptionsView.ColumnAutoWidth = true;
        if (view.Columns[nameof(VehicleRow.Id)] != null) view.Columns[nameof(VehicleRow.Id)].Visible = false;
        if (view.Columns[nameof(VehicleRow.Plate)] != null) { var c = view.Columns[nameof(VehicleRow.Plate)]; c.Caption = "Plaka"; c.MinWidth = 92; c.MaxWidth = 118; }
        if (view.Columns[nameof(VehicleRow.Brand)] != null) { var c = view.Columns[nameof(VehicleRow.Brand)]; c.Caption = "Marka"; c.MinWidth = 84; }
        if (view.Columns[nameof(VehicleRow.Model)] != null) { var c = view.Columns[nameof(VehicleRow.Model)]; c.Caption = "Model"; c.MinWidth = 100; }
        if (view.Columns[nameof(VehicleRow.Year)] != null) { var c = view.Columns[nameof(VehicleRow.Year)]; c.Caption = "Yıl"; c.MinWidth = 48; c.MaxWidth = 62; }
        if (view.Columns[nameof(VehicleRow.Mileage)] != null) { var c = view.Columns[nameof(VehicleRow.Mileage)]; c.Caption = "Kilometre"; c.MinWidth = 82; c.MaxWidth = 104; }
        if (view.Columns[nameof(VehicleRow.Fuel)] != null) { var c = view.Columns[nameof(VehicleRow.Fuel)]; c.Caption = "Yakıt"; c.MinWidth = 62; c.MaxWidth = 84; }
        if (view.Columns[nameof(VehicleRow.Transmission)] != null) { var c = view.Columns[nameof(VehicleRow.Transmission)]; c.Caption = "Vites"; c.MinWidth = 68; c.MaxWidth = 96; }
        if (view.Columns[nameof(VehicleRow.Owner)] != null) { var c = view.Columns[nameof(VehicleRow.Owner)]; c.Caption = "Müşteri"; c.MinWidth = 112; }
        if (view.Columns[nameof(VehicleRow.InspectionCount)] != null) { var c = view.Columns[nameof(VehicleRow.InspectionCount)]; c.Caption = "Rapor"; c.MinWidth = 52; c.MaxWidth = 66; }

        if (focusVehicleId.HasValue)
        {
            int idx = rows.FindIndex(r => r.Id == focusVehicleId.Value);
            if (idx >= 0) view.FocusedRowHandle = view.GetRowHandle(idx);
        }

        RenderDetail();
    }

    private Vehicle? GetSelectedVehicle() =>
        view.GetFocusedRow() is VehicleRow row && vehicleMap.TryGetValue(row.Id, out var v) ? v : null;

    private void SyncDetailWidths()
    {
        if (currentStack == null) return;
        int w = Math.Max(220, detailHost.ClientSize.Width - 40);
        foreach (Control ctrl in currentStack.Controls)
        {
            if (ctrl.Tag as string != "keep-width")
                ctrl.Width = w;
        }
    }

    private void RenderDetail()
    {
        detailHost.SuspendLayout();
        detailHost.Controls.Clear();
        currentStack = null;

        var v = GetSelectedVehicle();
        if (v == null)
        {
            var empty = new LabelControl { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Text = "Teknik bilgileri ve ekspertiz geçmişini görmek için bir araç seçin." };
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

        customerMap.TryGetValue(v.CustomerId, out var owner);
        var history = inspectionsByVehicle.GetValueOrDefault(v.Id) ?? [];

        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = AppTheme.CardBg
        };
        currentStack = stack;

        var plateBadge = new LabelControl
        {
            Text = $"  {v.Plate}  ",
            AutoSizeMode = LabelAutoSizeMode.Horizontal,
            Height = 30,
            Padding = new Padding(8, 4, 8, 4),
            Tag = "keep-width"
        };
        plateBadge.Appearance.Font = new Font("Segoe UI Semibold", 11f, FontStyle.Bold);
        plateBadge.Appearance.BackColor = AppTheme.NavyDark;
        plateBadge.Appearance.ForeColor = Color.White;
        plateBadge.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        plateBadge.Appearance.Options.UseFont = true;
        plateBadge.Appearance.Options.UseBackColor = true;
        plateBadge.Appearance.Options.UseForeColor = true;
        plateBadge.Appearance.Options.UseTextOptions = true;

        var lblModel = new LabelControl { Text = $"{v.Year} {v.Brand} {v.Model}", AutoSizeMode = LabelAutoSizeMode.None, Height = 28, Margin = new Padding(0, 8, 0, 12) };
        lblModel.Appearance.Font = new Font("Segoe UI Semibold", 14f, FontStyle.Bold);
        lblModel.Appearance.ForeColor = AppTheme.NavyDark;
        lblModel.Appearance.Options.UseFont = true;
        lblModel.Appearance.Options.UseForeColor = true;

        stack.Controls.Add(plateBadge);
        stack.Controls.Add(lblModel);

        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 14) };
        var btnStart = new SimpleButton { Text = "＋ Ekspertiz Başlat", Width = 144, Margin = new Padding(0, 0, 6, 4) };
        var btnEdit = new SimpleButton { Text = "Düzenle", Width = 84, Margin = new Padding(0, 0, 6, 4) };
        var btnDel = new SimpleButton { Text = "Sil", Width = 62, Margin = new Padding(0, 0, 0, 4) };
        AppTheme.StylePrimaryButton(btnStart);
        AppTheme.StyleSecondaryButton(btnEdit);
        AppTheme.StyleDangerButton(btnDel);
        btnStart.Click += (_, _) => onStartInspectionForVehicle(v.Id);
        btnEdit.Click += (_, _) => EditSelected();
        btnDel.Click += (_, _) => DeleteSelected();
        actions.Controls.Add(btnStart);
        actions.Controls.Add(btnEdit);
        actions.Controls.Add(btnDel);
        stack.Controls.Add(actions);

        stack.Controls.Add(BuildInfoRow("Araç Sahibi", owner == null ? "—" : $"{owner.Name} ({owner.Phone})"));
        stack.Controls.Add(BuildInfoRow("Kilometre / Yakıt / Vites", $"{v.Mileage:N0} km · {v.FuelType} · {v.Transmission}"));
        stack.Controls.Add(BuildInfoRow("Motor", string.IsNullOrWhiteSpace(v.EngineInfo) ? "Belirtilmedi" : v.EngineInfo));
        stack.Controls.Add(BuildInfoRow("Şasi No (VIN)", string.IsNullOrWhiteSpace(v.Vin) ? "Belirtilmedi" : v.Vin));
        stack.Controls.Add(BuildInfoRow("Renk", string.IsNullOrWhiteSpace(v.Color) ? "Belirtilmedi" : v.Color));

        var lblHist = new LabelControl { Text = $"ARAÇ EKSPERTİZ GEÇMİŞİ ({history.Count})", AutoSizeMode = LabelAutoSizeMode.None, Height = 20, Margin = new Padding(0, 14, 0, 6) };
        lblHist.Appearance.Font = AppTheme.CaptionBoldFont;
        lblHist.Appearance.ForeColor = AppTheme.SlateMuted;
        lblHist.Appearance.Options.UseFont = true;
        lblHist.Appearance.Options.UseForeColor = true;
        stack.Controls.Add(lblHist);

        if (history.Count == 0)
        {
            var lblEmpty = new LabelControl { Text = "Bu araç için henüz ekspertiz yapılmamış.", AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
            lblEmpty.Appearance.Font = AppTheme.CaptionFont;
            lblEmpty.Appearance.ForeColor = AppTheme.SlateMuted;
            lblEmpty.Appearance.Options.UseFont = true;
            lblEmpty.Appearance.Options.UseForeColor = true;
            stack.Controls.Add(lblEmpty);
        }
        else
        {
            foreach (var insp in history)
            {
                var dt = DateTime.TryParse(insp.Date, out var parsed) ? parsed.ToString("dd.MM.yyyy HH:mm") : insp.Date;
                var card = new Panel
                {
                    Height = 52,
                    Margin = new Padding(0, 0, 0, 8),
                    BackColor = AppTheme.AccentBlueSoft,
                    Padding = new Padding(12, 7, 12, 7),
                    Cursor = Cursors.Hand
                };
                var l1 = new LabelControl { Text = $"{insp.ReportCode} · {insp.Package} · {AppTheme.FormatStatusBadge(insp.Status)}", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
                l1.Appearance.Font = AppTheme.BodyBoldFont;
                l1.Appearance.ForeColor = AppTheme.NavyDark;
                l1.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
                l1.Appearance.Options.UseFont = true;
                l1.Appearance.Options.UseForeColor = true;
                l1.Appearance.Options.UseTextOptions = true;

                var l2 = new LabelControl { Text = $"{dt} · Teknisyen: {insp.Technician}", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 17 };
                l2.Appearance.Font = AppTheme.CaptionFont;
                l2.Appearance.ForeColor = AppTheme.SlateMuted;
                l2.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
                l2.Appearance.Options.UseFont = true;
                l2.Appearance.Options.UseForeColor = true;
                l2.Appearance.Options.UseTextOptions = true;

                card.Controls.Add(l2);
                card.Controls.Add(l1);
                card.Click += (_, _) => onOpenInspection(insp.Id);
                l1.Click += (_, _) => onOpenInspection(insp.Id);
                l2.Click += (_, _) => onOpenInspection(insp.Id);
                stack.Controls.Add(card);
            }
        }

        detailHost.Controls.Add(stack);
        SyncDetailWidths();
        detailHost.ResumeLayout();
    }

    private static Panel BuildInfoRow(string label, string value)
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

    private sealed record VehicleRow(int Id, string Plate, string Brand, string Model, int Year, string Mileage, string Fuel, string Transmission, string Owner, int InspectionCount);
}
