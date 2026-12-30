using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;

namespace AutoCheckExpert.UI.Controls;

public sealed class TireCheckPanel : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly int inspectionId;
    private readonly Action onChanged;
    private readonly List<TireEditorCard> cards = [];

    public TireCheckPanel(InspectionService inspectionService, int inspectionId, Action onChanged)
    {
        this.inspectionService = inspectionService;
        this.inspectionId = inspectionId;
        this.onChanged = onChanged;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;
        Padding = new Padding(12);

        var topBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = AppTheme.CardBg, Padding = new Padding(14, 10, 14, 10) };
        var lbl = new LabelControl { Text = "4 Lastik Ölçüm ve Durum Kontrolü (Diş derinliği mm, basınç PSI, DOT üretim kodu)", Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        lbl.Appearance.Font = AppTheme.BodyBoldFont;
        lbl.Appearance.ForeColor = AppTheme.NavyDark;
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lbl.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        lbl.Appearance.Options.UseTextOptions = true;

        var btnSaveAll = new SimpleButton { Text = "Tüm Lastikleri Kaydet", Width = 180, Dock = DockStyle.Right };
        AppTheme.StylePrimaryButton(btnSaveAll);
        btnSaveAll.Click += (_, _) => SaveAll(showMessage: true);

        topBar.Controls.Add(lbl);
        topBar.Controls.Add(btnSaveAll);
        lbl.BringToFront();
        AppTheme.ApplyBorder(topBar);

        var scrollHost = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.SurfaceBg, AutoScroll = true, Padding = new Padding(0, 10, 0, 0) };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(680, 440),
            ColumnCount = 2,
            RowCount = 2,
            BackColor = AppTheme.SurfaceBg
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var tires = inspectionService.GetDetail(inspectionId)?.TireChecks.ToDictionary(t => t.Position) ?? [];
        var positions = InspectionCatalog.TirePositions;
        for (int i = 0; i < positions.Length; i++)
        {
            var pos = positions[i];
            tires.TryGetValue(pos, out var existing);
            var card = new TireEditorCard(existing ?? new TireCheck(0, inspectionId, pos, "", "", "", "Kontrol Edilmedi", ""));
            cards.Add(card);
            grid.Controls.Add(card, i % 2, i / 2);
        }

        scrollHost.Controls.Add(grid);

        Controls.Add(scrollHost);
        Controls.Add(topBar);
        scrollHost.BringToFront();
    }

    public void SaveAll(bool showMessage = false)
    {
        foreach (var card in cards)
            inspectionService.SaveTireCheck(card.ToRecord(inspectionId));

        onChanged();
        if (showMessage)
            XtraMessageBox.Show("Tüm lastik ölçümleri veritabanına kaydedildi.", "Lastik Kontrolü", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private sealed class TireEditorCard : Panel
    {
        private readonly string position;
        private readonly LabelControl lblStatusBadge = new();
        private readonly TextEdit txtDepth = new();
        private readonly TextEdit txtPressure = new();
        private readonly TextEdit txtDot = new();
        private readonly ComboBoxEdit cmbStatus = new();
        private readonly TextEdit txtNote = new();

        public TireEditorCard(TireCheck tire)
        {
            position = tire.Position;
            Dock = DockStyle.Fill;
            BackColor = AppTheme.CardBg;
            Margin = new Padding(6);
            Padding = new Padding(14, 12, 14, 10);

            var header = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = AppTheme.CardBg };
            var lblPos = new LabelControl { Text = $"◉  {position.ToUpperInvariant()}", Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
            lblPos.Appearance.Font = AppTheme.SectionTitleFont;
            lblPos.Appearance.ForeColor = AppTheme.NavyDark;
            lblPos.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            lblPos.Appearance.Options.UseFont = true;
            lblPos.Appearance.Options.UseForeColor = true;
            lblPos.Appearance.Options.UseTextOptions = true;

            lblStatusBadge.Dock = DockStyle.Right;
            lblStatusBadge.AutoSizeMode = LabelAutoSizeMode.Horizontal;
            lblStatusBadge.Padding = new Padding(8, 3, 8, 3);
            header.Controls.Add(lblPos);
            header.Controls.Add(lblStatusBadge);
            lblPos.BringToFront();

            txtDepth.Text = tire.TreadDepthMm;
            txtDepth.Properties.NullValuePrompt = "Örn. 5.2";
            txtPressure.Text = tire.PressurePsi;
            txtPressure.Properties.NullValuePrompt = "Örn. 34";
            txtDot.Text = tire.DotCode;
            txtDot.Properties.NullValuePrompt = "Örn. 2423";
            txtNote.Text = tire.Note;
            txtNote.Properties.NullValuePrompt = "Aşınma veya hasar notu...";

            cmbStatus.Properties.Items.AddRange(InspectionCatalog.CheckStatuses);
            cmbStatus.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            cmbStatus.Text = string.IsNullOrWhiteSpace(tire.Status) ? "Kontrol Edilmedi" : tire.Status;
            cmbStatus.SelectedIndexChanged += (_, _) => UpdateBadge();

            var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
            layout.BeginUpdate();
            var root = layout.Root;
            root.EnableIndentsWithoutBorders = DefaultBoolean.True;
            root.GroupBordersVisible = false;
            root.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 6, 0);

            var dItem = AddField(root, "Diş Derinliği (mm)", txtDepth);
            var pItem = root.AddItem("Basınç (PSI)", txtPressure, dItem, DevExpress.XtraLayout.Utils.InsertType.Right);
            StyleItem(pItem);

            var dotItem = AddField(root, "DOT Kodu", txtDot);
            var stItem = root.AddItem("Durum", cmbStatus, dotItem, DevExpress.XtraLayout.Utils.InsertType.Right);
            StyleItem(stItem);

            AddField(root, "Teknisyen Notu", txtNote);
            layout.EndUpdate();

            Controls.Add(layout);
            Controls.Add(header);
            layout.BringToFront();

            UpdateBadge();
            AppTheme.ApplyBorder(this);
        }

        private void UpdateBadge()
        {
            var (bg, fg) = AppTheme.GetStatusColors(cmbStatus.Text);
            lblStatusBadge.Text = $" {AppTheme.FormatStatusBadge(cmbStatus.Text)} ";
            lblStatusBadge.Appearance.BackColor = bg;
            lblStatusBadge.Appearance.ForeColor = fg;
            lblStatusBadge.Appearance.Font = AppTheme.CaptionBoldFont;
            lblStatusBadge.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            lblStatusBadge.Appearance.Options.UseBackColor = true;
            lblStatusBadge.Appearance.Options.UseForeColor = true;
            lblStatusBadge.Appearance.Options.UseFont = true;
            lblStatusBadge.Appearance.Options.UseTextOptions = true;
        }

        public TireCheck ToRecord(int inspectionId) =>
            new(0, inspectionId, position, txtDepth.Text.Trim(), txtPressure.Text.Trim(), txtDot.Text.Trim(), cmbStatus.Text, txtNote.Text.Trim());

        private static LayoutControlItem AddField(LayoutControlGroup root, string caption, Control control)
        {
            var item = root.AddItem(caption, control);
            StyleItem(item);
            return item;
        }

        private static void StyleItem(LayoutControlItem item)
        {
            item.TextLocation = Locations.Top;
            item.AppearanceItemCaption.Font = AppTheme.CaptionBoldFont;
            item.AppearanceItemCaption.ForeColor = AppTheme.SlateMuted;
            item.AppearanceItemCaption.Options.UseFont = true;
            item.AppearanceItemCaption.Options.UseForeColor = true;
            item.Padding = new DevExpress.XtraLayout.Utils.Padding(3, 3, 2, 3);
        }
    }
}
