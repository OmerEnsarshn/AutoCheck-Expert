using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;

namespace AutoCheckExpert.UI.Dialogs;

public sealed class VehicleEditDialog : XtraForm
{
    private readonly Vehicle? existing;
    private readonly SearchLookUpEdit lkpCustomer = new();
    private readonly TextEdit txtPlate = new();
    private readonly TextEdit txtBrand = new();
    private readonly TextEdit txtModel = new();
    private readonly SpinEdit spnYear = new();
    private readonly SpinEdit spnMileage = new();
    private readonly ComboBoxEdit cmbFuel = new();
    private readonly ComboBoxEdit cmbTransmission = new();
    private readonly TextEdit txtEngine = new();
    private readonly TextEdit txtVin = new();
    private readonly TextEdit txtColor = new();

    public Vehicle? ResultVehicle { get; private set; }

    public VehicleEditDialog(IReadOnlyList<Customer> customers, Vehicle? vehicle = null, int? preselectedCustomerId = null)
    {
        existing = vehicle;
        Text = vehicle == null ? "Yeni Araç Kaydı" : $"Araç Düzenle — {vehicle.Plate}";
        Size = new Size(680, 520);
        MinimumSize = new Size(620, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CardBg;

        var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = AppTheme.NavyDark, Padding = new Padding(20, 12, 20, 10) };
        var lblTitle = new LabelControl { Text = vehicle == null ? "Yeni Araç Ekle" : $"{vehicle.Plate} · {vehicle.FullName}", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26 };
        lblTitle.Appearance.Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
        lblTitle.Appearance.ForeColor = Color.White;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;
        var lblSub = new LabelControl { Text = "Araç kimlik, teknik özellik ve müşteri eşleştirme bilgilerini girin.", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = Color.FromArgb(191, 207, 226);
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;
        header.Controls.Add(lblSub);
        header.Controls.Add(lblTitle);

        ConfigureEditors(customers, vehicle, preselectedCustomerId);

        var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DevExpress.Utils.DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(18, 18, 14, 10);

        AddField(root, "Müşteri *", lkpCustomer);

        var row1 = AddPair(root, "Plaka *", txtPlate, "Renk", txtColor);
        var row2 = AddPair(root, "Marka *", txtBrand, "Model *", txtModel);
        var row3 = AddPair(root, "Model Yılı *", spnYear, "Kilometre *", spnMileage);
        var row4 = AddPair(root, "Yakıt Tipi", cmbFuel, "Vites", cmbTransmission);
        var row5 = AddPair(root, "Motor Bilgisi", txtEngine, "Şasi No (VIN - 17 Hane)", txtVin);
        _ = (row1, row2, row3, row4, row5);

        layout.EndUpdate();

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = AppTheme.SurfaceBg, Padding = new Padding(18, 12, 18, 12) };
        var btnSave = new SimpleButton { Text = "Kaydet", Width = 125, Dock = DockStyle.Right };
        var btnCancel = new SimpleButton { Text = "Vazgeç", Width = 100, Dock = DockStyle.Right, DialogResult = DialogResult.Cancel };
        var spacer = new Panel { Width = 10, Dock = DockStyle.Right };

        AppTheme.StylePrimaryButton(btnSave);
        AppTheme.StyleSecondaryButton(btnCancel);
        btnSave.Click += (_, _) => OnSave();

        footer.Controls.Add(btnCancel);
        footer.Controls.Add(spacer);
        footer.Controls.Add(btnSave);

        Controls.Add(layout);
        Controls.Add(footer);
        Controls.Add(header);

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void ConfigureEditors(IReadOnlyList<Customer> customers, Vehicle? vehicle, int? preselectedCustomerId)
    {
        lkpCustomer.Properties.DataSource = customers.ToList();
        lkpCustomer.Properties.DisplayMember = nameof(Customer.Name);
        lkpCustomer.Properties.ValueMember = nameof(Customer.Id);
        lkpCustomer.Properties.NullText = "Müşteri seçin veya arayın...";
        lkpCustomer.Properties.PopupView.PopulateColumns(customers);
        foreach (DevExpress.XtraGrid.Columns.GridColumn col in lkpCustomer.Properties.PopupView.Columns)
        {
            col.Visible = col.FieldName is nameof(Customer.Name) or nameof(Customer.Phone) or nameof(Customer.Address);
            if (col.FieldName == nameof(Customer.Name)) col.Caption = "Ad Soyad";
            if (col.FieldName == nameof(Customer.Phone)) col.Caption = "Telefon";
            if (col.FieldName == nameof(Customer.Address)) col.Caption = "Adres";
        }

        txtPlate.Properties.CharacterCasing = CharacterCasing.Upper;
        txtPlate.Properties.NullValuePrompt = "Örn. 34 ABC 123";
        txtBrand.Properties.NullValuePrompt = "Örn. BMW";
        txtModel.Properties.NullValuePrompt = "Örn. 320i M Sport";
        txtEngine.Properties.NullValuePrompt = "Örn. 2.0 TwinPower Turbo";
        txtVin.Properties.CharacterCasing = CharacterCasing.Upper;
        txtVin.Properties.MaxLength = 17;
        txtVin.Properties.NullValuePrompt = "17 karakterli şasi numarası (isteğe bağlı)";
        txtColor.Properties.NullValuePrompt = "Örn. Mineral Gri";

        spnYear.Properties.IsFloatValue = false;
        spnYear.Properties.MinValue = 1950;
        spnYear.Properties.MaxValue = DateTime.Now.Year + 1;
        spnYear.EditValue = vehicle?.Year ?? DateTime.Now.Year;

        spnMileage.Properties.IsFloatValue = false;
        spnMileage.Properties.MinValue = 0;
        spnMileage.Properties.MaxValue = 5_000_000;
        spnMileage.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        spnMileage.Properties.DisplayFormat.FormatString = "N0";
        spnMileage.EditValue = vehicle?.Mileage ?? 0;

        cmbFuel.Properties.Items.AddRange(InspectionCatalog.FuelTypes);
        cmbFuel.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbFuel.Text = vehicle?.FuelType ?? InspectionCatalog.FuelTypes[0];

        cmbTransmission.Properties.Items.AddRange(InspectionCatalog.Transmissions);
        cmbTransmission.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbTransmission.Text = vehicle?.Transmission ?? InspectionCatalog.Transmissions[0];

        if (vehicle != null)
        {
            lkpCustomer.EditValue = vehicle.CustomerId;
            txtPlate.Text = vehicle.Plate;
            txtBrand.Text = vehicle.Brand;
            txtModel.Text = vehicle.Model;
            txtEngine.Text = vehicle.EngineInfo;
            txtVin.Text = vehicle.Vin;
            txtColor.Text = vehicle.Color;
        }
        else if (preselectedCustomerId.HasValue)
        {
            lkpCustomer.EditValue = preselectedCustomerId.Value;
        }
        else if (customers.Count > 0)
        {
            lkpCustomer.EditValue = customers[0].Id;
        }
    }

    private void OnSave()
    {
        try
        {
            int customerId = lkpCustomer.EditValue is int id ? id : 0;
            var candidate = new Vehicle(
                Id: existing?.Id ?? 0,
                CustomerId: customerId,
                Plate: txtPlate.Text.Trim().ToUpperInvariant(),
                Brand: txtBrand.Text.Trim(),
                Model: txtModel.Text.Trim(),
                Year: Convert.ToInt32(spnYear.Value),
                Mileage: Convert.ToInt32(spnMileage.Value),
                FuelType: cmbFuel.Text,
                Transmission: cmbTransmission.Text,
                EngineInfo: txtEngine.Text.Trim(),
                Vin: txtVin.Text.Trim().ToUpperInvariant(),
                Color: txtColor.Text.Trim(),
                IsSample: existing?.IsSample ?? false);

            ValidationService.ValidateVehicle(candidate);
            ResultVehicle = candidate;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Eksik veya Hatalı Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static LayoutControlItem AddField(LayoutControlGroup root, string caption, Control control)
    {
        var item = root.AddItem(caption, control);
        StyleItem(item);
        return item;
    }

    private static (LayoutControlItem Left, LayoutControlItem Right) AddPair(
        LayoutControlGroup root,
        string leftCaption, Control leftControl,
        string rightCaption, Control rightControl)
    {
        var left = root.AddItem(leftCaption, leftControl);
        StyleItem(left);
        var right = root.AddItem(rightCaption, rightControl, left, DevExpress.XtraLayout.Utils.InsertType.Right);
        StyleItem(right);
        return (left, right);
    }

    private static void StyleItem(LayoutControlItem item)
    {
        item.TextLocation = DevExpress.Utils.Locations.Top;
        item.AppearanceItemCaption.Font = AppTheme.BodyBoldFont;
        item.AppearanceItemCaption.ForeColor = AppTheme.Anthracite;
        item.AppearanceItemCaption.Options.UseFont = true;
        item.AppearanceItemCaption.Options.UseForeColor = true;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(4, 4, 4, 6);
    }
}
