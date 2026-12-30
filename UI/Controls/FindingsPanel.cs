using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Dialogs;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace AutoCheckExpert.UI.Controls;

public sealed class FindingsPanel : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly int inspectionId;
    private readonly Action onChanged;

    private readonly GridControl grid = new() { Dock = DockStyle.Fill };
    private readonly GridView view;
    private readonly Panel detailPanel = new() { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(16), AutoScroll = true };
    private readonly Dictionary<string, SimpleButton> filterButtons = [];

    private List<Finding> allFindings = [];
    private Dictionary<int, int> photoCounts = [];
    private string activeFilter = "Tümü";

    public FindingsPanel(InspectionService inspectionService, int inspectionId, Action onChanged)
    {
        this.inspectionService = inspectionService;
        this.inspectionId = inspectionId;
        this.onChanged = onChanged;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;
        Padding = new Padding(12);

        var topBar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = AppTheme.CardBg, Padding = new Padding(12, 10, 12, 10) };
        var filterFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = AppTheme.CardBg };

        foreach (var f in new[] { "Tümü", "Kritik", "Dikkat", "Bilgi" })
        {
            var btn = new SimpleButton { Text = f, Width = 84, Margin = new Padding(0, 0, 6, 0) };
            btn.Click += (_, _) => { activeFilter = f; UpdateFilterStyles(); BindFiltered(); };
            filterButtons[f] = btn;
            filterFlow.Controls.Add(btn);
        }

        var rightBtns = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = AppTheme.CardBg };
        var btnAdd = new SimpleButton { Text = "＋ Bulgu Ekle", Width = 136, Margin = new Padding(8, 0, 0, 0) };
        var btnEdit = new SimpleButton { Text = "Düzenle", Width = 88, Margin = new Padding(8, 0, 0, 0) };
        var btnDel = new SimpleButton { Text = "Sil", Width = 68, Margin = new Padding(8, 0, 0, 0) };

        AppTheme.StylePrimaryButton(btnAdd);
        AppTheme.StyleSecondaryButton(btnEdit);
        AppTheme.StyleDangerButton(btnDel);

        btnAdd.Click += (_, _) => AddFinding();
        btnEdit.Click += (_, _) => EditSelected();
        btnDel.Click += (_, _) => DeleteSelected();

        rightBtns.Controls.Add(btnEdit);
        rightBtns.Controls.Add(btnDel);
        rightBtns.Controls.Add(btnAdd);

        topBar.Controls.Add(filterFlow);
        topBar.Controls.Add(rightBtns);
        filterFlow.BringToFront();
        AppTheme.ApplyBorder(topBar);

        view = new GridView(grid);
        AppTheme.ConfigureGrid(grid, view, editable: false);
        view.FocusedRowChanged += (_, _) => RenderDetail();
        view.DoubleClick += (_, _) => EditSelected();
        view.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(FindingGridRow.Severity) && e.Value != null)
                e.DisplayText = AppTheme.FormatStatusBadge(e.Value.ToString());
        };
        view.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(FindingGridRow.Severity))
            {
                var (bg, fg) = AppTheme.GetStatusColors(e.CellValue?.ToString());
                e.Appearance.BackColor = bg;
                e.Appearance.ForeColor = fg;
                e.Appearance.Font = AppTheme.BodyBoldFont;
            }
        };

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SurfaceBg
        };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 350, minLeftWidth: 480, minRightWidth: 300, maxRightWidth: 390, maxRightRatio: 0.32);
        split.Panel1.Padding = new Padding(0, 10, 8, 0);
        split.Panel2.Padding = new Padding(4, 10, 0, 0);

        var leftCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(10) };
        leftCard.Controls.Add(grid);
        AppTheme.ApplyBorder(leftCard);

        var rightCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        rightCard.Controls.Add(detailPanel);
        AppTheme.ApplyBorder(rightCard);

        split.Panel1.Controls.Add(leftCard);
        split.Panel2.Controls.Add(rightCard);

        Controls.Add(split);
        Controls.Add(topBar);
        split.BringToFront();

        UpdateFilterStyles();
        Reload();
    }

    public void Reload(int? focusFindingId = null)
    {
        var detail = inspectionService.GetDetail(inspectionId);
        allFindings = detail?.Findings.ToList() ?? [];
        photoCounts = (detail?.FindingPhotos ?? [])
            .GroupBy(p => p.FindingId)
            .ToDictionary(g => g.Key, g => g.Count());
        BindFiltered(focusFindingId);
    }

    private void UpdateFilterStyles()
    {
        foreach (var (key, btn) in filterButtons)
        {
            if (key == activeFilter) AppTheme.StylePrimaryButton(btn);
            else AppTheme.StyleSecondaryButton(btn);
        }
    }

    private void BindFiltered(int? focusFindingId = null)
    {
        var list = (activeFilter == "Tümü"
                ? allFindings
                : allFindings.Where(f => f.Severity == activeFilter))
            .Select(f => new FindingGridRow(
                f.Id, f.Severity, f.Category, f.RelatedPart, f.Description,
                photoCounts.GetValueOrDefault(f.Id, 0) > 0 ? $"📷 {photoCounts[f.Id]}" : "—"))
            .ToList();

        grid.DataSource = list;
        view.PopulateColumns();
        view.OptionsView.ColumnAutoWidth = true;
        if (view.Columns[nameof(FindingGridRow.Id)] != null) view.Columns[nameof(FindingGridRow.Id)].Visible = false;
        if (view.Columns[nameof(FindingGridRow.Severity)] != null) { var c = view.Columns[nameof(FindingGridRow.Severity)]; c.Caption = "Önem"; c.MinWidth = 84; c.MaxWidth = 104; }
        if (view.Columns[nameof(FindingGridRow.Category)] != null) { var c = view.Columns[nameof(FindingGridRow.Category)]; c.Caption = "Kategori"; c.MinWidth = 96; c.MaxWidth = 136; }
        if (view.Columns[nameof(FindingGridRow.RelatedPart)] != null) { var c = view.Columns[nameof(FindingGridRow.RelatedPart)]; c.Caption = "İlgili Parça"; c.MinWidth = 120; }
        if (view.Columns[nameof(FindingGridRow.Description)] != null) { var c = view.Columns[nameof(FindingGridRow.Description)]; c.Caption = "Açıklama"; c.MinWidth = 160; }
        if (view.Columns[nameof(FindingGridRow.PhotoInfo)] != null) { var c = view.Columns[nameof(FindingGridRow.PhotoInfo)]; c.Caption = "Foto"; c.MinWidth = 54; c.MaxWidth = 72; }

        if (focusFindingId.HasValue)
        {
            int idx = list.FindIndex(x => x.Id == focusFindingId.Value);
            if (idx >= 0) view.FocusedRowHandle = view.GetRowHandle(idx);
        }

        RenderDetail();
    }

    private Finding? GetSelectedFinding() =>
        view.GetFocusedRow() is FindingGridRow row
            ? allFindings.FirstOrDefault(f => f.Id == row.Id)
            : null;

    private void RenderDetail()
    {
        detailPanel.SuspendLayout();
        detailPanel.Controls.Clear();

        var f = GetSelectedFinding();
        if (f == null)
        {
            var empty = new LabelControl { Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Text = "Bulgu detayını ve fotoğraflarını görmek için listeden bir kayıt seçin veya yeni bulgu ekleyin." };
            empty.Appearance.ForeColor = AppTheme.SlateMuted;
            empty.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            empty.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            empty.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            empty.Appearance.Options.UseForeColor = true;
            empty.Appearance.Options.UseTextOptions = true;
            detailPanel.Controls.Add(empty);
            detailPanel.ResumeLayout();
            return;
        }

        var photos = inspectionService.GetPhotosByFinding(f.Id);

        var (bg, fg) = AppTheme.GetStatusColors(f.Severity);
        var badge = new LabelControl
        {
            Text = $"  {AppTheme.FormatStatusBadge(f.Severity).ToUpperInvariant()}  ·  {f.Category}  ",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 30
        };
        badge.Appearance.BackColor = bg;
        badge.Appearance.ForeColor = fg;
        badge.Appearance.Font = AppTheme.BodyBoldFont;
        badge.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        badge.Appearance.Options.UseBackColor = true;
        badge.Appearance.Options.UseForeColor = true;
        badge.Appearance.Options.UseFont = true;
        badge.Appearance.Options.UseTextOptions = true;

        var title = new LabelControl { Text = f.RelatedPart, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(0, 10, 0, 6) };
        title.Appearance.Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
        title.Appearance.ForeColor = AppTheme.NavyDark;
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;

        var lblDescTitle = MakeCaption("BULGU AÇIKLAMASI");
        var lblDesc = MakeBody(f.Description);
        var lblRecTitle = MakeCaption("UZMAN ÖNERİSİ");
        var lblRec = MakeBody(string.IsNullOrWhiteSpace(f.Recommendation) ? "Ek öneri belirtilmedi." : f.Recommendation);

        // Fotoğraflar Bölümü Başlığı + Ekle Butonu
        var photoHeader = new Panel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(0, 8, 0, 4), BackColor = AppTheme.CardBg };
        var lblPhotoHead = new LabelControl { Text = $"BULGU FOTOĞRAFLARI ({photos.Count})", Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        lblPhotoHead.Appearance.Font = AppTheme.CaptionBoldFont;
        lblPhotoHead.Appearance.ForeColor = AppTheme.SlateMuted;
        lblPhotoHead.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblPhotoHead.Appearance.Options.UseFont = true;
        lblPhotoHead.Appearance.Options.UseForeColor = true;
        lblPhotoHead.Appearance.Options.UseTextOptions = true;

        var btnAddPhoto = new SimpleButton { Text = "＋ Fotoğraf Ekle", Width = 128, Dock = DockStyle.Right };
        AppTheme.StylePrimaryButton(btnAddPhoto);
        btnAddPhoto.Height = 28;
        btnAddPhoto.Click += (_, _) => AddPhotosToFinding(f);

        photoHeader.Controls.Add(lblPhotoHead);
        photoHeader.Controls.Add(btnAddPhoto);
        lblPhotoHead.BringToFront();

        // Fotoğraf Kartları
        var photoListPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = AppTheme.CardBg,
            Padding = new Padding(0, 6, 0, 12)
        };

        int cardW = Math.Max(260, detailPanel.ClientSize.Width - 44);
        if (photos.Count == 0)
        {
            var noPhoto = MakeBody("Bu bulguya henüz fotoğraf eklenmedi. PDF raporunda görünmesi için fotoğraf ekleyebilirsiniz.");
            noPhoto.Appearance.ForeColor = AppTheme.SlateMuted;
            noPhoto.Width = cardW;
            photoListPanel.Controls.Add(noPhoto);
        }
        else
        {
            foreach (var photo in photos)
                photoListPanel.Controls.Add(BuildPhotoCard(f, photo, cardW));
        }

        // Dock = Top sırası: son eklenen en üstte görünür
        detailPanel.Controls.Add(photoListPanel);
        detailPanel.Controls.Add(photoHeader);
        detailPanel.Controls.Add(lblRec);
        detailPanel.Controls.Add(lblRecTitle);
        detailPanel.Controls.Add(lblDesc);
        detailPanel.Controls.Add(lblDescTitle);
        detailPanel.Controls.Add(title);
        detailPanel.Controls.Add(badge);

        detailPanel.ResumeLayout();
    }

    private Panel BuildPhotoCard(Finding finding, FindingPhoto photo, int width)
    {
        var card = new Panel
        {
            Width = width,
            Height = 166,
            BackColor = AppTheme.SubtleSurface,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(8)
        };
        AppTheme.ApplyBorder(card);

        var pic = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 96,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(226, 232, 240),
            Cursor = Cursors.Hand
        };

        var img = LoadImageUnlocked(photo.FilePath);
        if (img != null)
            pic.Image = img;
        pic.Click += (_, _) => ShowFullPhotoViewer(photo);

        var lblCap = new LabelControl
        {
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 20,
            Text = string.IsNullOrWhiteSpace(photo.Caption) ? Path.GetFileName(photo.FilePath) : photo.Caption
        };
        lblCap.Appearance.Font = AppTheme.CaptionBoldFont;
        lblCap.Appearance.ForeColor = AppTheme.Anthracite;
        lblCap.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblCap.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lblCap.Appearance.Options.UseFont = true;
        lblCap.Appearance.Options.UseForeColor = true;
        lblCap.Appearance.Options.UseTextOptions = true;

        var btnBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 30, WrapContents = false, BackColor = AppTheme.SubtleSurface };
        var btnView = MakeMiniBtn("Görüntüle", 72, () => ShowFullPhotoViewer(photo));
        var btnCap = MakeMiniBtn("Açıklama", 72, () => EditPhotoCaption(finding.Id, photo));
        var btnReplace = MakeMiniBtn("Değiştir", 66, () => ReplacePhoto(finding.Id, photo));
        var btnRemove = MakeMiniBtn("Sil", 44, () => RemovePhoto(finding.Id, photo), danger: true);

        btnBar.Controls.Add(btnView);
        btnBar.Controls.Add(btnCap);
        btnBar.Controls.Add(btnReplace);
        btnBar.Controls.Add(btnRemove);

        card.Controls.Add(btnBar);
        card.Controls.Add(lblCap);
        card.Controls.Add(pic);
        return card;
    }

    private static SimpleButton MakeMiniBtn(string text, int width, Action onClick, bool danger = false)
    {
        var b = new SimpleButton { Text = text, Width = width, Margin = new Padding(0, 2, 4, 0) };
        if (danger) AppTheme.StyleDangerButton(b);
        else AppTheme.StyleSecondaryButton(b);
        b.Height = 26;
        b.Appearance.Font = AppTheme.CaptionFont;
        b.Click += (_, _) => onClick();
        return b;
    }

    private void AddPhotosToFinding(Finding finding)
    {
        using var ofd = new OpenFileDialog
        {
            Title = $"'{finding.RelatedPart}' Bulgusuna Fotoğraf Ekle",
            Filter = "Görsel Dosyaları (*.jpg;*.jpeg;*.png;*.bmp;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.webp",
            Multiselect = true
        };
        if (ofd.ShowDialog(FindForm()) != DialogResult.OK || ofd.FileNames.Length == 0) return;

        var defaultCaption = ofd.FileNames.Length == 1
            ? XtraInputBox.Show("Fotoğraf için kısa bir açıklama girin (isteğe bağlı):", "Fotoğraf Açıklaması", finding.RelatedPart) ?? ""
            : "";

        try
        {
            foreach (var file in ofd.FileNames)
                inspectionService.AddFindingPhoto(inspectionId, finding.Id, file, defaultCaption);

            Reload(finding.Id);
            onChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Fotoğraf Eklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void EditPhotoCaption(int findingId, FindingPhoto photo)
    {
        var newCap = XtraInputBox.Show("Fotoğraf açıklamasını düzenleyin:", "Açıklama Düzenle", photo.Caption);
        if (newCap == null) return;
        inspectionService.UpdateFindingPhotoCaption(photo, newCap);
        Reload(findingId);
        onChanged();
    }

    private void ReplacePhoto(int findingId, FindingPhoto photo)
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Yeni Fotoğraf Seç",
            Filter = "Görsel Dosyaları (*.jpg;*.jpeg;*.png;*.bmp;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.webp"
        };
        if (ofd.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            inspectionService.ReplaceFindingPhoto(photo, ofd.FileName);
            Reload(findingId);
            onChanged();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Fotoğraf Değiştirilemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RemovePhoto(int findingId, FindingPhoto photo)
    {
        if (XtraMessageBox.Show("Bu fotoğrafı silmek istiyor musunuz?", "Fotoğraf Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        inspectionService.DeleteFindingPhoto(photo);
        Reload(findingId);
        onChanged();
    }

    private void ShowFullPhotoViewer(FindingPhoto photo)
    {
        var img = LoadImageUnlocked(photo.FilePath);
        if (img == null)
        {
            XtraMessageBox.Show("Fotoğraf dosyası diskte bulunamadı:\n" + photo.FilePath, "Dosya Bulunamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new XtraForm
        {
            Text = string.IsNullOrWhiteSpace(photo.Caption) ? "Bulgu Fotoğrafı" : $"Bulgu Fotoğrafı — {photo.Caption}",
            Size = new Size(860, 620),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = AppTheme.NavyDark
        };

        var pic = new PictureBox { Dock = DockStyle.Fill, Image = img, SizeMode = PictureBoxSizeMode.Zoom, BackColor = AppTheme.NavyDark };
        var cap = new LabelControl
        {
            Dock = DockStyle.Bottom,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 40,
            Padding = new Padding(14, 8, 14, 8),
            Text = string.IsNullOrWhiteSpace(photo.Caption) ? Path.GetFileName(photo.FilePath) : photo.Caption
        };
        cap.Appearance.BackColor = Color.FromArgb(10, 20, 34);
        cap.Appearance.ForeColor = Color.White;
        cap.Appearance.Font = AppTheme.BodyBoldFont;
        cap.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        cap.Appearance.Options.UseBackColor = true;
        cap.Appearance.Options.UseForeColor = true;
        cap.Appearance.Options.UseFont = true;
        cap.Appearance.Options.UseTextOptions = true;

        dlg.Controls.Add(pic);
        dlg.Controls.Add(cap);
        pic.BringToFront();
        dlg.ShowDialog(FindForm());
        img.Dispose();
    }

    private static Image? LoadImageUnlocked(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            var bytes = File.ReadAllBytes(path);
            using var ms = new MemoryStream(bytes);
            return Image.FromStream(ms);
        }
        catch
        {
            return null;
        }
    }

    private static LabelControl MakeCaption(string text)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 22, Padding = new Padding(0, 8, 0, 0) };
        l.Appearance.Font = AppTheme.CaptionBoldFont;
        l.Appearance.ForeColor = AppTheme.SlateMuted;
        l.Appearance.Options.UseFont = true;
        l.Appearance.Options.UseForeColor = true;
        return l;
    }

    private static LabelControl MakeBody(string text)
    {
        var l = new LabelControl { Text = text, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(0, 4, 0, 6) };
        l.Appearance.Font = AppTheme.BodyFont;
        l.Appearance.ForeColor = AppTheme.Anthracite;
        l.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        l.Appearance.Options.UseFont = true;
        l.Appearance.Options.UseForeColor = true;
        l.Appearance.Options.UseTextOptions = true;
        return l;
    }

    private void AddFinding()
    {
        using var dlg = new FindingEditDialog(inspectionId);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultFinding == null) return;
        var id = inspectionService.SaveFinding(dlg.ResultFinding);
        Reload(id);
        onChanged();
    }

    private void EditSelected()
    {
        var selected = GetSelectedFinding();
        if (selected == null) return;
        using var dlg = new FindingEditDialog(inspectionId, selected);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.ResultFinding == null) return;
        inspectionService.SaveFinding(dlg.ResultFinding);
        Reload(selected.Id);
        onChanged();
    }

    private void DeleteSelected()
    {
        var selected = GetSelectedFinding();
        if (selected == null) return;
        if (XtraMessageBox.Show($"'{selected.RelatedPart}' bulgusu ve varsa bağlı fotoğrafları silinsin mi?", "Bulgu Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        inspectionService.DeleteFinding(selected.Id);
        Reload();
        onChanged();
    }

    private sealed record FindingGridRow(int Id, string Severity, string Category, string RelatedPart, string Description, string PhotoInfo);
}
