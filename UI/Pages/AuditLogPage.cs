using System.Text.Json;
using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Pages;

/// <summary>
/// Salt-okunur İşlem Geçmişi (Audit Log) ekranı.
/// Tarih, kullanıcı, işlem türü, kayıt türü ve serbest metin filtreleri ile önceki/yeni değer görünümü sunar.
/// </summary>
public sealed class AuditLogPage : UserControl
{
    private readonly InspectionService inspectionService;

    private readonly DateEdit dtFrom = new();
    private readonly DateEdit dtTo = new();
    private readonly ComboBoxEdit cmbUser = new();
    private readonly ComboBoxEdit cmbAction = new();
    private readonly ComboBoxEdit cmbEntity = new();
    private readonly TextEdit txtSearch = new();

    private readonly GridControl grid = new() { Dock = DockStyle.Fill };
    private readonly GridView view;
    private readonly MemoEdit txtOldVal = new() { Dock = DockStyle.Fill };
    private readonly MemoEdit txtNewVal = new() { Dock = DockStyle.Fill };
    private readonly LabelControl lblSelectedMeta = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical };

    private List<AuditRow> rows = [];

    public AuditLogPage(InspectionService inspectionService)
    {
        this.inspectionService = inspectionService;
        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        var filterBar = BuildFilterBar();

        var split = new SplitContainerControl { Dock = DockStyle.Fill, BackColor = AppTheme.SurfaceBg };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 330, minLeftWidth: 540, minRightWidth: 280, maxRightWidth: 380, maxRightRatio: 0.30);
        split.Panel1.Padding = new Padding(0, 10, 10, 0);
        split.Panel2.Padding = new Padding(4, 10, 0, 0);

        view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.OptionsFind.AlwaysVisible = false;
        view.FocusedRowChanged += (_, _) => RenderDiff();
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(AuditRow.ActionType))
            {
                var action = e.CellValue?.ToString() ?? "";
                if (action.Contains("Silme"))
                {
                    e.Appearance.BackColor = AppTheme.DangerBg;
                    e.Appearance.ForeColor = AppTheme.DangerText;
                }
                else if (action.Contains("Oluşturma") || action.Contains("Onay") || action.Contains("Yedekleme"))
                {
                    e.Appearance.BackColor = AppTheme.SuccessBg;
                    e.Appearance.ForeColor = AppTheme.SuccessText;
                }
                else
                {
                    e.Appearance.BackColor = AppTheme.InfoBg;
                    e.Appearance.ForeColor = AppTheme.InfoText;
                }
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
        };

        var leftCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(10) };
        leftCard.Controls.Add(grid);
        AppTheme.ApplyBorder(leftCard);

        var rightCard = BuildDetailCard();

        split.Panel1.Controls.Add(leftCard);
        split.Panel2.Controls.Add(rightCard);

        Controls.Add(split);
        Controls.Add(filterBar);
        split.BringToFront();

        PopulateFilterChoices();
        Reload();
    }

    private Panel BuildFilterBar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = AppTheme.CardBg, Padding = new Padding(14, 10, 14, 10) };

        var gridLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 7, RowCount = 2, BackColor = AppTheme.CardBg };
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14));
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14));
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15));
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15));
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15));
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
        gridLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11));
        gridLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        dtFrom.Properties.NullText = "Başlangıç";
        dtTo.Properties.NullText = "Bitiş";
        cmbUser.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbAction.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        cmbEntity.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        txtSearch.Properties.NullValuePrompt = "Özet veya kayıt no...";

        foreach (Control c in new Control[] { dtFrom, dtTo, cmbUser, cmbAction, cmbEntity, txtSearch })
        {
            c.Dock = DockStyle.Fill;
            c.Margin = new Padding(0, 2, 8, 0);
        }

        var btnFilter = new SimpleButton { Text = "Filtrele", Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 2) };
        AppTheme.StylePrimaryButton(btnFilter);
        btnFilter.Click += (_, _) => Reload();

        LabelControl Cap(string text)
        {
            var l = new LabelControl { Text = text, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
            l.Appearance.Font = AppTheme.CaptionBoldFont;
            l.Appearance.ForeColor = AppTheme.SlateMuted;
            l.Appearance.Options.UseFont = true;
            l.Appearance.Options.UseForeColor = true;
            return l;
        }

        gridLayout.Controls.Add(Cap("Başlangıç Tarihi"), 0, 0);
        gridLayout.Controls.Add(Cap("Bitiş Tarihi"), 1, 0);
        gridLayout.Controls.Add(Cap("Kullanıcı"), 2, 0);
        gridLayout.Controls.Add(Cap("İşlem Türü"), 3, 0);
        gridLayout.Controls.Add(Cap("Kayıt Türü"), 4, 0);
        gridLayout.Controls.Add(Cap("Arama"), 5, 0);
        gridLayout.Controls.Add(Cap(""), 6, 0);

        gridLayout.Controls.Add(dtFrom, 0, 1);
        gridLayout.Controls.Add(dtTo, 1, 1);
        gridLayout.Controls.Add(cmbUser, 2, 1);
        gridLayout.Controls.Add(cmbAction, 3, 1);
        gridLayout.Controls.Add(cmbEntity, 4, 1);
        gridLayout.Controls.Add(txtSearch, 5, 1);
        gridLayout.Controls.Add(btnFilter, 6, 1);

        bar.Controls.Add(gridLayout);
        AppTheme.ApplyBorder(bar);
        return bar;
    }

    private Panel BuildDetailCard()
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(14) };

        var lblHead = new LabelControl { Text = "DEĞİŞİKLİK DETAYI (SALT-OKUNUR)", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 22 };
        lblHead.Appearance.Font = AppTheme.CaptionBoldFont;
        lblHead.Appearance.ForeColor = AppTheme.AccentBlue;
        lblHead.Appearance.Options.UseFont = true;
        lblHead.Appearance.Options.UseForeColor = true;

        lblSelectedMeta.Padding = new Padding(0, 4, 0, 10);
        lblSelectedMeta.Appearance.Font = AppTheme.BodyBoldFont;
        lblSelectedMeta.Appearance.ForeColor = AppTheme.NavyDark;
        lblSelectedMeta.Appearance.Options.UseFont = true;
        lblSelectedMeta.Appearance.Options.UseForeColor = true;

        var diffTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = AppTheme.CardBg };
        diffTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        diffTable.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        diffTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        diffTable.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        txtOldVal.Properties.ReadOnly = true;
        txtOldVal.Properties.WordWrap = true;
        txtOldVal.Properties.ScrollBars = ScrollBars.Vertical;
        txtOldVal.Properties.Appearance.Font = new Font("Consolas", 8.6f);
        txtOldVal.Properties.Appearance.ForeColor = AppTheme.Anthracite;
        txtOldVal.Properties.Appearance.BackColor = AppTheme.SubtleSurface;
        txtOldVal.Properties.Appearance.Options.UseFont = true;
        txtOldVal.Properties.Appearance.Options.UseForeColor = true;
        txtOldVal.Properties.Appearance.Options.UseBackColor = true;

        txtNewVal.Properties.ReadOnly = true;
        txtNewVal.Properties.WordWrap = true;
        txtNewVal.Properties.ScrollBars = ScrollBars.Vertical;
        txtNewVal.Properties.Appearance.Font = new Font("Consolas", 8.6f);
        txtNewVal.Properties.Appearance.ForeColor = AppTheme.NavyDark;
        txtNewVal.Properties.Appearance.BackColor = AppTheme.AccentBlueSoft;
        txtNewVal.Properties.Appearance.Options.UseFont = true;
        txtNewVal.Properties.Appearance.Options.UseForeColor = true;
        txtNewVal.Properties.Appearance.Options.UseBackColor = true;

        LabelControl SubCap(string t)
        {
            var l = new LabelControl { Text = t, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
            l.Appearance.Font = AppTheme.CaptionBoldFont;
            l.Appearance.ForeColor = AppTheme.SlateMuted;
            l.Appearance.TextOptions.VAlignment = VertAlignment.Bottom;
            l.Appearance.Options.UseFont = true;
            l.Appearance.Options.UseForeColor = true;
            l.Appearance.Options.UseTextOptions = true;
            return l;
        }

        diffTable.Controls.Add(SubCap("ÖNCEKİ DEĞERLER"), 0, 0);
        diffTable.Controls.Add(txtOldVal, 0, 1);
        diffTable.Controls.Add(SubCap("YENİ DEĞERLER"), 0, 2);
        diffTable.Controls.Add(txtNewVal, 0, 3);

        card.Controls.Add(diffTable);
        card.Controls.Add(lblSelectedMeta);
        card.Controls.Add(lblHead);
        diffTable.BringToFront();
        AppTheme.ApplyBorder(card);
        return card;
    }

    private void PopulateFilterChoices()
    {
        var all = inspectionService.GetAuditLogs();

        cmbUser.Properties.Items.Clear();
        cmbUser.Properties.Items.Add("Tümü");
        foreach (var u in all.Select(x => x.UserName).Distinct().OrderBy(x => x))
            cmbUser.Properties.Items.Add(u);
        cmbUser.SelectedIndex = 0;

        cmbAction.Properties.Items.Clear();
        cmbAction.Properties.Items.AddRange(new object[] { "Tümü", "Oluşturma", "Güncelleme", "Silme", "Onay / Mühürleme", "Manuel Yedekleme", "Otomatik Yedekleme", "Geri Yükleme" });
        cmbAction.SelectedIndex = 0;

        cmbEntity.Properties.Items.Clear();
        cmbEntity.Properties.Items.AddRange(new object[] { "Tümü", "Müşteri", "Araç", "Ekspertiz", "Bulgu", "Bulgu Fotoğrafı", "İşletme Ayarları", "Veritabanı" });
        cmbEntity.SelectedIndex = 0;
    }

    public void Reload()
    {
        DateTime? fromUtc = dtFrom.EditValue is DateTime df ? df.Date.ToUniversalTime() : null;
        DateTime? toUtc = dtTo.EditValue is DateTime dt ? dt.Date.AddDays(1).AddSeconds(-1).ToUniversalTime() : null;

        var entries = inspectionService.GetAuditLogs(fromUtc, toUtc, cmbUser.Text, cmbAction.Text, cmbEntity.Text, txtSearch.Text);
        rows = entries.Select(e =>
        {
            var localTime = DateTime.TryParse(e.TimestampUtc, out var parsed)
                ? parsed.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")
                : e.TimestampUtc;
            return new AuditRow(e, localTime, e.UserName, e.ActionType, e.EntityType, e.EntityId, e.EntitySummary);
        }).ToList();

        grid.DataSource = rows;
        view.PopulateColumns();
        view.OptionsView.ColumnAutoWidth = true;
        if (view.Columns[nameof(AuditRow.Source)] != null) view.Columns[nameof(AuditRow.Source)].Visible = false;
        if (view.Columns[nameof(AuditRow.Time)] != null)
        {
            var c = view.Columns[nameof(AuditRow.Time)];
            c.Caption = "Tarih / Saat";
            c.MinWidth = 132;
            c.MaxWidth = 152;
            c.Width = 140;
        }
        if (view.Columns[nameof(AuditRow.UserName)] != null)
        {
            var c = view.Columns[nameof(AuditRow.UserName)];
            c.Caption = "Kullanıcı";
            c.MinWidth = 96;
            c.MaxWidth = 140;
            c.Width = 115;
        }
        if (view.Columns[nameof(AuditRow.ActionType)] != null)
        {
            var c = view.Columns[nameof(AuditRow.ActionType)];
            c.Caption = "İşlem Türü";
            c.MinWidth = 104;
            c.MaxWidth = 145;
            c.Width = 122;
        }
        if (view.Columns[nameof(AuditRow.EntityType)] != null)
        {
            var c = view.Columns[nameof(AuditRow.EntityType)];
            c.Caption = "Kayıt Türü";
            c.MinWidth = 92;
            c.MaxWidth = 135;
            c.Width = 110;
        }
        if (view.Columns[nameof(AuditRow.EntityId)] != null)
        {
            var c = view.Columns[nameof(AuditRow.EntityId)];
            c.Caption = "ID";
            c.MinWidth = 44;
            c.MaxWidth = 64;
            c.Width = 52;
        }
        if (view.Columns[nameof(AuditRow.Summary)] != null)
        {
            var c = view.Columns[nameof(AuditRow.Summary)];
            c.Caption = "Özet";
            c.MinWidth = 180;
        }

        RenderDiff();
    }

    private void RenderDiff()
    {
        if (view.GetFocusedRow() is not AuditRow row)
        {
            lblSelectedMeta.Text = "Detayları görmek için bir işlem satırı seçin.";
            txtOldVal.Text = "";
            txtNewVal.Text = "";
            return;
        }

        var e = row.Source;
        lblSelectedMeta.Text = $"{row.Time}  ·  {e.UserName} ({e.UserRole})\n{e.ActionType} → {e.EntityType} #{e.EntityId} ({e.EntitySummary})";
        txtOldVal.Text = PrettyJson(e.OldValuesJson);
        txtNewVal.Text = PrettyJson(e.NewValuesJson);
    }

    private static string PrettyJson(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }
        catch { return raw; }
    }

    private sealed record AuditRow(AuditLogEntry Source, string Time, string UserName, string ActionType, string EntityType, string EntityId, string Summary);
}
