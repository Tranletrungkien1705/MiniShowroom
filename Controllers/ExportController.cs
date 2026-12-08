using Microsoft.AspNetCore.Mvc;
using MiniShowroom.Services;

namespace MiniShowroom.Controllers;

[ApiController]
[Route("api/v1/export")]
public class ExportController(IShowroomExportService exportSvc) : ControllerBase
{
    public const string ExcelMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string PdfMime = "application/pdf";

    [HttpGet("showroom.xlsx")]
    public async Task<IActionResult> ExportShowroomExcel(CancellationToken ct)
    {
        var bytes = await exportSvc.BuildShowroomWorkbookAsync(ct);
        return File(bytes, ExcelMime, $"MiniShowroom-DuLieu-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [HttpGet("showroom.pdf")]
    public async Task<IActionResult> ExportShowroomPdf(CancellationToken ct)
    {
        var bytes = await exportSvc.BuildShowroomSummaryPdfAsync(ct);
        return File(bytes, PdfMime, $"MiniShowroom-BaoCao-{DateTime.Now:yyyyMMdd}.pdf");
    }

    [HttpGet("models/{id:int}/quote.pdf")]
    public async Task<IActionResult> ExportModelQuotePdf(int id, CancellationToken ct)
    {
        var result = await exportSvc.BuildModelQuotePdfAsync(id, ct);
        if (result is null)
            return NotFound(new { error = "Không tìm thấy mẫu xe." });

        return File(result.Value.Bytes, PdfMime, result.Value.FileName);
    }

    [HttpGet("deals/{id:int}/proposal.pdf")]
    public async Task<IActionResult> ExportDealProposalPdf(int id, CancellationToken ct)
    {
        var result = await exportSvc.BuildDealProposalPdfAsync(id, ct);
        if (result is null)
            return NotFound(new { error = "Không tìm thấy thương vụ." });

        return File(result.Value.Bytes, PdfMime, result.Value.FileName);
    }
}
