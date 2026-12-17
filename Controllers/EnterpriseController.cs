using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniShowroom.Models;
using MiniShowroom.Services;

namespace MiniShowroom.Controllers;

[Authorize]
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public class EnterpriseController(IEnterpriseShowroomService entSvc, IShowroomExportService exportSvc) : ControllerBase
{
    // ───────────────────────── Available Stock & Swap VIN ─────────────────────────
    [HttpGet("vehicles/available")]
    public async Task<IActionResult> AvailableVehicles([FromQuery] int? modelId = null)
        => Ok(await entSvc.ListAvailableVehicleUnitsAsync(modelId));

    [HttpPost("deals/{id:int}/swap-vin")]
    public async Task<IActionResult> SwapVin(int id, [FromBody] SwapVinReq req)
    {
        var (ok, msg, deal) = await entSvc.SwapDealVinAsync(id, req.NewVin, req.Reason, req.Actor);
        return ok ? Ok(new { ok, msg, vin = deal?.Vin, color = deal?.Color }) : BadRequest(new { ok, error = msg });
    }

    // ───────────────────────── 11 Wave 2-3 Master Data Endpoints ─────────────────────────
    [HttpGet("masters/branches")]
    public async Task<IActionResult> ListBranches([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListBranchesAsync(q, page, pageSize));
    [HttpPost("masters/branches")]
    public async Task<IActionResult> CreateBranch([FromBody] ShowroomBranch b)
    {
        try { return Ok(await entSvc.UpsertBranchAsync(null, b)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/branches/{id:int}")]
    public async Task<IActionResult> UpdateBranch(int id, [FromBody] ShowroomBranch b)
    {
        try { return Ok(await entSvc.UpsertBranchAsync(id, b)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/branches/{id:int}")]
    public async Task<IActionResult> DeleteBranch(int id)
        => await entSvc.DeleteBranchAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/vehicles")]
    public async Task<IActionResult> ListVehicles([FromQuery] string? q = null, [FromQuery] string? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListVehicleUnitsAsync(q, status, page, pageSize));
    [HttpPost("masters/vehicles")]
    public async Task<IActionResult> CreateVehicle([FromBody] VehicleUnit v)
    {
        try { return Ok(await entSvc.UpsertVehicleUnitAsync(null, v)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/vehicles/{id:int}")]
    public async Task<IActionResult> UpdateVehicle(int id, [FromBody] VehicleUnit v)
    {
        try { return Ok(await entSvc.UpsertVehicleUnitAsync(id, v)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/vehicles/{id:int}")]
    public async Task<IActionResult> DeleteVehicle(int id)
        => await entSvc.DeleteVehicleUnitAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/consultants")]
    public async Task<IActionResult> ListConsultants([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListConsultantsAsync(q, page, pageSize));
    [HttpPost("masters/consultants")]
    public async Task<IActionResult> CreateConsultant([FromBody] SalesConsultant c)
    {
        try { return Ok(await entSvc.UpsertConsultantAsync(null, c)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/consultants/{id:int}")]
    public async Task<IActionResult> UpdateConsultant(int id, [FromBody] SalesConsultant c)
    {
        try { return Ok(await entSvc.UpsertConsultantAsync(id, c)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/consultants/{id:int}")]
    public async Task<IActionResult> DeleteConsultant(int id)
        => await entSvc.DeleteConsultantAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/demo-vehicles")]
    public async Task<IActionResult> ListDemos([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListDemoVehiclesAsync(q, page, pageSize));
    [HttpPost("masters/demo-vehicles")]
    public async Task<IActionResult> CreateDemo([FromBody] DemoVehicle d)
    {
        try { return Ok(await entSvc.UpsertDemoVehicleAsync(null, d)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/demo-vehicles/{id:int}")]
    public async Task<IActionResult> UpdateDemo(int id, [FromBody] DemoVehicle d)
    {
        try { return Ok(await entSvc.UpsertDemoVehicleAsync(id, d)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/demo-vehicles/{id:int}")]
    public async Task<IActionResult> DeleteDemo(int id)
        => await entSvc.DeleteDemoVehicleAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/customers")]
    public async Task<IActionResult> ListCustomers([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListCustomersAsync(q, page, pageSize));
    [HttpPost("masters/customers")]
    public async Task<IActionResult> CreateCustomer([FromBody] CustomerMaster c)
    {
        try { return Ok(await entSvc.UpsertCustomerAsync(null, c)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/customers/{id:int}")]
    public async Task<IActionResult> UpdateCustomer(int id, [FromBody] CustomerMaster c)
    {
        try { return Ok(await entSvc.UpsertCustomerAsync(id, c)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/customers/{id:int}")]
    public async Task<IActionResult> DeleteCustomer(int id)
        => await entSvc.DeleteCustomerAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/tax-rules")]
    public async Task<IActionResult> ListTaxRules([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListTaxRulesAsync(q, page, pageSize));
    [HttpPost("masters/tax-rules")]
    public async Task<IActionResult> CreateTaxRule([FromBody] RegistrationFeeRule r)
    {
        try { return Ok(await entSvc.UpsertTaxRuleAsync(null, r)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/tax-rules/{id:int}")]
    public async Task<IActionResult> UpdateTaxRule(int id, [FromBody] RegistrationFeeRule r)
    {
        try { return Ok(await entSvc.UpsertTaxRuleAsync(id, r)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/tax-rules/{id:int}")]
    public async Task<IActionResult> DeleteTaxRule(int id)
        => await entSvc.DeleteTaxRuleAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/accessories")]
    public async Task<IActionResult> ListAccessories([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListAccessoriesAsync(q, page, pageSize));
    [HttpPost("masters/accessories")]
    public async Task<IActionResult> CreateAccessory([FromBody] AccessoryPackage a)
    {
        try { return Ok(await entSvc.UpsertAccessoryAsync(null, a)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/accessories/{id:int}")]
    public async Task<IActionResult> UpdateAccessory(int id, [FromBody] AccessoryPackage a)
    {
        try { return Ok(await entSvc.UpsertAccessoryAsync(id, a)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/accessories/{id:int}")]
    public async Task<IActionResult> DeleteAccessory(int id)
        => await entSvc.DeleteAccessoryAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/promotions")]
    public async Task<IActionResult> ListPromotions([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListPromotionsAsync(q, page, pageSize));
    [HttpPost("masters/promotions")]
    public async Task<IActionResult> CreatePromotion([FromBody] PromotionCampaign p)
    {
        try { return Ok(await entSvc.UpsertPromotionAsync(null, p)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/promotions/{id:int}")]
    public async Task<IActionResult> UpdatePromotion(int id, [FromBody] PromotionCampaign p)
    {
        try { return Ok(await entSvc.UpsertPromotionAsync(id, p)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/promotions/{id:int}")]
    public async Task<IActionResult> DeletePromotion(int id)
        => await entSvc.DeletePromotionAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/banks")]
    public async Task<IActionResult> ListBanks([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListBanksAsync(q, page, pageSize));
    [HttpPost("masters/banks")]
    public async Task<IActionResult> CreateBank([FromBody] BankPartner b)
    {
        try { return Ok(await entSvc.UpsertBankAsync(null, b)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/banks/{id:int}")]
    public async Task<IActionResult> UpdateBank(int id, [FromBody] BankPartner b)
    {
        try { return Ok(await entSvc.UpsertBankAsync(id, b)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/banks/{id:int}")]
    public async Task<IActionResult> DeleteBank(int id)
        => await entSvc.DeleteBankAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/reason-codes")]
    public async Task<IActionResult> ListReasonCodes([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListReasonCodesAsync(q, page, pageSize));
    [HttpPost("masters/reason-codes")]
    public async Task<IActionResult> CreateReasonCode([FromBody] ReasonCode r)
    {
        try { return Ok(await entSvc.UpsertReasonCodeAsync(null, r)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/reason-codes/{id:int}")]
    public async Task<IActionResult> UpdateReasonCode(int id, [FromBody] ReasonCode r)
    {
        try { return Ok(await entSvc.UpsertReasonCodeAsync(id, r)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/reason-codes/{id:int}")]
    public async Task<IActionResult> DeleteReasonCode(int id)
        => await entSvc.DeleteReasonCodeAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/trade-ins")]
    public async Task<IActionResult> ListTradeIns([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListTradeInsAsync(q, page, pageSize));
    [HttpPost("masters/trade-ins")]
    public async Task<IActionResult> CreateTradeIn([FromBody] TradeInAppraisal t)
    {
        try { return Ok(await entSvc.UpsertTradeInAsync(null, t)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpPut("masters/trade-ins/{id:int}")]
    public async Task<IActionResult> UpdateTradeIn(int id, [FromBody] TradeInAppraisal t)
    {
        try { return Ok(await entSvc.UpsertTradeInAsync(id, t)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }
    [HttpDelete("masters/trade-ins/{id:int}")]
    public async Task<IActionResult> DeleteTradeIn(int id)
        => await entSvc.DeleteTradeInAsync(id) ? Ok(new { ok = true }) : NotFound();

    [HttpGet("masters/{resource}/export.xlsx")]
    public async Task<IActionResult> ExportMasterExcel(string resource, [FromQuery] string? q = null, CancellationToken ct = default)
    {
        var res = await exportSvc.BuildMasterWorkbookAsync(resource, q, ct);
        return res is null ? NotFound(new { error = $"Không hỗ trợ danh mục '{resource}'." }) : File(res.Value.Bytes, ExportController.ExcelMime, res.Value.FileName);
    }

    [HttpGet("masters/{resource}/export.pdf")]
    public async Task<IActionResult> ExportMasterPdf(string resource, [FromQuery] string? q = null, CancellationToken ct = default)
    {
        var res = await exportSvc.BuildMasterPdfAsync(resource, q, ct);
        return res is null ? NotFound(new { error = $"Không hỗ trợ danh mục '{resource}'." }) : File(res.Value.Bytes, ExportController.PdfMime, res.Value.FileName);
    }

    // ───────────────────────── Quotations & Approval ─────────────────────────
    [HttpGet("quotations")]
    public async Task<IActionResult> ListQuotations([FromQuery] string? status = null, [FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await entSvc.ListQuotationsAsync(status, q, page, pageSize));

    [HttpGet("quotations/{id:int}")]
    public async Task<IActionResult> GetQuotation(int id)
    {
        var q = await entSvc.GetQuotationByIdAsync(id);
        return q is null ? NotFound(new { error = "Không tìm thấy báo giá." }) : Ok(q);
    }

    [HttpPost("quotations")]
    public async Task<IActionResult> CreateQuotation([FromBody] CreateQuotationReq r)
    {
        try { return Ok(await entSvc.CreateQuotationAsync(r.LeadId, r.ModelId, r.DiscountAmount, r.AccessoriesAmount, r.ProvinceCode, r.BranchCode, r.SalesPerson, r.Note)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("quotations/{id:int}/request-approval")]
    public async Task<IActionResult> RequestApproval(int id)
    {
        var q = await entSvc.RequestQuotationApprovalAsync(id);
        return q is null ? NotFound() : Ok(q);
    }

    [HttpPost("quotations/{id:int}/approve")]
    public async Task<IActionResult> ApproveQuotation(int id, [FromBody] ApproveReq? req = null)
    {
        var q = await entSvc.ApproveQuotationAsync(id, req?.Approver);
        return q is null ? NotFound() : Ok(q);
    }

    [HttpPost("quotations/{id:int}/reject")]
    public async Task<IActionResult> RejectQuotation(int id, [FromBody] RejectReq req)
    {
        try
        {
            var q = await entSvc.RejectQuotationAsync(id, req.Reason);
            return q is null ? NotFound() : Ok(q);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("quotations/{id:int}/send")]
    public async Task<IActionResult> SendQuotation(int id)
    {
        try
        {
            var q = await entSvc.SendQuotationAsync(id);
            return q is null ? NotFound() : Ok(q);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("quotations/{id:int}/convert-to-deal")]
    public async Task<IActionResult> ConvertQuotationToDeal(int id)
    {
        try
        {
            var (deal, quote) = await entSvc.ConvertQuotationToDealAsync(id);
            return Ok(new { ok = true, dealId = deal.Id, dealCode = deal.Code, quoteNo = quote.QuoteNo, approvalStatus = quote.ApprovalStatus });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    // ───────────────────────── Payments & Loans ─────────────────────────
    [HttpGet("payments")]
    public async Task<IActionResult> ListPayments([FromQuery] string? receiptType = null, [FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await entSvc.ListPaymentsAsync(receiptType, q, page, pageSize));

    [HttpGet("deals/{dealId:int}/payments")]
    public async Task<IActionResult> ListDealPayments(int dealId)
        => Ok(await entSvc.ListDealPaymentsAsync(dealId));

    [HttpPost("deals/{dealId:int}/payments")]
    public async Task<IActionResult> CreatePayment(int dealId, [FromBody] CreatePaymentReq r)
    {
        try { return Ok(await entSvc.CreatePaymentAsync(dealId, r.ReceiptType, r.PaymentMethod, r.Amount, r.BankRefNo, r.Note)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("payments/{id:int}/verify")]
    public async Task<IActionResult> VerifyPayment(int id, [FromBody] ApproveReq? r = null)
    {
        var res = await entSvc.VerifyPaymentAsync(id, r?.Approver);
        return res is null ? NotFound() : Ok(res);
    }

    [HttpGet("loans")]
    public async Task<IActionResult> ListLoans([FromQuery] string? status = null, [FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await entSvc.ListLoansAsync(status, q, page, pageSize));

    [HttpPost("loans")]
    public async Task<IActionResult> CreateLoan([FromBody] CreateLoanReq r)
    {
        try { return Ok(await entSvc.CreateLoanAsync(r.DealId, r.BankCode, r.LoanAmount, r.TermMonths, r.InterestRatePct, r.Note)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("loans/{id:int}/transition")]
    public async Task<IActionResult> TransitionLoan(int id, [FromBody] LoanTransitionReq r)
    {
        try
        {
            var res = await entSvc.TransitionLoanAsync(id, r.Status, r.GuaranteeNo, r.RejectReason, r.Note);
            return res is null ? NotFound() : Ok(res);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    // ───────────────────────── System Outbox, Audit & 10-View BI ─────────────────────────
    [HttpGet("system/outbox")]
    public async Task<IActionResult> ListOutbox([FromQuery] string? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListOutboxAsync(status, page, pageSize));

    [HttpPost("system/outbox/{id:int}/retry")]
    public async Task<IActionResult> RetryOutbox(int id)
    {
        var ev = await entSvc.RetryOutboxAsync(id);
        return ev is null ? NotFound() : Ok(ev);
    }

    [HttpGet("system/audit")]
    public async Task<IActionResult> ListAuditLogs([FromQuery] string? entityType = null, [FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
        => Ok(await entSvc.ListAuditLogsAsync(entityType, q, page, pageSize));

    [HttpGet("reports/enterprise-bi")]
    public async Task<IActionResult> EnterpriseBi([FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null, [FromQuery] string? salesPerson = null)
        => Ok(await entSvc.GetEnterpriseBiReportAsync(from, to, salesPerson));

    [HttpGet("workflow/counts")]
    public async Task<IActionResult> WorkflowCounts()
        => Ok(await entSvc.GetWorkflowLiveCountsAsync());

    [HttpPost("vehicles/{id:int}/reserve-48h")]
    public async Task<IActionResult> Reserve48h(int id, [FromBody] ReserveVinReq? req = null)
    {
        var (ok, msg, unit) = await entSvc.ReserveVehicle48hAsync(id, req?.DealId, req?.Note, req?.Actor);
        return ok ? Ok(new { ok, msg, unit }) : BadRequest(new { ok, error = msg });
    }

    [HttpPost("vehicles/{id:int}/release-hold")]
    public async Task<IActionResult> ReleaseHold(int id, [FromBody] ApproveReq? req = null)
    {
        var (ok, msg, unit) = await entSvc.ReleaseVehicleHoldAsync(id, req?.Approver);
        return ok ? Ok(new { ok, msg, unit }) : BadRequest(new { ok, error = msg });
    }

    [HttpPost("deals/{id:int}/register-plate")]
    public async Task<IActionResult> RegisterPlate(int id, [FromBody] RegisterPlateReq req)
    {
        var (ok, msg, deal) = await entSvc.RegisterDealPlateAsync(id, req.LicensePlate, req.EinvoiceNo, req.Actor);
        return ok ? Ok(new { ok, msg, licensePlate = deal?.LicensePlate, einvoiceNo = deal?.EinvoiceNo }) : BadRequest(new { ok, error = msg });
    }
}

public sealed record SwapVinReq(string NewVin, string Reason, string? Actor = null);
public sealed record CreateQuotationReq(int LeadId, int ModelId, decimal DiscountAmount = 0m, decimal AccessoriesAmount = 10_000_000m, string? ProvinceCode = null, string? BranchCode = null, string? SalesPerson = null, string? Note = null);
public sealed record ApproveReq(string? Approver = null);
public sealed record RejectReq(string Reason);
public sealed record CreatePaymentReq(string ReceiptType, string PaymentMethod, decimal Amount, string? BankRefNo = null, string? Note = null);
public sealed record CreateLoanReq(int DealId, string BankCode, decimal LoanAmount, int TermMonths = 60, decimal? InterestRatePct = null, string? Note = null);
public sealed record LoanTransitionReq(string Status, string? GuaranteeNo = null, string? RejectReason = null, string? Note = null);
public sealed record ReserveVinReq(int? DealId = null, string? Note = null, string? Actor = null);
public sealed record RegisterPlateReq(string LicensePlate, string? EinvoiceNo = null, string? Actor = null);
