using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Dialogs;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Controls;

public sealed class ObdPanel : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly int inspectionId;
    private readonly Action onChanged;

    private readonly GridControl grid = new() { Dock = DockStyle.Fill };
    private readonly GridView view;
    private readonly LabelControl lblSummary = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 21 };
    private readonly LabelControl lblVin = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 17 };

    private List<ObdCode> codes = [];

    public ObdPanel(InspectionService inspectionService, int inspectionId, string vin, Action onChanged)
    {
        this.inspectionService = inspectionService;
        this.inspectionId = inspectionId;
        this.onChanged = onChanged;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;
        Padding = new Padding(12);

        var topBar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = AppTheme.CardBg, Padding = new Padding(14, 9, 14, 9) };
        var leftInfo = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };

        lblSummary.Appearance.Font = AppTheme.BodyBoldFont;
        lblSummary.Appearance.ForeColor = AppTheme.NavyDark;
        lblSummary.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lblSummary.Appearance.Options.UseFont = true;
        lblSummary.Appearance.Options.UseForeColor = true;
        lblSummary.Appearance.Options.UseTextOptions = true;

        lblVin.Text = string.IsNullOrWhiteSpace(vin) ? "Şasi No (VIN): Belirtilmedi" : $"Şasi No (VIN): {vin}";
        lblVin.Appearance.Font = AppTheme.CaptionFont;
        lblVin.Appearance.ForeColor = AppTheme.SlateMuted;
        lblVin.Appearance.Options.UseFont = true;
        lblVin.Appearance.Options.UseForeColor = true;

        leftInfo.Controls.Add(lblVin);
        leftInfo.Controls.Add(lblSummary);

        var rightBtns = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Padding = new Padding(8, 2, 0, 0), BackColor = AppTheme.CardBg };
        var btnAdd = new SimpleButton { Text = "＋ Hata Kodu Ekle", Width = 152, Margin = new Padding(8, 0, 0, 0) };
        var btnEdit = new SimpleButton { Text = "Düzenle", Width = 90, Margin = new Padding(8, 0, 0, 0) };
        var btnDel = new SimpleButton { Text = "Sil", Width = 68, Margin = new Padding(8, 0, 0, 0) };

        AppTheme.StylePrimaryButton(btnAdd);
        AppTheme.StyleSecondaryButton(btnEdit);
        AppTheme.StyleDangerButton(btnDel);

        btnAdd.Click += (_, _) => AddCode();
        btnEdit.Click += (_, _) => EditSelected();
        btnDel.Click += (_, _) => DeleteSelected();

        rightBtns.Controls.Add(btnEdit);
        rightBtns.Controls.Add(btnDel);
        rightBtns.Controls.Add(btnAdd);

        topBar.Controls.Add(leftInfo);
        topBar.Controls.Add(rightBtns);
        leftInfo.BringToFront();
        AppTheme.ApplyBorder(topBar);

        view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.DoubleClick += (_, _) => EditSelected();
        view.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(ObdCode.Status) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(ObdCode.Status))
            {
                var (bg, fg) = AppTheme.GetStatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
            else if (e.Column.FieldName == nameof(ObdCode.Code))
            {
                e.Appearance.Font = new Font("Consolas", 10f, FontStyle.Bold);
                e.Appearance.ForeColor = AppTheme.NavyDark;
            }
        };

        var gridCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(10) };
        gridCard.Controls.Add(grid);
        AppTheme.ApplyBorder(gridCard);

        Controls.Add(gridCard);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10, BackColor = AppTheme.SurfaceBg });
        Controls.Add(topBar);
        gridCard.BringToFront();

        Reload();
    }

    public void Reload()
    {
        codes = inspectionService.GetDetail(inspectionId)?.ObdCodes.ToList() ?? [];
        grid.DataSource = codes;
        view.PopulateColumns();

        if (view.Columns[nameof(ObdCode.Id)] != null) view.Columns[nameof(ObdCode.Id)].Visible = false;
        if (view.Columns[nameof(ObdCode.InspectionId)] != null) view.Columns[nameof(ObdCode.InspectionId)].Visible = false;
        if (view.Columns[nameof(ObdCode.Code)] != null) { view.Columns[nameof(ObdCode.Code)].Caption = "OBD Kodu"; view.Columns[nameof(ObdCode.Code)].Width = 100; }
        if (view.Columns[nameof(ObdCode.SystemName)] != null) view.Columns[nameof(ObdCode.SystemName)].Caption = "Sistem / Modül";
        if (view.Columns[nameof(ObdCode.Description)] != null) view.Columns[nameof(ObdCode.Description)].Caption = "Açıklama";
        if (view.Columns[nameof(ObdCode.Status)] != null) { view.Columns[nameof(ObdCode.Status)].Caption = "Durum"; view.Columns[nameof(ObdCode.Status)].Width = 110; }
        if (view.Columns[nameof(ObdCode.Note)] != null) view.Columns[nameof(ObdCode.Note)].Caption = "Teknisyen Notu";
        view.BestFitColumns();

        int active = codes.Count(c => c.Status == "Aktif");
        int history = codes.Count(c => c.Status != "Aktif");
        lblSummary.Text = codes.Count == 0
            ? "Kayıtlı OBD hata kodu bulunmuyor."
            : $"Toplam {codes.Count} kod  ·  {active} Aktif  ·  {history} Geçmiş / Silindi";
    }

    private void AddCode()
    {
        using var dlg = new ObdCodeEditDialog(inspectionId);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultCode == null) return;
        inspectionService.SaveObdCode(dlg.ResultCode);
        Reload();
        onChanged();
    }

    private void EditSelected()
    {
        if (view.GetFocusedRow() is not ObdCode selected) return;
        using var dlg = new ObdCodeEditDialog(inspectionId, selected);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultCode == null) return;
        inspectionService.SaveObdCode(dlg.ResultCode);
        Reload();
        onChanged();
    }

    private void DeleteSelected()
    {
        if (view.GetFocusedRow() is not ObdCode selected) return;
        if (XtraMessageBox.Show($"'{selected.Code}' OBD kaydı silinsin mi?", "OBD Kaydı Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        inspectionService.DeleteObdCode(selected.Id);
        Reload();
        onChanged();
    }
}
