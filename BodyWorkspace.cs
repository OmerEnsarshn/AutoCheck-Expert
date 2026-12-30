using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;
using AutoCheckExpert.UI.Controls;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraLayout;

namespace AutoCheckExpert;

/// <summary>
/// İnteraktif 13 parçalı kaporta/boya çalışma alanı.
/// Üstten görünüm araç şeması, renk lejantı, boya kalınlığı ve özet tablo içerir.
/// </summary>
public sealed class BodyWorkspace : UserControl
{
    private readonly IAutoCheckRepository db;
    private readonly int inspectionId;
    private readonly Dictionary<string, BodyPart> parts;

    private readonly DiagramSurface diagram = new() { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
    private readonly ComboBoxEdit cmbPart = new();
    private readonly ComboBoxEdit cmbStatus = new();
    private readonly SpinEdit spnThickness = new();
    private readonly MemoEdit txtNote = new();
    private readonly LabelControl lblSelectedTitle = new();
    private readonly LabelControl lblStatusBadge = new();
    private readonly LabelControl lblSummaryCounts = new();

    private readonly GridControl summaryGrid = new() { Dock = DockStyle.Fill };
    private readonly GridView summaryView;

    private Dictionary<string, RectangleF> hitRegions = [];
    private string selectedPart = "Sol Ön Çamurluk";
    private string? hoveredPart;
    private bool isLoading;

    public BodyWorkspace(IAutoCheckRepository store, int id)
    {
        db = store;
        inspectionId = id;
        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;
        Padding = new Padding(12);

        parts = db.GetBodyParts(id).ToDictionary(x => x.Name, StringComparer.Ordinal);
        summaryView = new GridView(summaryGrid);

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SurfaceBg
        };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 310, minLeftWidth: 500, minRightWidth: 280, maxRightWidth: 350, maxRightRatio: 0.29);
        split.Panel1.Padding = new Padding(0, 0, 10, 0);
        split.Panel2.Padding = new Padding(4, 0, 0, 0);

        var leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = AppTheme.SurfaceBg };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));

        leftLayout.Controls.Add(BuildLegendBar(), 0, 0);

        var diagramCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Margin = new Padding(0, 8, 0, 8), Padding = new Padding(8) };
        diagramCard.Controls.Add(diagram);
        AppTheme.ApplyBorder(diagramCard);
        leftLayout.Controls.Add(diagramCard, 0, 1);

        var gridCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(8) };
        AppTheme.ConfigureGrid(summaryGrid, summaryView, editable: false);
        summaryView.OptionsFind.AlwaysVisible = false;
        summaryView.RowHeight = 32;
        summaryView.FocusedRowChanged += (_, _) =>
        {
            if (summaryView.GetFocusedRow() is BodySummaryRow row && row.Part != selectedPart)
                SelectPart(row.Part);
        };
        summaryView.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(BodySummaryRow.Status) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        summaryView.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(BodySummaryRow.Status))
            {
                var (fill, _, text) = BodyDiagramRenderer.GetPartPalette(e.CellValue?.ToString());
                e.Appearance.BackColor = fill;
                e.Appearance.ForeColor = text;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
        };
        gridCard.Controls.Add(summaryGrid);
        AppTheme.ApplyBorder(gridCard);
        leftLayout.Controls.Add(gridCard, 0, 2);

        split.Panel1.Controls.Add(leftLayout);
        split.Panel2.Controls.Add(BuildEditorPanel());
        Controls.Add(split);

        WireDiagramEvents();
        SelectPart(selectedPart);
        RefreshSummaryGrid();
    }

    private Panel BuildLegendBar()
    {
        var bar = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(12, 8, 12, 8) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = AppTheme.CardBg, Padding = new Padding(0, 3, 0, 0) };

        foreach (var st in InspectionCatalog.BodyStatuses)
        {
            var (fill, _, text) = BodyDiagramRenderer.GetPartPalette(st);
            var chip = new LabelControl
            {
                Text = $" {AppTheme.FormatStatusBadge(st)} ",
                AutoSizeMode = LabelAutoSizeMode.Horizontal,
                Margin = new Padding(0, 2, 6, 0),
                Padding = new Padding(5, 3, 5, 3)
            };
            chip.Appearance.BackColor = fill;
            chip.Appearance.ForeColor = text;
            chip.Appearance.Font = AppTheme.CaptionBoldFont;
            chip.Appearance.Options.UseBackColor = true;
            chip.Appearance.Options.UseForeColor = true;
            chip.Appearance.Options.UseFont = true;
            flow.Controls.Add(chip);
        }

        lblSummaryCounts.Dock = DockStyle.Right;
        lblSummaryCounts.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        lblSummaryCounts.Padding = new Padding(10, 0, 0, 0);
        lblSummaryCounts.Appearance.Font = AppTheme.CaptionBoldFont;
        lblSummaryCounts.Appearance.ForeColor = AppTheme.NavyDark;
        lblSummaryCounts.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblSummaryCounts.Appearance.Options.UseFont = true;
        lblSummaryCounts.Appearance.Options.UseForeColor = true;
        lblSummaryCounts.Appearance.Options.UseTextOptions = true;

        bar.Controls.Add(flow);
        bar.Controls.Add(lblSummaryCounts);
        flow.BringToFront();
        AppTheme.ApplyBorder(bar);
        return bar;
    }

    private Panel BuildEditorPanel()
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(16) };

        var header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = AppTheme.CardBg };
        var lblEyebrow = new LabelControl { Text = "◈  SEÇİLİ KAPORTA PARÇASI", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 18 };
        lblEyebrow.Appearance.Font = AppTheme.CaptionBoldFont;
        lblEyebrow.Appearance.ForeColor = AppTheme.AccentBlue;
        lblEyebrow.Appearance.Options.UseFont = true;
        lblEyebrow.Appearance.Options.UseForeColor = true;

        lblSelectedTitle.Dock = DockStyle.Top;
        lblSelectedTitle.AutoSizeMode = LabelAutoSizeMode.None;
        lblSelectedTitle.Height = 28;
        lblSelectedTitle.Appearance.Font = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold);
        lblSelectedTitle.Appearance.ForeColor = AppTheme.NavyDark;
        lblSelectedTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblSelectedTitle.Appearance.Options.UseFont = true;
        lblSelectedTitle.Appearance.Options.UseForeColor = true;
        lblSelectedTitle.Appearance.Options.UseTextOptions = true;

        lblStatusBadge.Dock = DockStyle.Top;
        lblStatusBadge.AutoSizeMode = LabelAutoSizeMode.None;
        lblStatusBadge.Height = 24;
        lblStatusBadge.Padding = new Padding(6, 2, 6, 2);

        header.Controls.Add(lblStatusBadge);
        header.Controls.Add(lblSelectedTitle);
        header.Controls.Add(lblEyebrow);

        cmbPart.Properties.Items.AddRange(InspectionCatalog.BodyPartNames);
        cmbPart.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbPart.SelectedIndexChanged += (_, _) =>
        {
            if (!isLoading && !string.IsNullOrWhiteSpace(cmbPart.Text))
                SelectPart(cmbPart.Text);
        };

        cmbStatus.Properties.Items.AddRange(InspectionCatalog.BodyStatuses);
        cmbStatus.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbStatus.SelectedIndexChanged += (_, _) => UpdateStatusBadge();

        spnThickness.Properties.IsFloatValue = false;
        spnThickness.Properties.MinValue = 0;
        spnThickness.Properties.MaxValue = 2500;
        spnThickness.Properties.NullText = "Örn. 120";

        txtNote.Properties.NullValuePrompt = "Boya/işlem detayı, sök-tak veya göçük notu...";

        var lblGuide = new LabelControl
        {
            Text = "Referans: 90–140 µm Orijinal · 150–300 µm Boyalı · 300+ µm Macunlu",
            AutoSizeMode = LabelAutoSizeMode.Vertical
        };
        lblGuide.Appearance.Font = AppTheme.CaptionFont;
        lblGuide.Appearance.ForeColor = AppTheme.SlateMuted;
        lblGuide.Appearance.Options.UseFont = true;
        lblGuide.Appearance.Options.UseForeColor = true;

        var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 10, 0);

        AddField(root, "Parça Seçimi", cmbPart);
        AddField(root, "Kaporta / Boya Durumu", cmbStatus);
        AddField(root, "Boya Kalınlığı (µm)", spnThickness);

        var guideItem = root.AddItem("", lblGuide);
        guideItem.TextVisible = false;
        guideItem.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 2, 8);

        var noteItem = AddField(root, "Teknisyen Notu", txtNote);
        noteItem.SizeConstraintsType = SizeConstraintsType.Custom;
        noteItem.MinSize = new Size(100, 86);
        noteItem.MaxSize = new Size(0, 115);

        layout.EndUpdate();

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 88, BackColor = AppTheme.CardBg, Padding = new Padding(0, 8, 0, 0) };
        var btnSave = new SimpleButton { Text = "✓  Parça Bilgisini Kaydet", Dock = DockStyle.Top };
        var btnResetAll = new SimpleButton { Text = "Tüm Parçaları Orijinal Yap", Dock = DockStyle.Bottom };
        AppTheme.StylePrimaryButton(btnSave);
        AppTheme.StyleSecondaryButton(btnResetAll);

        btnSave.Click += (_, _) => SaveCurrentPart();
        btnResetAll.Click += (_, _) => ResetAllOriginal();

        footer.Controls.Add(btnResetAll);
        footer.Controls.Add(btnSave);

        card.Controls.Add(layout);
        card.Controls.Add(footer);
        card.Controls.Add(header);
        layout.BringToFront();
        AppTheme.ApplyBorder(card);
        return card;
    }

    private void WireDiagramEvents()
    {
        diagram.Paint += (_, e) =>
        {
            hitRegions = BodyDiagramRenderer.Render(e.Graphics, diagram.ClientRectangle, parts, selectedPart, hoveredPart);
        };

        diagram.MouseMove += (_, e) =>
        {
            string? hit = null;
            foreach (var kv in hitRegions)
            {
                if (kv.Value.Contains(e.Location))
                {
                    hit = kv.Key;
                    break;
                }
            }

            if (hit != hoveredPart)
            {
                hoveredPart = hit;
                diagram.Cursor = hit != null ? Cursors.Hand : Cursors.Default;
                diagram.Invalidate();
            }
        };

        diagram.MouseLeave += (_, _) =>
        {
            if (hoveredPart != null)
            {
                hoveredPart = null;
                diagram.Invalidate();
            }
        };

        diagram.MouseClick += (_, e) =>
        {
            foreach (var kv in hitRegions)
            {
                if (kv.Value.Contains(e.Location))
                {
                    SelectPart(kv.Key);
                    break;
                }
            }
        };
    }

    private void SelectPart(string partName)
    {
        isLoading = true;
        selectedPart = partName;
        cmbPart.Text = partName;
        lblSelectedTitle.Text = partName;

        parts.TryGetValue(partName, out var bp);
        cmbStatus.Text = bp?.Status ?? "Orijinal";
        spnThickness.EditValue = int.TryParse(bp?.Thickness, out var th) ? th : 0;
        txtNote.Text = bp?.Note ?? "";
        isLoading = false;

        UpdateStatusBadge();
        diagram.Invalidate();
    }

    private void UpdateStatusBadge()
    {
        var (fill, _, text) = BodyDiagramRenderer.GetPartPalette(cmbStatus.Text);
        lblStatusBadge.Text = $"  {AppTheme.FormatStatusBadge(cmbStatus.Text)}";
        lblStatusBadge.Appearance.BackColor = fill;
        lblStatusBadge.Appearance.ForeColor = text;
        lblStatusBadge.Appearance.Font = AppTheme.BodyBoldFont;
        lblStatusBadge.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblStatusBadge.Appearance.Options.UseBackColor = true;
        lblStatusBadge.Appearance.Options.UseForeColor = true;
        lblStatusBadge.Appearance.Options.UseFont = true;
        lblStatusBadge.Appearance.Options.UseTextOptions = true;
    }

    private void SaveCurrentPart()
    {
        var thVal = Convert.ToInt32(spnThickness.Value);
        var bp = new BodyPart(
            Id: 0,
            InspectionId: inspectionId,
            Name: selectedPart,
            Status: cmbStatus.Text,
            Thickness: thVal > 0 ? thVal.ToString() : "",
            Note: txtNote.Text.Trim());

        db.SaveBodyPart(bp);
        parts[selectedPart] = bp;
        diagram.Invalidate();
        RefreshSummaryGrid();
    }

    private void ResetAllOriginal()
    {
        if (XtraMessageBox.Show("Tüm 13 kaporta parçası 'Orijinal' olarak işaretlensin mi?", "Kaporta Sıfırlama", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        foreach (var name in InspectionCatalog.BodyPartNames)
        {
            var bp = new BodyPart(0, inspectionId, name, "Orijinal", "", "");
            db.SaveBodyPart(bp);
            parts[name] = bp;
        }

        SelectPart(selectedPart);
        RefreshSummaryGrid();
    }

    private void RefreshSummaryGrid()
    {
        var rows = InspectionCatalog.BodyPartNames.Select(name =>
        {
            parts.TryGetValue(name, out var bp);
            var st = bp?.Status ?? "Orijinal";
            var th = string.IsNullOrWhiteSpace(bp?.Thickness) ? "—" : $"{bp.Thickness} µm";
            return new BodySummaryRow(name, st, th, bp?.Note ?? "");
        }).ToList();

        int painted = rows.Count(r => r.Status is "Boyalı" or "Lokal Boyalı");
        int changed = rows.Count(r => r.Status == "Değişen");
        int damaged = rows.Count(r => r.Status == "Hasarlı");
        lblSummaryCounts.Text = $"Boyalı: {painted}  ·  Değişen: {changed}  ·  Hasarlı: {damaged}";

        summaryGrid.DataSource = rows;
        summaryView.PopulateColumns();
        if (summaryView.Columns[nameof(BodySummaryRow.Part)] != null) summaryView.Columns[nameof(BodySummaryRow.Part)].Caption = "Parça";
        if (summaryView.Columns[nameof(BodySummaryRow.Status)] != null) summaryView.Columns[nameof(BodySummaryRow.Status)].Caption = "Durum";
        if (summaryView.Columns[nameof(BodySummaryRow.Thickness)] != null) summaryView.Columns[nameof(BodySummaryRow.Thickness)].Caption = "Kalınlık";
        if (summaryView.Columns[nameof(BodySummaryRow.Note)] != null) summaryView.Columns[nameof(BodySummaryRow.Note)].Caption = "Not";
        summaryView.BestFitColumns();
    }

    private static LayoutControlItem AddField(LayoutControlGroup root, string caption, Control control)
    {
        var item = root.AddItem(caption, control);
        item.TextLocation = Locations.Top;
        item.AppearanceItemCaption.Font = AppTheme.BodyBoldFont;
        item.AppearanceItemCaption.ForeColor = AppTheme.Anthracite;
        item.AppearanceItemCaption.Options.UseFont = true;
        item.AppearanceItemCaption.Options.UseForeColor = true;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(0, 0, 4, 6);
        return item;
    }

    private sealed class DiagramSurface : Panel
    {
        public DiagramSurface()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    private sealed record BodySummaryRow(string Part, string Status, string Thickness, string Note);
}
