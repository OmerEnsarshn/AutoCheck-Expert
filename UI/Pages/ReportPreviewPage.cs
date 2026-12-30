using AutoCheckExpert.Domain;
using AutoCheckExpert.Reports;
using AutoCheckExpert.Services;
using AutoCheckExpert.UI.Dialogs;
using AutoCheckExpert.UI.Theme;
using DevExpress.XtraEditors;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UI;

namespace AutoCheckExpert.UI.Pages;

public sealed class ReportPreviewPage : UserControl
{
    private readonly InspectionService inspectionService;
    private readonly IReportSummaryService summaryService;
    private readonly int inspectionId;
    private readonly Action<QualityCheckIssue> onNavigateToIssue;
    private readonly DocumentViewer viewer = new() { Dock = DockStyle.Fill };
    private InspectionXtraReport? activeReport;

    public ReportPreviewPage(
        InspectionService inspectionService,
        IReportSummaryService summaryService,
        int inspectionId,
        Action<QualityCheckIssue> onNavigateToIssue)
    {
        this.inspectionService = inspectionService;
        this.summaryService = summaryService;
        this.inspectionId = inspectionId;
        this.onNavigateToIssue = onNavigateToIssue;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.SurfaceBg;

        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.CardBg, Padding = new Padding(8) };
        card.Controls.Add(viewer);
        AppTheme.ApplyBorder(card);

        Controls.Add(card);
        LoadReport();
    }

    public void LoadReport()
    {
        var detail = inspectionService.GetDetail(inspectionId)
            ?? throw new InvalidOperationException("Ekspertiz kaydı bulunamadı.");

        if (string.IsNullOrWhiteSpace(detail.Inspection.Summary))
        {
            var autoSummary = summaryService.BuildDeterministicSummary(detail);
            inspectionService.SaveSummary(inspectionId, autoSummary, markReady: false);
            detail = inspectionService.GetDetail(inspectionId)!;
        }

        var profile = inspectionService.GetBusinessProfile();
        var qrPayload = inspectionService.BuildQrPayload(detail);
        activeReport = new InspectionXtraReport(detail, profile, qrPayload);
        activeReport.CreateDocument();
        viewer.DocumentSource = activeReport;
    }

    public void ExportPdf()
    {
        if (activeReport == null) LoadReport();
        var detail = inspectionService.GetDetail(inspectionId);
        var defaultFileName = detail == null
            ? $"AutoCheck_Rapor_{inspectionId}.pdf"
            : $"{detail.Inspection.ReportCode}_{detail.Vehicle.Plate.Replace(" ", "_")}.pdf";

        using var sfd = new SaveFileDialog
        {
            Title = "Ekspertiz Raporunu PDF Olarak Kaydet",
            Filter = "PDF Dosyası (*.pdf)|*.pdf",
            FileName = defaultFileName
        };

        if (sfd.ShowDialog(FindForm()) != DialogResult.OK) return;

        activeReport!.ExportToPdf(sfd.FileName);
        if (XtraMessageBox.Show($"PDF raporu başarıyla oluşturuldu:\n{sfd.FileName}\n\nDosyayı şimdi açmak ister misiniz?", "PDF Oluşturuldu", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = sfd.FileName,
                UseShellExecute = true
            });
        }
    }

    public void PrintReport()
    {
        if (activeReport == null) LoadReport();
        var tool = new ReportPrintTool(activeReport!);
        tool.PrintDialog();
    }

    public void CompleteWithQualityCheck()
    {
        var detail = inspectionService.GetDetail(inspectionId);
        if (detail == null) return;

        var qc = inspectionService.RunQualityCheck(inspectionId);
        using var dlg = new QualityCheckDialog(detail.Inspection.ReportCode, detail.Inspection.Package, qc, allowFinalizeAction: true);
        var res = dlg.ShowDialog(FindForm());

        if (res == DialogResult.Retry && dlg.SelectedIssueToNavigate != null)
        {
            onNavigateToIssue(dlg.SelectedIssueToNavigate);
            return;
        }

        if (res == DialogResult.OK && dlg.ApprovedToComplete)
        {
            var summary = string.IsNullOrWhiteSpace(detail.Inspection.Summary)
                ? summaryService.BuildDeterministicSummary(detail)
                : detail.Inspection.Summary;

            var reportNumber = inspectionService.CompleteAndSealReport(inspectionId, summary);
            LoadReport();
            XtraMessageBox.Show(
                $"Ekspertiz kalite kontrolünden geçti ve mühürlendi.\n\nBenzersiz Rapor No: {reportNumber}\nDurum: Rapor Hazır\n\nQR kod artık PDF raporunda ve Rapor Doğrulama ekranında aktiftir.",
                "Rapor Onaylandı ve Mühürlendi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }
}
