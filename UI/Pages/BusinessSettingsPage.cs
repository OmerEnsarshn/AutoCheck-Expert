using AutoCheckExpert.Data;
using AutoCheckExpert.Domain;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraLayout;

namespace AutoCheckExpert.UI.Pages;

public sealed class BusinessSettingsPage : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly BackupService backupService;
    private readonly IAutoCheckRepository repository;
    private readonly Action onBackupSettingsChanged;
    private readonly Action onDatabaseRestored;

    private readonly TextEdit txtBusinessName = new();
    private readonly TextEdit txtOwnerName = new();
    private readonly TextEdit txtDefaultTech = new();
    private readonly TextEdit txtPhone = new();
    private readonly TextEdit txtEmail = new();
    private readonly TextEdit txtAddress = new();
    private readonly TextEdit txtWebsite = new();
    private readonly TextEdit txtTaxOffice = new();
    private readonly TextEdit txtTaxNumber = new();
    private readonly TextEdit txtReportTitle = new();
    private readonly MemoEdit txtReportFooter = new();
    private readonly TextEdit txtSignature = new();
    private readonly PictureEdit picLogo = new();

    private readonly ButtonEdit txtBackupDir = new();
    private readonly CheckEdit chkAutoBackup = new() { Text = "Otomatik yedeklemeyi etkinleştir" };
    private readonly SpinEdit spnBackupInterval = new();
    private readonly LabelControl lblLastBackup = new();
    private readonly GridControl backupGrid = new() { Dock = DockStyle.Fill };
    private readonly GridView backupView;

    private string currentLogoPath = "";
    private string lastBackupAt = "";

    public BusinessSettingsPage(
        InspectionService inspectionService,
        BackupService backupService,
        IAutoCheckRepository repository,
        Action onBackupSettingsChanged,
        Action onDatabaseRestored)
    {
        this.inspectionService = inspectionService;
        this.backupService = backupService;
        this.repository = repository;
        this.onBackupSettingsChanged = onBackupSettingsChanged;
        this.onDatabaseRestored = onDatabaseRestored;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;
        backupView = new GridView(backupGrid);

        var profile = inspectionService.GetBusinessProfile();
        LoadValues(profile);

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SurfaceBg
        };
        AppTheme.ConfigureResponsiveRightPanel(split, rightPanelWidth: 350, minLeftWidth: 520, minRightWidth: 310, maxRightWidth: 390, maxRightRatio: 0.32);
        split.Panel1.Padding = new Padding(0, 0, 10, 0);
        split.Panel2.Padding = new Padding(4, 0, 0, 0);

        split.Panel1.Controls.Add(BuildProfileFormCard());
        split.Panel2.Controls.Add(BuildSideCards());
        Controls.Add(split);

        RefreshBackupList();
    }

    private void LoadValues(BusinessProfile p)
    {
        txtBusinessName.Text = p.BusinessName;
        txtOwnerName.Text = p.OwnerName;
        txtDefaultTech.Text = p.DefaultTechnician;
        txtPhone.Text = p.Phone;
        txtEmail.Text = p.Email;
        txtAddress.Text = p.Address;
        txtWebsite.Text = p.Website;
        txtTaxOffice.Text = p.TaxOffice;
        txtTaxNumber.Text = p.TaxNumber;
        txtReportTitle.Text = p.ReportTitle;
        txtReportFooter.Text = p.ReportFooter;
        txtSignature.Text = p.SignatureText;
        currentLogoPath = p.LogoPath;
        txtBackupDir.Text = p.BackupDirectory;
        chkAutoBackup.Checked = p.AutoBackupEnabled;
        spnBackupInterval.Properties.IsFloatValue = false;
        spnBackupInterval.Properties.MinValue = 5;
        spnBackupInterval.Properties.MaxValue = 1440;
        spnBackupInterval.EditValue = Math.Max(5, p.AutoBackupIntervalMinutes);
        lastBackupAt = p.LastBackupAt;
        UpdateLastBackupLabel();
        RefreshLogoPreview();
    }

    private void UpdateLastBackupLabel()
    {
        lblLastBackup.Text = DateTime.TryParse(lastBackupAt, out var dt)
            ? $"Son yedekleme: {dt:dd.MM.yyyy HH:mm:ss}"
            : "Henüz yedek alınmadı.";
    }

    private Panel BuildProfileFormCard()
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(14) };

        txtBackupDir.Properties.Buttons[0].Kind = ButtonPredefines.Ellipsis;
        txtBackupDir.ButtonClick += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog { Description = "Yedekleme klasörünü seçin", SelectedPath = txtBackupDir.Text };
            if (fbd.ShowDialog(FindForm()) == DialogResult.OK)
                txtBackupDir.Text = fbd.SelectedPath;
        };

        var layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg };
        layout.BeginUpdate();
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DefaultBoolean.True;
        root.GroupBordersVisible = false;

        var grpCompany = root.AddGroup("İŞLETME VE İLETİŞİM BİLGİLERİ");
        StyleGroup(grpCompany);
        AddPair(grpCompany, "İşletme Adı *", txtBusinessName, "Yetkili Ad Soyad", txtOwnerName);
        AddPair(grpCompany, "Varsayılan Teknisyen", txtDefaultTech, "Telefon", txtPhone);
        AddPair(grpCompany, "E-posta", txtEmail, "Web Sitesi", txtWebsite);
        AddField(grpCompany, "Adres", txtAddress);
        AddPair(grpCompany, "Vergi Dairesi", txtTaxOffice, "Vergi Numarası", txtTaxNumber);

        var grpReport = root.AddGroup("RAPOR ŞABLONU VE İMZA");
        StyleGroup(grpReport);
        AddPair(grpReport, "Rapor Başlığı *", txtReportTitle, "İmza / Yetkili Satırı", txtSignature);

        var footerItem = AddField(grpReport, "Rapor Alt Bilgisi (Yasal Not)", txtReportFooter);
        footerItem.SizeConstraintsType = SizeConstraintsType.Custom;
        footerItem.MinSize = new Size(100, 62);
        footerItem.MaxSize = new Size(0, 76);

        var grpBackup = root.AddGroup("OTOMATİK YEDEKLEME AYARLARI");
        StyleGroup(grpBackup);
        AddField(grpBackup, "Yedekleme Klasörü", txtBackupDir);
        AddPair(grpBackup, "Otomatik Yedekleme", chkAutoBackup, "Yedekleme Aralığı (Dakika)", spnBackupInterval);

        layout.EndUpdate();

        card.Controls.Add(layout);
        AppTheme.ApplyBorder(card);
        return card;
    }

    private Panel BuildSideCards()
    {
        var container = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = AppTheme.SurfaceBg };
        container.RowStyles.Add(new RowStyle(SizeType.Absolute, 215));
        container.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. Logo Kartı
        var logoCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(14), Margin = new Padding(0, 0, 0, 10) };
        var lblLogo = new LabelControl { Text = "KURUMSAL RAPOR LOGOSU", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 24 };
        lblLogo.Appearance.Font = AppTheme.SectionTitleFont;
        lblLogo.Appearance.ForeColor = AppTheme.NavyDark;
        lblLogo.Appearance.Options.UseFont = true;
        lblLogo.Appearance.Options.UseForeColor = true;

        picLogo.Dock = DockStyle.Fill;
        picLogo.Properties.SizeMode = PictureSizeMode.Zoom;
        picLogo.Properties.NullText = "Logo seçilmedi (isteğe bağlı)";
        picLogo.Properties.ShowMenu = false;

        var logoBtns = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(0, 8, 0, 0), BackColor = AppTheme.CardBg };
        var btnPick = new SimpleButton { Text = "Logo Seç...", Width = 122, Dock = DockStyle.Left };
        var btnClear = new SimpleButton { Text = "Kaldır", Width = 84, Dock = DockStyle.Right };
        AppTheme.StylePrimaryButton(btnPick);
        AppTheme.StyleSecondaryButton(btnClear);

        btnPick.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Title = "İşletme Logosu Seç", Filter = "Görsel Dosyaları (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
            if (ofd.ShowDialog(FindForm()) == DialogResult.OK)
            {
                currentLogoPath = ofd.FileName;
                RefreshLogoPreview();
            }
        };
        btnClear.Click += (_, _) => { currentLogoPath = ""; RefreshLogoPreview(); };

        logoBtns.Controls.Add(btnPick);
        logoBtns.Controls.Add(btnClear);

        logoCard.Controls.Add(picLogo);
        logoCard.Controls.Add(logoBtns);
        logoCard.Controls.Add(lblLogo);
        picLogo.BringToFront();
        AppTheme.ApplyBorder(logoCard);

        // 2. Veritabanı Yedekleme & Geri Yükleme Kartı
        var dbCard = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(14) };
        var lblDbTitle = new LabelControl { Text = $"VERİTABANI YEDEKLEME ({repository.StorageDescription})", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 22 };
        lblDbTitle.Appearance.Font = AppTheme.CaptionBoldFont;
        lblDbTitle.Appearance.ForeColor = AppTheme.NavyDark;
        lblDbTitle.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        lblDbTitle.Appearance.Options.UseFont = true;
        lblDbTitle.Appearance.Options.UseForeColor = true;
        lblDbTitle.Appearance.Options.UseTextOptions = true;

        lblLastBackup.Dock = DockStyle.Top;
        lblLastBackup.AutoSizeMode = LabelAutoSizeMode.None;
        lblLastBackup.Height = 20;
        lblLastBackup.Appearance.Font = AppTheme.CaptionFont;
        lblLastBackup.Appearance.ForeColor = AppTheme.SlateMuted;
        lblLastBackup.Appearance.Options.UseFont = true;
        lblLastBackup.Appearance.Options.UseForeColor = true;

        AppTheme.ConfigureGrid(backupGrid, backupView, editable: false);
        backupView.OptionsFind.AlwaysVisible = false;
        backupView.RowHeight = 28;

        var actionRow = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = AppTheme.CardBg
        };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

        var btnBackupNow = new SimpleButton { Text = "Yedek Al", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };
        var btnRestore = new SimpleButton { Text = "Geri Yükle", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };
        var btnTest = new SimpleButton { Text = "Bağlantı", Dock = DockStyle.Fill, Margin = new Padding(0) };
        AppTheme.StylePrimaryButton(btnBackupNow);
        AppTheme.StyleDangerButton(btnRestore);
        AppTheme.StyleSecondaryButton(btnTest);

        btnBackupNow.Click += (_, _) => CreateManualBackup();
        btnRestore.Click += (_, _) => RestoreSelectedBackup();
        btnTest.Click += (_, _) =>
        {
            var opts = DatabaseOptions.Load();
            var (ok, msg) = DatabaseInitializer.TestConnection(opts);
            XtraMessageBox.Show(msg, ok ? "Bağlantı Başarılı" : "Bağlantı Hatası", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };

        actionRow.Controls.Add(btnBackupNow, 0, 0);
        actionRow.Controls.Add(btnRestore, 1, 0);
        actionRow.Controls.Add(btnTest, 2, 0);

        dbCard.Controls.Add(backupGrid);
        dbCard.Controls.Add(actionRow);
        dbCard.Controls.Add(lblLastBackup);
        dbCard.Controls.Add(lblDbTitle);
        backupGrid.BringToFront();
        AppTheme.ApplyBorder(dbCard);

        container.Controls.Add(logoCard, 0, 0);
        container.Controls.Add(dbCard, 0, 1);
        return container;
    }

    private void RefreshBackupList()
    {
        try
        {
            var list = backupService.ListBackups()
                .Select(b => new BackupRow(b, b.FileName, b.CreatedAt.ToString("dd.MM.yyyy HH:mm"), $"{b.SizeBytes / 1024.0:N1} KB"))
                .ToList();

            backupGrid.DataSource = list;
            backupView.PopulateColumns();
            backupView.OptionsView.ColumnAutoWidth = true;
            if (backupView.Columns[nameof(BackupRow.Source)] != null) backupView.Columns[nameof(BackupRow.Source)].Visible = false;
            if (backupView.Columns[nameof(BackupRow.FileName)] != null) { backupView.Columns[nameof(BackupRow.FileName)].Caption = "Yedek Dosyası"; backupView.Columns[nameof(BackupRow.FileName)].MinWidth = 120; }
            if (backupView.Columns[nameof(BackupRow.Date)] != null) { backupView.Columns[nameof(BackupRow.Date)].Caption = "Tarih"; backupView.Columns[nameof(BackupRow.Date)].MinWidth = 96; backupView.Columns[nameof(BackupRow.Date)].MaxWidth = 118; }
            if (backupView.Columns[nameof(BackupRow.Size)] != null) { backupView.Columns[nameof(BackupRow.Size)].Caption = "Boyut"; backupView.Columns[nameof(BackupRow.Size)].MinWidth = 58; backupView.Columns[nameof(BackupRow.Size)].MaxWidth = 74; }
        }
        catch { }
    }

    private void CreateManualBackup()
    {
        try
        {
            var info = backupService.CreateBackup(isAutomatic: false);
            lastBackupAt = DateTime.Now.ToString("O");
            UpdateLastBackupLabel();
            RefreshBackupList();
            XtraMessageBox.Show($"Veritabanı yedeği başarıyla alındı:\n{info.FullPath}", "Yedekleme Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show("Yedekleme başarısız oldu:\n" + ex.Message, "Yedekleme Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RestoreSelectedBackup()
    {
        string? path = (backupView.GetFocusedRow() as BackupRow)?.Source.FullPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            using var ofd = new OpenFileDialog { Title = "Geri Yüklenecek Yedek Dosyasını Seçin", Filter = "SQLite Yedek (*.db)|*.db", InitialDirectory = backupService.GetBackupDirectory() };
            if (ofd.ShowDialog(FindForm()) != DialogResult.OK) return;
            path = ofd.FileName;
        }

        if (XtraMessageBox.Show(
                $"Veritabanı '{Path.GetFileName(path)}' yedeğinden geri yüklenecek.\n\nDevam etmeden önce mevcut veritabanınızın otomatik güvenlik yedeği (pre_restore_...) alınacaktır. Onaylıyor musunuz?",
                "Yedekten Geri Yükleme Onayı",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            var safety = backupService.RestoreFromBackup(path);
            RefreshBackupList();
            XtraMessageBox.Show($"Veritabanı başarıyla geri yüklendi.\nÖnceki veritabanınızın güvenlik yedeği: {safety.FileName}", "Geri Yükleme Tamamlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            onDatabaseRestored();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show("Geri yükleme başarısız oldu:\n" + ex.Message, "Geri Yükleme Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RefreshLogoPreview()
    {
        if (!string.IsNullOrWhiteSpace(currentLogoPath) && File.Exists(currentLogoPath))
        {
            try
            {
                var bytes = File.ReadAllBytes(currentLogoPath);
                using var ms = new MemoryStream(bytes);
                picLogo.Image = Image.FromStream(ms);
                return;
            }
            catch { }
        }
        picLogo.Image = null;
    }

    public void SaveSettings()
    {
        var profile = new BusinessProfile(
            Id: 1,
            BusinessName: txtBusinessName.Text.Trim(),
            OwnerName: txtOwnerName.Text.Trim(),
            Phone: txtPhone.Text.Trim(),
            Email: txtEmail.Text.Trim(),
            Address: txtAddress.Text.Trim(),
            Website: txtWebsite.Text.Trim(),
            TaxOffice: txtTaxOffice.Text.Trim(),
            TaxNumber: txtTaxNumber.Text.Trim(),
            LogoPath: currentLogoPath,
            ReportTitle: txtReportTitle.Text.Trim(),
            ReportFooter: txtReportFooter.Text.Trim(),
            SignatureText: txtSignature.Text.Trim(),
            DefaultTechnician: txtDefaultTech.Text.Trim(),
            BackupDirectory: txtBackupDir.Text.Trim(),
            AutoBackupEnabled: chkAutoBackup.Checked,
            AutoBackupIntervalMinutes: Math.Max(5, Convert.ToInt32(spnBackupInterval.Value)),
            LastBackupAt: lastBackupAt);

        inspectionService.SaveBusinessProfile(profile);
        if (!string.IsNullOrWhiteSpace(profile.DefaultTechnician))
            CurrentUserContext.UserName = profile.DefaultTechnician;

        onBackupSettingsChanged();
        RefreshBackupList();
        XtraMessageBox.Show("İşletme ve yedekleme ayarları kaydedildi.", "Ayarlar Kaydedildi", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void StyleGroup(LayoutControlGroup grp)
    {
        grp.AppearanceGroup.Font = AppTheme.CaptionBoldFont;
        grp.AppearanceGroup.ForeColor = AppTheme.AccentBlue;
        grp.AppearanceGroup.Options.UseFont = true;
        grp.AppearanceGroup.Options.UseForeColor = true;
        grp.Padding = new DevExpress.XtraLayout.Utils.Padding(8, 8, 6, 6);
    }

    private static LayoutControlItem AddField(LayoutControlGroup root, string caption, Control control)
    {
        var item = root.AddItem(caption, control);
        StyleItem(item);
        return item;
    }

    private static void AddPair(LayoutControlGroup root, string c1, Control ctrl1, string c2, Control ctrl2)
    {
        var left = root.AddItem(c1, ctrl1);
        StyleItem(left);
        var right = root.AddItem(c2, ctrl2, left, DevExpress.XtraLayout.Utils.InsertType.Right);
        StyleItem(right);
    }

    private static void StyleItem(LayoutControlItem item)
    {
        item.TextLocation = Locations.Top;
        item.AppearanceItemCaption.Font = AppTheme.BodyBoldFont;
        item.AppearanceItemCaption.ForeColor = AppTheme.Anthracite;
        item.AppearanceItemCaption.Options.UseFont = true;
        item.AppearanceItemCaption.Options.UseForeColor = true;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(4, 4, 3, 5);
    }

    private sealed record BackupRow(BackupFileInfo Source, string FileName, string Date, string Size);
}
