using AutoCheckExpert.Domain;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Dialogs;

/// <summary>
/// Ekspertiz tamamlanmadan önce kalite kontrol sonuçlarını gösteren,
/// eksik maddeye tıklandığında ilgili bölüme yönlendiren diyalog.
/// </summary>
public sealed class QualityCheckDialog : XtraForm
{
    private readonly GridControl grid = new() { Dock = DockStyle.Fill };
    private readonly GridView view;

    public QualityCheckIssue? SelectedIssueToNavigate { get; private set; }
    public bool ApprovedToComplete { get; private set; }

    public QualityCheckDialog(string reportTitle, string packageName, QualityCheckResult result, bool allowFinalizeAction)
    {
        Text = $"Kalite Kontrolü — {reportTitle}";
        Size = new Size(760, 500);
        MinimumSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = AppTheme.CardBg;

        var headerColor = result.Passed ? AppTheme.SuccessText : AppTheme.NavyDark;
        var header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = headerColor, Padding = new Padding(20, 12, 20, 10) };

        var lblTitle = new LabelControl
        {
            Text = result.Passed
                ? (result.WarningCount > 0
                    ? $"✓  Kalite Kontrolü Başarılı — Zorunlu Eksik Yok ({result.WarningCount} bilgi/uyarı)"
                    : $"✓  Kalite Kontrolü Başarılı ({packageName} Paket)")
                : $"⚑  Kalite Kontrolünde {result.BlockingCount} Zorunlu Eksik Bulundu ({packageName} Paket)",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 28
        };
        lblTitle.Appearance.Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
        lblTitle.Appearance.ForeColor = Color.White;
        lblTitle.Appearance.Options.UseFont = true;
        lblTitle.Appearance.Options.UseForeColor = true;

        var lblSub = new LabelControl
        {
            Text = result.Passed
                ? "Tüm zorunlu kontroller eksiksiz. Raporu onaylayıp benzersiz QR doğrulama koduyla mühürleyebilirsiniz."
                : "Eksik bir maddenin üzerine çift tıklayarak doğrudan ilgili bölüme gidebilirsiniz. Zorunlu eksikler giderilmeden rapor tamamlanamaz.",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 20
        };
        lblSub.Appearance.Font = AppTheme.CaptionFont;
        lblSub.Appearance.ForeColor = Color.FromArgb(226, 232, 240);
        lblSub.Appearance.Options.UseFont = true;
        lblSub.Appearance.Options.UseForeColor = true;

        header.Controls.Add(lblSub);
        header.Controls.Add(lblTitle);

        view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.OptionsFind.AlwaysVisible = false;

        var rows = result.Issues.Select(i => new IssueRow(i, i.IsBlocking ? "Zorunlu" : "Uyarı", i.Category, i.Message)).ToList();
        grid.DataSource = rows;
        view.PopulateColumns();
        if (view.Columns[nameof(IssueRow.Source)] != null) view.Columns[nameof(IssueRow.Source)].Visible = false;
        if (view.Columns[nameof(IssueRow.Level)] != null) { view.Columns[nameof(IssueRow.Level)].Caption = "Öncelik"; view.Columns[nameof(IssueRow.Level)].Width = 96; }
        if (view.Columns[nameof(IssueRow.Category)] != null) { view.Columns[nameof(IssueRow.Category)].Caption = "Bölüm"; view.Columns[nameof(IssueRow.Category)].Width = 140; }
        if (view.Columns[nameof(IssueRow.Message)] != null) view.Columns[nameof(IssueRow.Message)].Caption = "Açıklama";
        view.BestFitColumns();

        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(IssueRow.Level))
            {
                bool blocking = e.CellValue?.ToString() == "Zorunlu";
                e.Appearance.BackColor = blocking ? AppTheme.DangerBg : AppTheme.WarningBg;
                e.Appearance.ForeColor = blocking ? AppTheme.DangerText : AppTheme.WarningText;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
        };

        void NavigateSelected()
        {
            if (view.GetFocusedRow() is IssueRow row)
            {
                SelectedIssueToNavigate = row.Source;
                DialogResult = DialogResult.Retry;
                Close();
            }
        }

        view.DoubleClick += (_, _) => NavigateSelected();

        var body = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.SurfaceBg, Padding = new Padding(16) };
        if (rows.Count == 0)
        {
            var okLabel = new LabelControl
            {
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None,
                Text = "✓  Hiçbir eksik veya uyarı bulunmadı.\nEkspertiz raporu onaylanmaya ve QR kod ile mühürlenmeye hazır."
            };
            okLabel.Appearance.Font = new Font("Segoe UI Semibold", 11.5f, FontStyle.Bold);
            okLabel.Appearance.ForeColor = AppTheme.SuccessText;
            okLabel.Appearance.BackColor = AppTheme.SuccessBg;
            okLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            okLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            okLabel.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            okLabel.Appearance.Options.UseFont = true;
            okLabel.Appearance.Options.UseForeColor = true;
            okLabel.Appearance.Options.UseBackColor = true;
            okLabel.Appearance.Options.UseTextOptions = true;
            body.Controls.Add(okLabel);
        }
        else
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(8) };
            card.Controls.Add(grid);
            AppTheme.ApplyBorder(card);
            body.Controls.Add(card);
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = AppTheme.CardBg, Padding = new Padding(16, 11, 16, 11) };

        if (rows.Count > 0)
        {
            var btnGo = new SimpleButton { Text = "→  Seçili Bölüme Git", Width = 170, Dock = DockStyle.Left };
            AppTheme.StyleSecondaryButton(btnGo);
            btnGo.Click += (_, _) => NavigateSelected();
            footer.Controls.Add(btnGo);
        }

        var rightBtns = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        var btnClose = new SimpleButton { Text = "Kapat", Width = 94, DialogResult = DialogResult.Cancel, Margin = new Padding(8, 0, 0, 0) };
        AppTheme.StyleSecondaryButton(btnClose);
        rightBtns.Controls.Add(btnClose);

        if (allowFinalizeAction)
        {
            var btnApprove = new SimpleButton
            {
                Text = "✓  Raporu Onayla ve QR Mühürle",
                Width = 236,
                Enabled = result.Passed,
                Margin = new Padding(8, 0, 0, 0)
            };
            AppTheme.StylePrimaryButton(btnApprove);
            btnApprove.Click += (_, _) =>
            {
                ApprovedToComplete = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            rightBtns.Controls.Add(btnApprove);
        }

        footer.Controls.Add(rightBtns);

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);
        body.BringToFront();
        CancelButton = btnClose;
    }

    private sealed record IssueRow(QualityCheckIssue Source, string Level, string Category, string Message);
}
