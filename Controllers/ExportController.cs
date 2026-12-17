using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniShowroom.Services;

namespace MiniShowroom.Controllers;

[Authorize]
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

    [HttpGet("conversion-funnel.xlsx")]
    public async Task<IActionResult> ExportConversionFunnelExcel(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? salesPerson = null,
        CancellationToken ct = default)
    {
        var bytes = await exportSvc.BuildConversionFunnelWorkbookAsync(from, to, salesPerson, ct);
        return File(bytes, ExcelMime, $"MiniShowroom-BaoCaoBI-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [HttpGet("conversion-funnel.pdf")]
    public async Task<IActionResult> ExportConversionFunnelPdf(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? salesPerson = null,
        CancellationToken ct = default)
    {
        var bytes = await exportSvc.BuildConversionFunnelPdfAsync(from, to, salesPerson, ct);
        return File(bytes, PdfMime, $"MiniShowroom-BaoCaoBI-{DateTime.Now:yyyyMMdd}.pdf");
    }

    [HttpGet("calculator-quote.xlsx")]
    public async Task<IActionResult> ExportCalculatorQuoteExcel([FromQuery] LoanSimulationRequest req, CancellationToken ct)
    {
        var bytes = await exportSvc.BuildCalculatorQuoteWorkbookAsync(req, ct);
        return File(bytes, ExcelMime, $"DuToan-TraGop-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [HttpGet("calculator-quote.pdf")]
    public async Task<IActionResult> ExportCalculatorQuotePdf([FromQuery] LoanSimulationRequest req, CancellationToken ct)
    {
        var bytes = await exportSvc.BuildCalculatorQuotePdfAsync(req, ct);
        return File(bytes, PdfMime, $"DuToan-TraGop-{DateTime.Now:yyyyMMdd}.pdf");
    }

    [HttpGet("enterprise-bi.xlsx")]
    public async Task<IActionResult> ExportEnterpriseBiExcel(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? salesPerson = null,
        CancellationToken ct = default)
    {
        var bytes = await exportSvc.BuildEnterpriseBiWorkbookAsync(from, to, salesPerson, ct);
        return File(bytes, ExcelMime, $"MiniShowroom-EnterpriseBI-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    [HttpGet("enterprise-bi.pdf")]
    public async Task<IActionResult> ExportEnterpriseBiPdf(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? salesPerson = null,
        CancellationToken ct = default)
    {
        var bytes = await exportSvc.BuildEnterpriseBiPdfAsync(from, to, salesPerson, ct);
        return File(bytes, PdfMime, $"MiniShowroom-EnterpriseBI-{DateTime.Now:yyyyMMdd}.pdf");
    }

    [HttpPost("table.xlsx")]
    public IActionResult ExportTableExcel([FromBody] ShowroomExportTableRequest req)
    {
        if (req.Columns is null || req.Columns.Count == 0)
            return BadRequest(new { error = "Cần danh sách Columns." });
        var bytes = exportSvc.BuildTableWorkbook(req);
        var name = SanitizeDownloadName(req.FileName, $"MiniShowroom-DuLieu-{DateTime.Now:yyyyMMdd}.xlsx");
        return File(bytes, ExcelMime, name);
    }

    [HttpPost("table.pdf")]
    public IActionResult ExportTablePdf([FromBody] ShowroomExportTableRequest req)
    {
        if (req.Columns is null || req.Columns.Count == 0)
            return BadRequest(new { error = "Cần danh sách Columns." });
        var bytes = exportSvc.BuildTablePdf(req);
        var name = SanitizeDownloadName(req.FileName, $"MiniShowroom-BaoCao-{DateTime.Now:yyyyMMdd}.pdf");
        return File(bytes, PdfMime, name);
    }

    private static string SanitizeDownloadName(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        var clean = new string(raw.Trim().Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '-').ToArray());
        return string.IsNullOrWhiteSpace(clean) ? fallback : clean;
    }
}
