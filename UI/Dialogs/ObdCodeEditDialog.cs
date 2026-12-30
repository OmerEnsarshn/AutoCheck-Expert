using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;

namespace AutoCheckExpert.UI.Dialogs;

public sealed class ObdCodeEditDialog : XtraForm
{
    private readonly int inspectionId;
    private readonly ObdCode? existing;

    private readonly TextEdit txtCode = new();
    private readonly ComboBoxEdit cmbSystem = new();
    private readonly ComboBoxEdit cmbStatus = new();
    private readonly MemoEdit txtDescription = new();
    private readonly MemoEdit txtNote = new();

    public ObdCode? ResultCode { get; private set; }

    public ObdCodeEditDialog(int inspectionId, ObdCode? code = null)
    {
        this.inspectionId = inspectionId;
        existing = code;

        Text = code == null ? "OBD Hata Kodu Ekle" : $"OBD Kodu Düzenle — {code.Code}";
        Size = new Size(540, 440);
        MinimumSize = new Size(480, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CardBg;

        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = AppTheme.NavyDark, Padding = new Padding(18, 10, 18, 10) };
        var lblTitle = new LabelControl { Text = Text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 24 };
        lblTitle.Appearance.Font = new Font("Segoe UI Semibold", 12.5f, FontStyle.Bold);
        lblTitle.Appearance.ForeColor = Color.White;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;
        var lblSub = new LabelControl { Text = "Standart OBD-II arıza kodunu (ör. P0420, C0035, U0100) ve açıklamasını girin.", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = Color.FromArgb(191, 207, 226);
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;
        header.Controls.Add(lblSub);
        header.Controls.Add(lblTitle);

        txtCode.Properties.CharacterCasing = CharacterCasing.Upper;
        txtCode.Properties.MaxLength = 8;
        txtCode.Properties.NullValuePrompt = "Örn. P0420";

        cmbSystem.Properties.Items.AddRange(new object[]
        {
            "Motor / ECU",
            "Egzoz / Emisyon",
            "Şanzıman / TCU",
            "Fren / ABS / ESP",
            "Airbag / Güvenlik",
            "Gövde / Elektrik"
        });
        cmbSystem.Text = code?.SystemName ?? "Motor / ECU";

        cmbStatus.Properties.Items.AddRange(InspectionCatalog.ObdStatuses);
        cmbStatus.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbStatus.Text = code?.Status ?? InspectionCatalog.ObdStatuses[0];

        txtDescription.Properties.NullValuePrompt = "Örn. Katalizör sistemi verimliliği eşik değerin altında";
        txtNote.Properties.NullValuePrompt = "Teknisyen gözlemi veya önerisi...";

        if (code != null)
        {
            txtCode.Text = code.Code;
            txtDescription.Text = code.Description;
            txtNote.Text = code.Note;
        }

        var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DevExpress.Utils.DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(18, 18, 12, 10);

        var left = AddItem(root, "Hata Kodu *", txtCode);
        var right = root.AddItem("Durum *", cmbStatus, left, DevExpress.XtraLayout.Utils.InsertType.Right);
        StyleItem(right);

        AddItem(root, "Sistem / Modül", cmbSystem);
        var descItem = AddItem(root, "Arıza Açıklaması *", txtDescription);
        descItem.SizeConstraintsType = SizeConstraintsType.Custom;
        descItem.MinSize = new Size(100, 74);
        descItem.MaxSize = new Size(0, 86);

        var noteItem = AddItem(root, "Teknisyen Notu", txtNote);
        noteItem.SizeConstraintsType = SizeConstraintsType.Custom;
        noteItem.MinSize = new Size(100, 66);
        noteItem.MaxSize = new Size(0, 80);

        layout.EndUpdate();

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = AppTheme.SurfaceBg, Padding = new Padding(18, 11, 18, 11) };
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
            var candidate = new ObdCode(
                Id: existing?.Id ?? 0,
                InspectionId: inspectionId,
                Code: txtCode.Text.Trim().ToUpperInvariant(),
                SystemName: cmbSystem.Text.Trim(),
                Description: txtDescription.Text.Trim(),
                Status: cmbStatus.Text,
                Note: txtNote.Text.Trim());

            ValidationService.ValidateObdCode(candidate);
            ResultCode = candidate;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Eksik veya Hatalı Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static LayoutControlItem AddItem(LayoutControlGroup root, string caption, Control control)
    {
        var item = root.AddItem(caption, control);
        StyleItem(item);
        return item;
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
