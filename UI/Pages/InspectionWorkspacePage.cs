using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Controls;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace AutoCheckExpert.UI.Pages;

public sealed class InspectionWorkspacePage : UserControl
{
    private readonly IAutoCheckRepository repository;
    private readonly InspectionService inspectionService;
    private readonly int inspectionId;

    private readonly ComboBoxEdit cmbPackage = new();
    private readonly ComboBoxEdit cmbStatus = new();
    private readonly TextEdit txtTechnician = new();
    private readonly ProgressBarControl progressBar = new();
    private readonly LabelControl lblProgressInfo = new();

    private readonly ListBoxControl sectionList = new() { Dock = DockStyle.Fill };
    private readonly GridControl techGrid = new() { Dock = DockStyle.Fill };
    private readonly GridView techView;
    private readonly LabelControl lblSectionTitle = new();
    private readonly XtraTabControl tabs = new() { Dock = DockStyle.Fill };

    private TireCheckPanel? tirePanel;
    private ObdPanel? obdPanel;
    private FindingsPanel? findingsPanel;

    private List<CheckItem> allCheckItems = [];
    private List<string> sections = [];
    private string activeSection = "Motor";

    public InspectionWorkspacePage(
        IAutoCheckRepository repository,
        InspectionService inspectionService,
        int inspectionId)
    {
        this.repository = repository;
        this.inspectionService = inspectionService;
        this.inspectionId = inspectionId;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        var detail = inspectionService.GetDetail(inspectionId)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");

        techView = new GridView(techGrid);
        var strip = BuildHeaderStrip(detail);
        var spacer = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = AppTheme.SurfaceBg };

        tabs.AppearancePage.Header.Font = AppTheme.BodyBoldFont;
        tabs.AppearancePage.Header.ForeColor = AppTheme.Anthracite;
        tabs.AppearancePage.Header.Options.UseFont = true;
        tabs.AppearancePage.Header.Options.UseForeColor = true;
        tabs.AppearancePage.HeaderActive.ForeColor = AppTheme.AccentBlue;
        tabs.AppearancePage.HeaderActive.Options.UseForeColor = true;

        var techTab = new XtraTabPage { Text = "⚙  Teknik Kontroller" };
        techTab.Controls.Add(BuildTechnicalTab());
        tabs.TabPages.Add(techTab);

        var bodyTab = new XtraTabPage { Text = "◈  Kaporta & Boya" };
        bodyTab.Controls.Add(new BodyWorkspace(repository, inspectionId));
        tabs.TabPages.Add(bodyTab);

        var obdTab = new XtraTabPage { Text = "⌁  OBD Diagnostik" };
        obdPanel = new ObdPanel(inspectionService, inspectionId, detail.Vehicle.Vin, RefreshProgress);
        obdTab.Controls.Add(obdPanel);
        tabs.TabPages.Add(obdTab);

        var tireTab = new XtraTabPage { Text = "◉  Lastik Kontrolü" };
        tirePanel = new TireCheckPanel(inspectionService, inspectionId, RefreshProgress);
        tireTab.Controls.Add(tirePanel);
        tabs.TabPages.Add(tireTab);

        var findingsTab = new XtraTabPage { Text = "⚑  Bulgular" };
        findingsPanel = new FindingsPanel(inspectionService, inspectionId, RefreshProgress);
        findingsTab.Controls.Add(findingsPanel);
        tabs.TabPages.Add(findingsTab);

        // KRİTİK Dock Z-order: Fill kontrolü (tabs) en önde olmalı ki Top kontroller üstte yer ayırsın
        Controls.Add(tabs);
        Controls.Add(spacer);
        Controls.Add(strip);
        tabs.BringToFront();

        LoadTechnicalData();
        RefreshProgress();
    }

    private Panel BuildHeaderStrip(InspectionDetail detail)
    {
        var strip = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = AppTheme.CardBg,
            Padding = new Padding(16, 10, 16, 10)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.CardBg
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));

        // Sol: İlerleme ve Özet
        var leftPanel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(0, 2, 16, 0) };
        lblProgressInfo.Dock = DockStyle.Top;
        lblProgressInfo.AutoSizeMode = LabelAutoSizeMode.None;
        lblProgressInfo.Height = 22;
        lblProgressInfo.Appearance.Font = AppTheme.BodyBoldFont;
        lblProgressInfo.Appearance.ForeColor = AppTheme.NavyDark;
        lblProgressInfo.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lblProgressInfo.Appearance.Options.UseFont = true;
        lblProgressInfo.Appearance.Options.UseForeColor = true;
        lblProgressInfo.Appearance.Options.UseTextOptions = true;

        progressBar.Dock = DockStyle.Top;
        progressBar.Height = 20;
        progressBar.Properties.ShowTitle = true;
        progressBar.Properties.PercentView = true;

        leftPanel.Controls.Add(progressBar);
        leftPanel.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = AppTheme.CardBg });
        leftPanel.Controls.Add(lblProgressInfo);
        progressBar.BringToFront();

        // Sağ: Paket, Durum, Teknisyen ve Güncelleme Butonu (responsive TableLayoutPanel — asla çakışmaz)
        var rightGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 2,
            BackColor = AppTheme.CardBg
        };
        rightGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23));
        rightGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
        rightGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
        rightGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23));
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        cmbPackage.Properties.Items.AddRange(InspectionCatalog.Packages);
        cmbPackage.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbPackage.Text = detail.Inspection.Package;
        cmbPackage.Dock = DockStyle.Fill;
        cmbPackage.Margin = new Padding(0, 2, 8, 0);

        cmbStatus.Properties.Items.AddRange(InspectionCatalog.InspectionStatuses);
        cmbStatus.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbStatus.Text = detail.Inspection.Status;
        cmbStatus.Dock = DockStyle.Fill;
        cmbStatus.Margin = new Padding(0, 2, 8, 0);

        txtTechnician.Text = detail.Inspection.Technician;
        txtTechnician.Properties.NullValuePrompt = "Teknisyen";
        txtTechnician.Dock = DockStyle.Fill;
        txtTechnician.Margin = new Padding(0, 2, 8, 0);

        var btnApply = new SimpleButton { Text = "Güncelle", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 2) };
        AppTheme.StyleSecondaryButton(btnApply);
        btnApply.Click += (_, _) =>
        {
            try
            {
                inspectionService.UpdateMeta(inspectionId, cmbPackage.Text, cmbStatus.Text, txtTechnician.Text, detail.Inspection.GeneralNote);
                XtraMessageBox.Show("Ekspertiz üst bilgileri güncellendi.", "Güncellendi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                cmbStatus.Text = detail.Inspection.Status;
                XtraMessageBox.Show(ex.Message, "Kalite Kontrol Engeli", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        LabelControl MakeCap(string t)
        {
            var l = new LabelControl { Text = t, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
            l.Appearance.Font = AppTheme.CaptionBoldFont;
            l.Appearance.ForeColor = AppTheme.SlateMuted;
            l.Appearance.Options.UseFont = true;
            l.Appearance.Options.UseForeColor = true;
            return l;
        }

        rightGrid.Controls.Add(MakeCap("Paket"), 0, 0);
        rightGrid.Controls.Add(MakeCap("Durum"), 1, 0);
        rightGrid.Controls.Add(MakeCap("Teknisyen"), 2, 0);
        rightGrid.Controls.Add(MakeCap(""), 3, 0);

        rightGrid.Controls.Add(cmbPackage, 0, 1);
        rightGrid.Controls.Add(cmbStatus, 1, 1);
        rightGrid.Controls.Add(txtTechnician, 2, 1);
        rightGrid.Controls.Add(btnApply, 3, 1);

        grid.Controls.Add(leftPanel, 0, 0);
        grid.Controls.Add(rightGrid, 1, 0);
        strip.Controls.Add(grid);
        AppTheme.ApplyBorder(strip);
        return strip;
    }

    private Control BuildTechnicalTab()
    {
        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            FixedPanel = SplitFixedPanel.Panel1,
            SplitterPosition = 232,
            BackColor = AppTheme.SurfaceBg
        };
        split.Panel1.MinSize = 190;
        split.Panel2.MinSize = 460;
        split.Panel1.Padding = new Padding(10, 10, 6, 10);
        split.Panel2.Padding = new Padding(4, 10, 10, 10);

        // Sol bölüm listesi
        var leftCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(10) };
        var lblNav = new LabelControl { Text = "KONTROL BÖLÜMLERİ", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 26 };
        lblNav.Appearance.Font = AppTheme.CaptionBoldFont;
        lblNav.Appearance.ForeColor = AppTheme.SlateMuted;
        lblNav.Appearance.Options.UseFont = true;
        lblNav.Appearance.Options.UseForeColor = true;

        sectionList.BorderStyle = BorderStyles.NoBorder;
        sectionList.ItemHeight = 38;
        sectionList.Appearance.Font = AppTheme.BodyBoldFont;
        sectionList.Appearance.ForeColor = AppTheme.Anthracite;
        sectionList.Appearance.BackColor = AppTheme.CardBg;
        sectionList.Appearance.Options.UseFont = true;
        sectionList.Appearance.Options.UseForeColor = true;
        sectionList.Appearance.Options.UseBackColor = true;
        sectionList.SelectedIndexChanged += (_, _) =>
        {
            if (sectionList.SelectedIndex >= 0 && sectionList.SelectedIndex < sections.Count)
            {
                activeSection = sections[sectionList.SelectedIndex];
                BindSectionGrid();
            }
        };

        leftCard.Controls.Add(sectionList);
        leftCard.Controls.Add(lblNav);
        sectionList.BringToFront();
        AppTheme.ApplyBorder(leftCard);
        split.Panel1.Controls.Add(leftCard);

        // Sağ kontrol tablosu
        var rightCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(12) };
        var bar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = AppTheme.CardBg, Padding = new Padding(0, 0, 0, 8) };

        lblSectionTitle.Dock = DockStyle.Fill;
        lblSectionTitle.AutoSizeMode = LabelAutoSizeMode.None;
        lblSectionTitle.Appearance.Font = AppTheme.SectionTitleFont;
        lblSectionTitle.Appearance.ForeColor = AppTheme.NavyDark;
        lblSectionTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblSectionTitle.Appearance.Options.UseFont = true;
        lblSectionTitle.Appearance.Options.UseForeColor = true;
        lblSectionTitle.Appearance.Options.UseTextOptions = true;

        var rightBtns = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = AppTheme.CardBg };
        var btnAdd = new SimpleButton { Text = "＋ Madde Ekle", Width = 122, Margin = new Padding(8, 0, 0, 0) };
        var btnMarkAll = new SimpleButton { Text = "✓ Tümünü Normal Yap", Width = 166, Margin = new Padding(8, 0, 0, 0) };
        var btnDel = new SimpleButton { Text = "Sil", Width = 68, Margin = new Padding(8, 0, 0, 0) };

        AppTheme.StylePrimaryButton(btnAdd);
        AppTheme.StyleSecondaryButton(btnMarkAll);
        AppTheme.StyleDangerButton(btnDel);

        btnAdd.Click += (_, _) => AddCheckItem();
        btnMarkAll.Click += (_, _) => MarkSectionNormal();
        btnDel.Click += (_, _) => DeleteSelectedCheckItem();

        rightBtns.Controls.Add(btnMarkAll);
        rightBtns.Controls.Add(btnDel);
        rightBtns.Controls.Add(btnAdd);

        bar.Controls.Add(lblSectionTitle);
        bar.Controls.Add(rightBtns);
        lblSectionTitle.BringToFront();

        var statusRepo = new RepositoryItemComboBox();
        statusRepo.Items.AddRange(InspectionCatalog.CheckStatuses);
        statusRepo.TextEditStyle = TextEditStyles.DisableTextEditor;

        AppTheme.ConfigureGrid(techGrid, techView, editable: true);
        techView.OptionsFind.AlwaysVisible = false;
        techGrid.RepositoryItems.Add(statusRepo);
        techView.CellValueChanged += (_, e) =>
        {
            if (techView.GetRow(e.RowHandle) is EditableCheckRow row)
            {
                inspectionService.SaveCheckItem(row.ToRecord());
                LoadTechnicalData(keepSelection: true);
                RefreshProgress();
            }
        };
        techView.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(EditableCheckRow.Status) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        techView.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(EditableCheckRow.Status))
            {
                var (bg, fg) = AppTheme.GetStatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
        };

        rightCard.Controls.Add(techGrid);
        rightCard.Controls.Add(bar);
        techGrid.BringToFront();
        AppTheme.ApplyBorder(rightCard);
        split.Panel2.Controls.Add(rightCard);

        return split;
    }

    private void LoadTechnicalData(bool keepSelection = false)
    {
        allCheckItems = inspectionService.GetDetail(inspectionId)?.CheckItems.ToList() ?? [];
        sections = InspectionCatalog.TechnicalSections
            .Concat(allCheckItems.Select(x => x.Section))
            .Distinct()
            .ToList();

        if (!keepSelection || !sections.Contains(activeSection))
            activeSection = sections.FirstOrDefault() ?? "Motor";

        int selectedIdx = sections.IndexOf(activeSection);
        sectionList.BeginUpdate();
        sectionList.Items.Clear();
        foreach (var sec in sections)
        {
            var secItems = allCheckItems.Where(x => x.Section == sec).ToList();
            int done = secItems.Count(x => x.Status != "Kontrol Edilmedi");
            sectionList.Items.Add($"{sec}  ({done}/{secItems.Count})");
        }
        sectionList.EndUpdate();

        if (selectedIdx >= 0 && selectedIdx < sectionList.ItemCount)
            sectionList.SelectedIndex = selectedIdx;

        BindSectionGrid();
    }

    private void BindSectionGrid()
    {
        lblSectionTitle.Text = $"{activeSection} Kontrol Kalemleri";
        var items = allCheckItems
            .Where(x => x.Section == activeSection)
            .Select(x => new EditableCheckRow(x))
            .ToList();

        techGrid.DataSource = items;
        techView.PopulateColumns();

        if (techView.Columns[nameof(EditableCheckRow.Id)] != null) techView.Columns[nameof(EditableCheckRow.Id)].Visible = false;
        if (techView.Columns[nameof(EditableCheckRow.Name)] != null) { techView.Columns[nameof(EditableCheckRow.Name)].Caption = "Kontrol Kalemi"; techView.Columns[nameof(EditableCheckRow.Name)].Width = 230; }
        if (techView.Columns[nameof(EditableCheckRow.Status)] != null)
        {
            techView.Columns[nameof(EditableCheckRow.Status)].Caption = "Durum";
            techView.Columns[nameof(EditableCheckRow.Status)].ColumnEdit = techGrid.RepositoryItems[0];
            techView.Columns[nameof(EditableCheckRow.Status)].Width = 148;
        }
        if (techView.Columns[nameof(EditableCheckRow.Measurement)] != null) { techView.Columns[nameof(EditableCheckRow.Measurement)].Caption = "Ölçüm"; techView.Columns[nameof(EditableCheckRow.Measurement)].Width = 88; }
        if (techView.Columns[nameof(EditableCheckRow.Unit)] != null) { techView.Columns[nameof(EditableCheckRow.Unit)].Caption = "Birim"; techView.Columns[nameof(EditableCheckRow.Unit)].Width = 68; }
        if (techView.Columns[nameof(EditableCheckRow.Note)] != null) techView.Columns[nameof(EditableCheckRow.Note)].Caption = "Teknisyen Notu";
    }

    private void AddCheckItem()
    {
        var name = XtraInputBox.Show($"{activeSection} bölümüne eklenecek kontrol maddesinin adını girin:", "Yeni Kontrol Maddesi", "");
        if (string.IsNullOrWhiteSpace(name)) return;

        inspectionService.AddCheckItem(new CheckItem(0, inspectionId, activeSection, name.Trim(), "Kontrol Edilmedi", "", "", ""));
        LoadTechnicalData(keepSelection: true);
        RefreshProgress();
    }

    private void MarkSectionNormal()
    {
        foreach (var item in allCheckItems.Where(x => x.Section == activeSection && x.Status == "Kontrol Edilmedi"))
            inspectionService.SaveCheckItem(item with { Status = "Normal" });

        LoadTechnicalData(keepSelection: true);
        RefreshProgress();
    }

    private void DeleteSelectedCheckItem()
    {
        if (techView.GetFocusedRow() is not EditableCheckRow row) return;
        if (XtraMessageBox.Show($"'{row.Name}' kontrol maddesi silinsin mi?", "Madde Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        inspectionService.DeleteCheckItem(row.Id);
        LoadTechnicalData(keepSelection: true);
        RefreshProgress();
    }

    public void NavigateToIssue(QualityCheckIssue issue)
    {
        switch (issue.TargetArea)
        {
            case QualityTargetArea.TechnicalChecks:
                tabs.SelectedTabPageIndex = 0;
                if (!string.IsNullOrWhiteSpace(issue.TargetSection))
                {
                    int idx = sections.FindIndex(s => string.Equals(s, issue.TargetSection, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0) sectionList.SelectedIndex = idx;
                }
                break;
            case QualityTargetArea.BodyAndPaint:
                tabs.SelectedTabPageIndex = 1;
                break;
            case QualityTargetArea.ObdDiagnostics:
                tabs.SelectedTabPageIndex = 2;
                break;
            case QualityTargetArea.TireChecks:
                tabs.SelectedTabPageIndex = 3;
                break;
            case QualityTargetArea.Findings:
                tabs.SelectedTabPageIndex = 4;
                break;
            case QualityTargetArea.MetaInfo:
                txtTechnician.Focus();
                break;
        }
    }

    public void CommitAllChanges()
    {
        techView.CloseEditor();
        techView.UpdateCurrentRow();
        tirePanel?.SaveAll(showMessage: false);

        var detail = inspectionService.GetDetail(inspectionId);
        if (detail != null)
        {
            var statusToSave = cmbStatus.Text == "Rapor Hazır" && detail.Inspection.Status != "Rapor Hazır"
                ? detail.Inspection.Status
                : cmbStatus.Text;
            inspectionService.UpdateMeta(inspectionId, cmbPackage.Text, statusToSave, txtTechnician.Text, detail.Inspection.GeneralNote);
        }

        RefreshProgress();
    }

    private void RefreshProgress()
    {
        var detail = inspectionService.GetDetail(inspectionId);
        if (detail == null) return;

        int total = detail.CheckItems.Count;
        int checkedCount = detail.CheckItems.Count(x => x.Status != "Kontrol Edilmedi");
        int pct = total == 0 ? 0 : (int)Math.Round(checkedCount * 100.0 / total);
        int critical = detail.Findings.Count(f => f.Severity == "Kritik");
        int activeObd = detail.ObdCodes.Count(c => c.Status == "Aktif");

        progressBar.EditValue = pct;
        lblProgressInfo.Text = $"Teknik İlerleme: {checkedCount}/{total}  ·  Kritik Bulgu: {critical}  ·  Aktif OBD: {activeObd}";
    }

    private sealed class EditableCheckRow
    {
        private readonly CheckItem source;

        public EditableCheckRow(CheckItem item)
        {
            source = item;
            Name = item.Name;
            Status = item.Status;
            Measurement = item.Measurement;
            Unit = item.Unit;
            Note = item.Note;
        }

        public int Id => source.Id;
        public string Name { get; set; }
        public string Status { get; set; }
        public string Measurement { get; set; }
        public string Unit { get; set; }
        public string Note { get; set; }

        public CheckItem ToRecord() => source with { Name = Name, Status = Status, Measurement = Measurement, Unit = Unit, Note = Note };
    }
}
