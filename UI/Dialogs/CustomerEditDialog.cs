using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraLayout;

namespace AutoCheckExpert.UI.Dialogs;

public sealed class CustomerEditDialog : XtraForm
{
    private readonly Customer? existing;
    private readonly TextEdit txtName = new();
    private readonly TextEdit txtPhone = new();
    private readonly TextEdit txtEmail = new();
    private readonly TextEdit txtAddress = new();
    private readonly MemoEdit txtNote = new();

    public Customer? ResultCustomer { get; private set; }

    public CustomerEditDialog(Customer? customer = null)
    {
        existing = customer;
        Text = customer == null ? "Yeni Müşteri Kaydı" : "Müşteri Bilgilerini Düzenle";
        Size = new Size(540, 440);
        MinimumSize = new Size(480, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CardBg;

        var header = BuildHeader(
            customer == null ? "Yeni Müşteri Ekle" : $"Müşteri Düzenle — {customer.Name}",
            "Müşteri iletişim ve adres bilgilerini eksiksiz doldurun.");

        var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DevExpress.Utils.DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(18, 18, 14, 10);

        txtName.Properties.NullValuePrompt = "Örn. Ahmet Yılmaz";
        txtPhone.Properties.NullValuePrompt = "Örn. 0555 123 45 67";
        txtEmail.Properties.NullValuePrompt = "Örn. ahmet@ornek.com";
        txtAddress.Properties.NullValuePrompt = "İl / İlçe veya açık adres";
        txtNote.Properties.NullValuePrompt = "Müşteri ile ilgili özel notlar...";
        txtNote.Height = 76;

        if (customer != null)
        {
            txtName.Text = customer.Name;
            txtPhone.Text = customer.Phone;
            txtEmail.Text = customer.Email;
            txtAddress.Text = customer.Address;
            txtNote.Text = customer.Note;
        }

        AddField(root, "Ad Soyad *", txtName);
        AddField(root, "Telefon *", txtPhone);
        AddField(root, "E-posta", txtEmail);
        AddField(root, "Adres", txtAddress);
        var noteItem = AddField(root, "Not", txtNote);
        noteItem.SizeConstraintsType = SizeConstraintsType.Custom;
        noteItem.MinSize = new Size(100, 86);
        noteItem.MaxSize = new Size(0, 100);

        layout.EndUpdate();

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = AppTheme.SurfaceBg, Padding = new Padding(18, 12, 18, 12) };
        var btnSave = new SimpleButton { Text = "Kaydet", Width = 120, Dock = DockStyle.Right };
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

    private void OnSave()
    {
        try
        {
            var candidate = new Customer(
                Id: existing?.Id ?? 0,
                Name: txtName.Text.Trim(),
                Phone: txtPhone.Text.Trim(),
                Email: txtEmail.Text.Trim(),
                Address: txtAddress.Text.Trim(),
                Note: txtNote.Text.Trim(),
                IsSample: existing?.IsSample ?? false);

            ValidationService.ValidateCustomer(candidate);
            ResultCustomer = candidate;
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
        item.TextLocation = DevExpress.Utils.Locations.Top;
        item.AppearanceItemCaption.Font = AppTheme.BodyBoldFont;
        item.AppearanceItemCaption.ForeColor = AppTheme.Anthracite;
        item.AppearanceItemCaption.Options.UseFont = true;
        item.AppearanceItemCaption.Options.UseForeColor = true;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 4, 6);
        return item;
    }

    private static Panel BuildHeader(string title, string subtitle)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = AppTheme.NavyDark, Padding = new Padding(20, 12, 20, 10) };
        var lblTitle = new LabelControl { Text = title, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26 };
        lblTitle.Appearance.Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
        lblTitle.Appearance.ForeColor = Color.White;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;

        var lblSub = new LabelControl { Text = subtitle, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 20 };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = Color.FromArgb(191, 207, 226);
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;

        panel.Controls.Add(lblSub);
        panel.Controls.Add(lblTitle);
        return panel;
    }
}
