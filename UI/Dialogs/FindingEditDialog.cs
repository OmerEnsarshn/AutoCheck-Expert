using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;

namespace AutoCheckExpert.UI.Dialogs;

public sealed class FindingEditDialog : XtraForm
{
    private readonly int inspectionId;
    private readonly Finding? existing;

    private readonly ComboBoxEdit cmbCategory = new();
    private readonly ComboBoxEdit cmbSeverity = new();
    private readonly TextEdit txtPart = new();
    private readonly MemoEdit txtDescription = new();
    private readonly MemoEdit txtRecommendation = new();

    public Finding? ResultFinding { get; private set; }

    public FindingEditDialog(int inspectionId, Finding? finding = null)
    {
        this.inspectionId = inspectionId;
        existing = finding;

        Text = finding == null ? "Yeni Bulgu Kaydı" : "Bulguyu Düzenle";
        Size = new Size(560, 470);
        MinimumSize = new Size(500, 420);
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
        var lblSub = new LabelControl { Text = "Tespit edilen sorunu kategori, önem seviyesi, parça ve uzman önerisiyle kaydedin.", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = Color.FromArgb(191, 207, 226);
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;
        header.Controls.Add(lblSub);
        header.Controls.Add(lblTitle);

        cmbCategory.Properties.Items.AddRange(InspectionCatalog.FindingCategories);
        cmbCategory.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbCategory.Text = finding?.Category ?? InspectionCatalog.FindingCategories[0];

        cmbSeverity.Properties.Items.AddRange(InspectionCatalog.FindingSeverities);
        cmbSeverity.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbSeverity.Text = finding?.Severity ?? "Dikkat";

        txtPart.Properties.NullValuePrompt = "Örn. Ön Fren Diskleri, Sol Ön Amortisör...";
        txtDescription.Properties.NullValuePrompt = "Tespit edilen sorunun açık ve nesnel açıklaması...";
        txtRecommendation.Properties.NullValuePrompt = "Müşteriye veya servise yönelik önerilen işlem...";

        if (finding != null)
        {
            txtPart.Text = finding.RelatedPart;
            txtDescription.Text = finding.Description;
            txtRecommendation.Text = finding.Recommendation;
        }

        var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DevExpress.Utils.DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(18, 18, 12, 10);

        var left = AddItem(root, "Kategori *", cmbCategory);
        var right = root.AddItem("Önem Seviyesi *", cmbSeverity, left, DevExpress.XtraLayout.Utils.InsertType.Right);
        StyleItem(right);

        AddItem(root, "İlgili Parça / Sistem *", txtPart);

        var descItem = AddItem(root, "Bulgu Açıklaması *", txtDescription);
        descItem.SizeConstraintsType = SizeConstraintsType.Custom;
        descItem.MinSize = new Size(100, 82);
        descItem.MaxSize = new Size(0, 96);

        var recItem = AddItem(root, "Uzman Önerisi / Aksiyon", txtRecommendation);
        recItem.SizeConstraintsType = SizeConstraintsType.Custom;
        recItem.MinSize = new Size(100, 72);
        recItem.MaxSize = new Size(0, 86);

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
            var candidate = new Finding(
                Id: existing?.Id ?? 0,
                InspectionId: inspectionId,
                Category: cmbCategory.Text,
                Severity: cmbSeverity.Text,
                RelatedPart: txtPart.Text.Trim(),
                Description: txtDescription.Text.Trim(),
                Recommendation: txtRecommendation.Text.Trim(),
                CreatedAt: existing?.CreatedAt ?? DateTime.Now.ToString("O"));

            ValidationService.ValidateFinding(candidate);
            ResultFinding = candidate;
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
