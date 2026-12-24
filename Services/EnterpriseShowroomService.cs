using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;

namespace MiniShowroom.Services;

public sealed record EnterprisePaged<T>(List<T> Items, int Total, int Page, int PageSize, int TotalPages);

public sealed record ConsultantRankMetric(
    string StaffCode,
    string FullName,
    string BranchCode,
    int TargetUnits,
    int ActiveLeads,
    int TestDrivesDone,
    int DeliveredUnits,
    decimal AttainmentPct,
    decimal Revenue,
    decimal AvgDiscountPct);

public sealed record VinAgingBucketMetric(string Bucket, int UnitsCount, decimal InventoryValue, decimal SharePct);
public sealed record VinInventoryAgingRow(string Vin, string ModelCode, string ModelName, string BranchCode, string ExteriorColor, string Status, int AgeDays, string Bucket, decimal CostPrice);
public sealed record TestDriveUtilizationMetric(string VehicleCode, string PlateNo, string ModelName, string BranchCode, int CurrentOdo, int BookingsCount, int DoneCount, decimal AvgCsat);
public sealed record ReasonParetoMetric(string Category, string Reason, int Count, decimal SharePct);
public sealed record TaxLedgerRow(string DealCode, string CustomerName, string ModelName, string ProvinceCode, decimal TaxableBase, decimal VatAmount, decimal RegistrationFee, decimal PlateFee, string? EinvoiceNo);

public sealed record EnterpriseBiReport(
    DateTime GeneratedAt,
    ConversionFunnelBiReport BaseFunnel,
    List<ConsultantRankMetric> ConsultantLeaderboard,
    List<VinAgingBucketMetric> AgingBuckets,
    List<VinInventoryAgingRow> StockAgingRows,
    decimal TotalInventoryValue,
    decimal AvgInventoryDays,
    List<object> LoanPipelineByStatus,
    decimal TotalReceivable,
    decimal TotalDisbursedLoans,
    List<TestDriveUtilizationMetric> TestDriveUtilization,
    List<ReasonParetoMetric> LostAndCancelPareto,
    List<TaxLedgerRow> TaxLedger,
    decimal TotalVatLedger,
    decimal TotalLptbLedger,
    int OutboxSentCount,
    int OutboxFailedCount);

public interface IEnterpriseShowroomService
{
    // 11 Wave 2-3 Master Data CRUD + Available Stock
    Task<EnterprisePaged<ShowroomBranch>> ListBranchesAsync(string? q, int page = 1, int pageSize = 25);
    Task<ShowroomBranch> UpsertBranchAsync(int? id, ShowroomBranch input);
    Task<bool> DeleteBranchAsync(int id);

    Task<EnterprisePaged<VehicleUnit>> ListVehicleUnitsAsync(string? q, string? status = null, int page = 1, int pageSize = 25);
    Task<List<VehicleUnit>> ListAvailableVehicleUnitsAsync(int? modelId = null);
    Task<VehicleUnit> UpsertVehicleUnitAsync(int? id, VehicleUnit input);
    Task<bool> DeleteVehicleUnitAsync(int id);

    Task<EnterprisePaged<SalesConsultant>> ListConsultantsAsync(string? q, int page = 1, int pageSize = 25);
    Task<SalesConsultant> UpsertConsultantAsync(int? id, SalesConsultant input);
    Task<bool> DeleteConsultantAsync(int id);

    Task<EnterprisePaged<DemoVehicle>> ListDemoVehiclesAsync(string? q, int page = 1, int pageSize = 25);
    Task<DemoVehicle> UpsertDemoVehicleAsync(int? id, DemoVehicle input);
    Task<bool> DeleteDemoVehicleAsync(int id);

    Task<EnterprisePaged<CustomerMaster>> ListCustomersAsync(string? q, int page = 1, int pageSize = 25);
    Task<CustomerMaster> UpsertCustomerAsync(int? id, CustomerMaster input);
    Task<bool> DeleteCustomerAsync(int id);

    Task<EnterprisePaged<RegistrationFeeRule>> ListTaxRulesAsync(string? q, int page = 1, int pageSize = 25);
    Task<RegistrationFeeRule> UpsertTaxRuleAsync(int? id, RegistrationFeeRule input);
    Task<bool> DeleteTaxRuleAsync(int id);

    Task<EnterprisePaged<AccessoryPackage>> ListAccessoriesAsync(string? q, int page = 1, int pageSize = 25);
    Task<AccessoryPackage> UpsertAccessoryAsync(int? id, AccessoryPackage input);
    Task<bool> DeleteAccessoryAsync(int id);

    Task<EnterprisePaged<PromotionCampaign>> ListPromotionsAsync(string? q, int page = 1, int pageSize = 25);
    Task<PromotionCampaign> UpsertPromotionAsync(int? id, PromotionCampaign input);
    Task<bool> DeletePromotionAsync(int id);

    Task<EnterprisePaged<BankPartner>> ListBanksAsync(string? q, int page = 1, int pageSize = 25);
    Task<BankPartner> UpsertBankAsync(int? id, BankPartner input);
    Task<bool> DeleteBankAsync(int id);

    Task<EnterprisePaged<ReasonCode>> ListReasonCodesAsync(string? q, int page = 1, int pageSize = 25);
    Task<ReasonCode> UpsertReasonCodeAsync(int? id, ReasonCode input);
    Task<bool> DeleteReasonCodeAsync(int id);

    Task<EnterprisePaged<TradeInAppraisal>> ListTradeInsAsync(string? q, int page = 1, int pageSize = 25);
    Task<TradeInAppraisal> UpsertTradeInAsync(int? id, TradeInAppraisal input);
    Task<bool> DeleteTradeInAsync(int id);

    // Wave 2-3 Workflows: Quotation Approval, Payments, Loan Applications, VIN Swap, Outbox/Audit
    Task<EnterprisePaged<object>> ListQuotationsAsync(string? status, string? q, int page = 1, int pageSize = 15);
    Task<object?> GetQuotationByIdAsync(int id);
    Task<ShowroomQuotation> CreateQuotationAsync(int leadId, int modelId, decimal discountAmount, decimal accessoriesAmount, string? provinceCode, string? branchCode, string? salesPerson, string? note);
    Task<ShowroomQuotation?> RequestQuotationApprovalAsync(int id);
    Task<ShowroomQuotation?> ApproveQuotationAsync(int id, string? approver);
    Task<ShowroomQuotation?> RejectQuotationAsync(int id, string reason);
    Task<ShowroomQuotation?> SendQuotationAsync(int id);
    Task<(Deal deal, ShowroomQuotation quote)> ConvertQuotationToDealAsync(int id);

    Task<EnterprisePaged<PaymentReceipt>> ListPaymentsAsync(string? receiptType, string? q, int page = 1, int pageSize = 15);
    Task<List<PaymentReceipt>> ListDealPaymentsAsync(int dealId);
    Task<PaymentReceipt> CreatePaymentAsync(int dealId, string receiptType, string paymentMethod, decimal amount, string? bankRefNo, string? note);
    Task<PaymentReceipt?> VerifyPaymentAsync(int id, string? actor);

    Task<EnterprisePaged<LoanApplication>> ListLoansAsync(string? status, string? q, int page = 1, int pageSize = 15);
    Task<LoanApplication> CreateLoanAsync(int dealId, string bankCode, decimal loanAmount, int termMonths, decimal? ratePct, string? note);
    Task<LoanApplication?> TransitionLoanAsync(int id, string nextStatus, string? guaranteeNo, string? rejectReason, string? note);

    Task<(bool ok, string msg, Deal? deal)> SwapDealVinAsync(int dealId, string newVin, string reason, string? actor);

    Task<EnterprisePaged<IntegrationOutbox>> ListOutboxAsync(string? status, int page = 1, int pageSize = 25);
    Task<IntegrationOutbox?> RetryOutboxAsync(int id);
    Task<EnterprisePaged<AuditLog>> ListAuditLogsAsync(string? entityType, string? q, int page = 1, int pageSize = 25);

    Task<EnterpriseBiReport> GetEnterpriseBiReportAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null);
    Task<object> GetWorkflowLiveCountsAsync();
    Task<(bool ok, string msg, VehicleUnit? unit)> ReserveVehicle48hAsync(int vehicleId, int? dealId, string? note, string? actor);
    Task<(bool ok, string msg, VehicleUnit? unit)> ReleaseVehicleHoldAsync(int vehicleId, string? actor);
    Task<(bool ok, string msg, Deal? deal)> RegisterDealPlateAsync(int dealId, string licensePlate, string? einvoiceNo, string? actor);
}

public sealed class EnterpriseShowroomService(AppDbContext db, ITenantContext tenant, IShowroomService showroomSvc, IHttpClientFactory httpFactory) : IEnterpriseShowroomService
{
    private Guid Org => tenant.OrgId;

    private static EnterprisePaged<T> PageList<T>(IEnumerable<T> src, int page, int pageSize)
    {
        var all = src.ToList();
        var sz = Math.Clamp(pageSize, 1, 100);
        var total = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)sz));
        var safePg = Math.Clamp(page, 1, totalPages);
        return new EnterprisePaged<T>(all.Skip((safePg - 1) * sz).Take(sz).ToList(), total, safePg, sz, totalPages);
    }

    private void Audit(string type, string code, string action, string? fromSt, string? toSt, string actor, string detail)
        => db.AuditLogs.Add(new AuditLog { OrgId = Org, EntityType = type, EntityCode = code, Action = action, FromState = fromSt, ToState = toSt, Actor = actor, Detail = detail });

    // ───────────────────────── 11 Wave 2-3 Masters ─────────────────────────
    public async Task<EnterprisePaged<ShowroomBranch>> ListBranchesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.ShowroomBranches.AsNoTracking().OrderBy(x => x.BranchCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.BranchCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.BranchName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.ProvinceCode.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<ShowroomBranch> UpsertBranchAsync(int? id, ShowroomBranch input)
    {
        if (string.IsNullOrWhiteSpace(input.BranchCode) || string.IsNullOrWhiteSpace(input.BranchName))
            throw new InvalidOperationException("Cần Mã chi nhánh và Tên chi nhánh.");
        ShowroomBranch entity;
        if (id.HasValue && id > 0)
        {
            entity = await db.ShowroomBranches.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy chi nhánh.");
        }
        else
        {
            var code = input.BranchCode.Trim().ToUpperInvariant();
            if (await db.ShowroomBranches.AnyAsync(x => x.BranchCode == code))
                throw new InvalidOperationException($"Mã chi nhánh '{code}' đã tồn tại.");
            entity = new ShowroomBranch { OrgId = Org };
            db.ShowroomBranches.Add(entity);
        }
        entity.BranchCode = input.BranchCode.Trim().ToUpperInvariant();
        entity.BranchName = input.BranchName.Trim();
        entity.Region = string.IsNullOrWhiteSpace(input.Region) ? "Miền Bắc" : input.Region.Trim();
        entity.ProvinceCode = string.IsNullOrWhiteSpace(input.ProvinceCode) ? "HN" : input.ProvinceCode.Trim().ToUpperInvariant();
        entity.Address = input.Address?.Trim();
        entity.Phone = input.Phone?.Trim();
        entity.ManagerName = input.ManagerName?.Trim();
        entity.BayCount = Math.Max(1, input.BayCount);
        entity.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteBranchAsync(int id)
    {
        var e = await db.ShowroomBranches.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.ShowroomBranches.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<VehicleUnit>> ListVehicleUnitsAsync(string? q, string? status = null, int page = 1, int pageSize = 25)
    {
        var list = await db.VehicleUnits.AsNoTracking().OrderByDescending(x => x.ArrivalDate).ToListAsync();
        if (!string.IsNullOrWhiteSpace(status))
            list = list.Where(x => string.Equals(x.Status, status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.Vin.Contains(q, StringComparison.OrdinalIgnoreCase) || x.ModelCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.ModelName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.BranchCode.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public Task<List<VehicleUnit>> ListAvailableVehicleUnitsAsync(int? modelId = null)
    {
        var q = db.VehicleUnits.AsNoTracking().Where(v => v.Status == "InStock" || v.Status == "ReadyForDelivery");
        if (modelId.HasValue) q = q.Where(v => v.ModelId == modelId.Value);
        return q.OrderBy(v => v.ArrivalDate).ToListAsync();
    }

    public async Task<VehicleUnit> UpsertVehicleUnitAsync(int? id, VehicleUnit input)
    {
        if (string.IsNullOrWhiteSpace(input.Vin))
            throw new InvalidOperationException("Cần nhập số VIN.");
        var normVin = input.Vin.Trim().ToUpperInvariant();
        VehicleUnit entity;
        if (id.HasValue && id > 0)
        {
            entity = await db.VehicleUnits.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy xe VIN.");
            if (await db.VehicleUnits.AnyAsync(x => x.Id != id && x.Vin == normVin))
                throw new InvalidOperationException($"Số VIN '{normVin}' đã tồn tại.");
        }
        else
        {
            if (await db.VehicleUnits.AnyAsync(x => x.Vin == normVin))
                throw new InvalidOperationException($"Số VIN '{normVin}' đã tồn tại.");
            entity = new VehicleUnit { OrgId = Org };
            db.VehicleUnits.Add(entity);
        }
        var model = input.ModelId > 0 ? await db.Models.FirstOrDefaultAsync(m => m.Id == input.ModelId)
            : await db.Models.FirstOrDefaultAsync(m => m.Code == input.ModelCode);
        entity.Vin = normVin;
        entity.ChassisNo = input.ChassisNo?.Trim();
        entity.EngineNo = input.EngineNo?.Trim();
        entity.ModelId = model?.Id ?? input.ModelId;
        entity.ModelCode = model?.Code ?? input.ModelCode.Trim().ToUpperInvariant();
        entity.ModelName = model?.Name ?? (string.IsNullOrWhiteSpace(input.ModelName) ? entity.ModelCode : input.ModelName.Trim());
        entity.BranchCode = string.IsNullOrWhiteSpace(input.BranchCode) ? "SR-HN-01" : input.BranchCode.Trim().ToUpperInvariant();
        entity.WarehouseZone = string.IsNullOrWhiteSpace(input.WarehouseZone) ? "Bãi 3S" : input.WarehouseZone.Trim();
        entity.ExteriorColor = string.IsNullOrWhiteSpace(input.ExteriorColor) ? "Trắng" : input.ExteriorColor.Trim();
        entity.InteriorColor = string.IsNullOrWhiteSpace(input.InteriorColor) ? "Đen" : input.InteriorColor.Trim();
        entity.ProductionYear = input.ProductionYear > 2000 ? input.ProductionYear : 2026;
        entity.Status = string.IsNullOrWhiteSpace(input.Status) ? "InStock" : input.Status.Trim();
        entity.PdiStatus = string.IsNullOrWhiteSpace(input.PdiStatus) ? "Passed" : input.PdiStatus.Trim();
        entity.ArrivalDate = input.ArrivalDate == default ? DateTime.Today : input.ArrivalDate;
        entity.CostPrice = input.CostPrice > 0 ? input.CostPrice : (model?.CostPrice ?? 0m);
        entity.DealerInvoicePrice = input.DealerInvoicePrice > 0 ? input.DealerInvoicePrice : (model?.ListPrice ?? 0m);
        entity.Note = input.Note?.Trim();
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteVehicleUnitAsync(int id)
    {
        var e = await db.VehicleUnits.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.VehicleUnits.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<SalesConsultant>> ListConsultantsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.SalesConsultants.AsNoTracking().OrderBy(x => x.StaffCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.StaffCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.BranchCode.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<SalesConsultant> UpsertConsultantAsync(int? id, SalesConsultant input)
    {
        if (string.IsNullOrWhiteSpace(input.StaffCode) || string.IsNullOrWhiteSpace(input.FullName))
            throw new InvalidOperationException("Cần Mã nhân viên và Họ tên TVBH.");
        var e = id is > 0
            ? await db.SalesConsultants.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy TVBH.")
            : new SalesConsultant { OrgId = Org };
        if (e.Id == 0)
        {
            var code = input.StaffCode.Trim().ToUpperInvariant();
            if (await db.SalesConsultants.AnyAsync(x => x.StaffCode == code)) throw new InvalidOperationException($"Mã TVBH '{code}' đã tồn tại.");
            db.SalesConsultants.Add(e);
        }
        e.StaffCode = input.StaffCode.Trim().ToUpperInvariant();
        e.FullName = input.FullName.Trim();
        e.Phone = input.Phone?.Trim() ?? "";
        e.Email = input.Email?.Trim();
        e.BranchCode = string.IsNullOrWhiteSpace(input.BranchCode) ? "SR-HN-01" : input.BranchCode.Trim().ToUpperInvariant();
        e.TeamName = input.TeamName?.Trim() ?? "Bán lẻ 3S";
        e.MonthlyTargetUnits = Math.Max(1, input.MonthlyTargetUnits);
        e.MaxDiscountLimitPct = Math.Clamp(input.MaxDiscountLimitPct, 0m, 25m);
        e.CommissionTier = string.IsNullOrWhiteSpace(input.CommissionTier) ? "Senior" : input.CommissionTier.Trim();
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteConsultantAsync(int id)
    {
        var e = await db.SalesConsultants.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.SalesConsultants.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<DemoVehicle>> ListDemoVehiclesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.DemoVehicles.AsNoTracking().OrderBy(x => x.VehicleCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.VehicleCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.PlateNo.Contains(q, StringComparison.OrdinalIgnoreCase) || x.ModelName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<DemoVehicle> UpsertDemoVehicleAsync(int? id, DemoVehicle input)
    {
        if (string.IsNullOrWhiteSpace(input.VehicleCode) || string.IsNullOrWhiteSpace(input.PlateNo))
            throw new InvalidOperationException("Cần Mã xe demo và Biển số.");
        var e = id is > 0
            ? await db.DemoVehicles.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy xe lái thử.")
            : new DemoVehicle { OrgId = Org };
        if (e.Id == 0) db.DemoVehicles.Add(e);
        var model = input.ModelId > 0 ? await db.Models.FirstOrDefaultAsync(m => m.Id == input.ModelId) : null;
        e.VehicleCode = input.VehicleCode.Trim().ToUpperInvariant();
        e.PlateNo = input.PlateNo.Trim().ToUpperInvariant();
        e.Vin = input.Vin?.Trim().ToUpperInvariant();
        e.ModelId = model?.Id ?? input.ModelId;
        e.ModelName = model?.Name ?? input.ModelName.Trim();
        e.BranchCode = string.IsNullOrWhiteSpace(input.BranchCode) ? "SR-HN-01" : input.BranchCode.Trim().ToUpperInvariant();
        e.CurrentOdo = Math.Max(0, input.CurrentOdo);
        e.InsuranceExpiry = input.InsuranceExpiry == default ? DateTime.Today.AddMonths(6) : input.InsuranceExpiry;
        e.Status = string.IsNullOrWhiteSpace(input.Status) ? "Available" : input.Status.Trim();
        e.Note = input.Note?.Trim();
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteDemoVehicleAsync(int id)
    {
        var e = await db.DemoVehicles.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.DemoVehicles.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<CustomerMaster>> ListCustomersAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.CustomerMasters.AsNoTracking().OrderByDescending(x => x.PointsBalance).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.CustomerCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Phone.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<CustomerMaster> UpsertCustomerAsync(int? id, CustomerMaster input)
    {
        if (string.IsNullOrWhiteSpace(input.CustomerCode) || string.IsNullOrWhiteSpace(input.FullName))
            throw new InvalidOperationException("Cần Mã khách hàng và Họ tên.");
        var e = id is > 0
            ? await db.CustomerMasters.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy khách hàng.")
            : new CustomerMaster { OrgId = Org };
        if (e.Id == 0) db.CustomerMasters.Add(e);
        e.CustomerCode = input.CustomerCode.Trim().ToUpperInvariant();
        e.CustomerType = string.IsNullOrWhiteSpace(input.CustomerType) ? "Cá nhân" : input.CustomerType.Trim();
        e.FullName = input.FullName.Trim();
        e.Phone = input.Phone?.Trim() ?? "";
        e.Email = input.Email?.Trim();
        e.IdentityNo = input.IdentityNo?.Trim();
        e.TaxCode = input.TaxCode?.Trim();
        e.ProvinceCode = string.IsNullOrWhiteSpace(input.ProvinceCode) ? "HN" : input.ProvinceCode.Trim().ToUpperInvariant();
        e.Address = input.Address?.Trim();
        e.LoyaltyTier = string.IsNullOrWhiteSpace(input.LoyaltyTier) ? "Bạc" : input.LoyaltyTier.Trim();
        e.PointsBalance = Math.Max(0, input.PointsBalance);
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteCustomerAsync(int id)
    {
        var e = await db.CustomerMasters.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.CustomerMasters.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<RegistrationFeeRule>> ListTaxRulesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.RegistrationFeeRules.AsNoTracking().OrderBy(x => x.FeeZone).ThenBy(x => x.ProvinceCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.ProvinceCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.ProvinceName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<RegistrationFeeRule> UpsertTaxRuleAsync(int? id, RegistrationFeeRule input)
    {
        if (string.IsNullOrWhiteSpace(input.ProvinceCode) || string.IsNullOrWhiteSpace(input.ProvinceName))
            throw new InvalidOperationException("Cần Mã tỉnh và Tên tỉnh/thành.");
        var e = id is > 0
            ? await db.RegistrationFeeRules.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy quy tắc thuế.")
            : new RegistrationFeeRule { OrgId = Org };
        if (e.Id == 0) db.RegistrationFeeRules.Add(e);
        e.ProvinceCode = input.ProvinceCode.Trim().ToUpperInvariant();
        e.ProvinceName = input.ProvinceName.Trim();
        e.FeeZone = string.IsNullOrWhiteSpace(input.FeeZone) ? "Khu vực II" : input.FeeZone.Trim();
        e.PassengerLptbPct = input.PassengerLptbPct;
        e.PickupLptbPct = input.PickupLptbPct;
        e.EvLptbPct = input.EvLptbPct;
        e.PlateFeeVnd = input.PlateFeeVnd;
        e.LegalNote = input.LegalNote?.Trim();
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteTaxRuleAsync(int id)
    {
        var e = await db.RegistrationFeeRules.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.RegistrationFeeRules.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<AccessoryPackage>> ListAccessoriesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.AccessoryPackages.AsNoTracking().OrderBy(x => x.PackageCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.PackageCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.PackageName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<AccessoryPackage> UpsertAccessoryAsync(int? id, AccessoryPackage input)
    {
        if (string.IsNullOrWhiteSpace(input.PackageCode) || string.IsNullOrWhiteSpace(input.PackageName))
            throw new InvalidOperationException("Cần Mã gói và Tên gói phụ kiện.");
        var e = id is > 0
            ? await db.AccessoryPackages.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy gói phụ kiện.")
            : new AccessoryPackage { OrgId = Org };
        if (e.Id == 0) db.AccessoryPackages.Add(e);
        e.PackageCode = input.PackageCode.Trim().ToUpperInvariant();
        e.PackageName = input.PackageName.Trim();
        e.Category = string.IsNullOrWhiteSpace(input.Category) ? "Combo 3S" : input.Category.Trim();
        e.CostPrice = Math.Max(0m, input.CostPrice);
        e.RetailPrice = Math.Max(0m, input.RetailPrice);
        e.Taxable = input.Taxable;
        e.ApplicableModels = string.IsNullOrWhiteSpace(input.ApplicableModels) ? "ALL" : input.ApplicableModels.Trim().ToUpperInvariant();
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteAccessoryAsync(int id)
    {
        var e = await db.AccessoryPackages.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.AccessoryPackages.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<PromotionCampaign>> ListPromotionsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.PromotionCampaigns.AsNoTracking().OrderBy(x => x.PromoCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.PromoCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.PromoName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<PromotionCampaign> UpsertPromotionAsync(int? id, PromotionCampaign input)
    {
        if (string.IsNullOrWhiteSpace(input.PromoCode) || string.IsNullOrWhiteSpace(input.PromoName))
            throw new InvalidOperationException("Cần Mã CTKM và Tên chương trình.");
        var e = id is > 0
            ? await db.PromotionCampaigns.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy khuyến mãi.")
            : new PromotionCampaign { OrgId = Org };
        if (e.Id == 0) db.PromotionCampaigns.Add(e);
        e.PromoCode = input.PromoCode.Trim().ToUpperInvariant();
        e.PromoName = input.PromoName.Trim();
        e.DiscountType = string.IsNullOrWhiteSpace(input.DiscountType) ? "Amount" : input.DiscountType.Trim();
        e.DiscountValue = Math.Max(0m, input.DiscountValue);
        e.ApplicableModelCodes = string.IsNullOrWhiteSpace(input.ApplicableModelCodes) ? "ALL" : input.ApplicableModelCodes.Trim().ToUpperInvariant();
        e.TotalBudget = Math.Max(0m, input.TotalBudget);
        e.RedeemedAmount = Math.Max(0m, input.RedeemedAmount);
        e.ValidFrom = input.ValidFrom == default ? DateTime.Today : input.ValidFrom;
        e.ValidTo = input.ValidTo == default ? DateTime.Today.AddDays(30) : input.ValidTo;
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeletePromotionAsync(int id)
    {
        var e = await db.PromotionCampaigns.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.PromotionCampaigns.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<BankPartner>> ListBanksAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.BankPartners.AsNoTracking().OrderBy(x => x.BankCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.BankCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.BankName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<BankPartner> UpsertBankAsync(int? id, BankPartner input)
    {
        if (string.IsNullOrWhiteSpace(input.BankCode) || string.IsNullOrWhiteSpace(input.BankName))
            throw new InvalidOperationException("Cần Mã ngân hàng và Tên ngân hàng.");
        var e = id is > 0
            ? await db.BankPartners.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy ngân hàng.")
            : new BankPartner { OrgId = Org };
        if (e.Id == 0) db.BankPartners.Add(e);
        e.BankCode = input.BankCode.Trim().ToUpperInvariant();
        e.BankName = input.BankName.Trim();
        e.PreferentialRatePct = Math.Clamp(input.PreferentialRatePct, 0m, 30m);
        e.MaxLtvPct = Math.Clamp(input.MaxLtvPct, 10m, 100m);
        e.MaxTermMonths = Math.Clamp(input.MaxTermMonths, 12, 120);
        e.SlaApprovalHours = Math.Max(1, input.SlaApprovalHours);
        e.RmContactName = input.RmContactName?.Trim();
        e.RmPhone = input.RmPhone?.Trim();
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteBankAsync(int id)
    {
        var e = await db.BankPartners.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.BankPartners.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<ReasonCode>> ListReasonCodesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.ReasonCodes.AsNoTracking().OrderBy(x => x.Category).ThenBy(x => x.Code).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.Code.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Title.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<ReasonCode> UpsertReasonCodeAsync(int? id, ReasonCode input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Title))
            throw new InvalidOperationException("Cần Mã lý do và Tiêu đề.");
        var e = id is > 0
            ? await db.ReasonCodes.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy mã lý do.")
            : new ReasonCode { OrgId = Org };
        if (e.Id == 0) db.ReasonCodes.Add(e);
        e.Category = string.IsNullOrWhiteSpace(input.Category) ? "LeadLost" : input.Category.Trim();
        e.Code = input.Code.Trim().ToUpperInvariant();
        e.Title = input.Title.Trim();
        e.Description = input.Description?.Trim();
        e.IsActive = input.IsActive;
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteReasonCodeAsync(int id)
    {
        var e = await db.ReasonCodes.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.ReasonCodes.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<EnterprisePaged<TradeInAppraisal>> ListTradeInsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.TradeInAppraisals.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.AppraisalNo.Contains(q, StringComparison.OrdinalIgnoreCase) || x.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.BrandModel.Contains(q, StringComparison.OrdinalIgnoreCase) || x.PlateNo.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<TradeInAppraisal> UpsertTradeInAsync(int? id, TradeInAppraisal input)
    {
        if (string.IsNullOrWhiteSpace(input.CustomerName) || string.IsNullOrWhiteSpace(input.BrandModel))
            throw new InvalidOperationException("Cần Tên khách hàng và Xe cũ (Trade-in).");
        var prefix = $"TDIN-{DateTime.Now:yyMMdd}-";
        var e = id is > 0
            ? await db.TradeInAppraisals.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy phiếu thẩm định xe cũ.")
            : new TradeInAppraisal { OrgId = Org, AppraisalNo = DocNo.Next(await db.TradeInAppraisals.Where(x => x.AppraisalNo.StartsWith(prefix)).Select(x => x.AppraisalNo).ToListAsync(), prefix, 2) };
        if (e.Id == 0) db.TradeInAppraisals.Add(e);
        if (!string.IsNullOrWhiteSpace(input.AppraisalNo)) e.AppraisalNo = input.AppraisalNo.Trim().ToUpperInvariant();
        e.LeadId = input.LeadId;
        e.CustomerName = input.CustomerName.Trim();
        e.CustomerPhone = input.CustomerPhone?.Trim() ?? "";
        e.BrandModel = input.BrandModel.Trim();
        e.ManufactureYear = input.ManufactureYear > 1995 ? input.ManufactureYear : 2021;
        e.PlateNo = input.PlateNo?.Trim().ToUpperInvariant() ?? "";
        e.Vin = input.Vin?.Trim().ToUpperInvariant();
        e.OdoKm = Math.Max(0, input.OdoKm);
        e.ConditionGrade = string.IsNullOrWhiteSpace(input.ConditionGrade) ? "A" : input.ConditionGrade.Trim().ToUpperInvariant();
        e.OfferedPrice = Math.Max(0m, input.OfferedPrice);
        e.ApprovedPrice = input.ApprovedPrice > 0 ? input.ApprovedPrice : e.OfferedPrice;
        e.Status = string.IsNullOrWhiteSpace(input.Status) ? "Offered" : input.Status.Trim();
        e.AppraiserName = input.AppraiserName?.Trim();
        e.LinkedDealId = input.LinkedDealId;
        e.Note = input.Note?.Trim();
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteTradeInAsync(int id)
    {
        var e = await db.TradeInAppraisals.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return false;
        db.TradeInAppraisals.Remove(e);
        await db.SaveChangesAsync();
        return true;
    }

    // ───────────────────────── Quotations & Approval Tiers ─────────────────────────
    public async Task<EnterprisePaged<object>> ListQuotationsAsync(string? status, string? q, int page = 1, int pageSize = 15)
    {
        var models = await db.Models.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.Name);
        var list = await db.ShowroomQuotations.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(status))
            list = list.Where(x => string.Equals(x.ApprovalStatus, status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.QuoteNo.Contains(q, StringComparison.OrdinalIgnoreCase) || x.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.CustomerPhone.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        var mapped = list.Select(x => (object)new
        {
            x.Id, x.QuoteNo, x.LeadId, x.ModelId, modelName = models.GetValueOrDefault(x.ModelId, "—"),
            x.CustomerName, x.CustomerPhone, x.BranchCode, x.SalesPerson, x.ProvinceCode,
            x.VehicleListPrice, x.DiscountAmount, x.AccessoriesAmount, x.RollingEstimateTotal,
            x.DiscountPct, x.ApprovalTier, x.ApprovalStatus, x.ApprovedBy, x.RejectReason,
            x.ConvertedDealId, x.Note, x.ValidUntil, x.CreatedAt
        });
        return PageList(mapped, page, pageSize);
    }

    public async Task<object?> GetQuotationByIdAsync(int id)
    {
        var x = await db.ShowroomQuotations.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id);
        if (x is null) return null;
        var model = await db.Models.AsNoTracking().FirstOrDefaultAsync(m => m.Id == x.ModelId);
        return new
        {
            x.Id, x.QuoteNo, x.LeadId, x.ModelId,
            modelName = model?.Name ?? "—",
            modelCode = model?.Code ?? "",
            modelFuelType = model?.FuelType ?? "",
            modelSeats = model?.Seats ?? 5,
            modelImageUrl = model?.ImageUrl,
            x.CustomerName, x.CustomerPhone, x.BranchCode, x.SalesPerson, x.ProvinceCode,
            x.VehicleListPrice, x.DiscountAmount, x.AccessoriesAmount, x.RollingEstimateTotal,
            x.DiscountPct, x.ApprovalTier, x.ApprovalStatus, x.ApprovedBy, x.RejectReason,
            x.ConvertedDealId, x.Note, x.ValidUntil, x.CreatedAt
        };
    }

    public async Task<ShowroomQuotation> CreateQuotationAsync(int leadId, int modelId, decimal discountAmount, decimal accessoriesAmount, string? provinceCode, string? branchCode, string? salesPerson, string? note)
    {
        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == leadId) ?? throw new InvalidOperationException("Không tìm thấy khách hàng Lead.");
        var model = await db.Models.FirstOrDefaultAsync(m => m.Id == modelId) ?? throw new InvalidOperationException("Không tìm thấy mẫu xe.");
        var prov = !string.IsNullOrWhiteSpace(provinceCode) ? provinceCode.Trim().ToUpperInvariant() : (lead.ProvinceCode ?? "HN");
        var disc = Math.Clamp(discountAmount, 0m, model.ListPrice);
        var acc = Math.Max(0m, accessoriesAmount);
        var rolling = TaxAndLoanService.CalculateRollingCost(model.ListPrice, disc, acc, prov, model.FuelType, model.Segment, model.Seats ?? 5, model.TaxBasePrice);
        var pct = model.ListPrice > 0 ? Math.Round(disc * 100m / model.ListPrice, 2) : 0m;
        var tier = pct > 10m ? "Director" : pct > 5m ? "Manager" : "Auto";
        var status = tier == "Auto" ? "Approved" : tier == "Manager" ? "PendingManager" : "PendingDirector";

        var prefix = $"BG-SR-{DateTime.Now:yyMM}-";
        var q = new ShowroomQuotation
        {
            OrgId = Org,
            QuoteNo = DocNo.Next(await db.ShowroomQuotations.Where(x => x.QuoteNo.StartsWith(prefix)).Select(x => x.QuoteNo).ToListAsync(), prefix, 3),
            LeadId = lead.Id,
            ModelId = model.Id,
            CustomerName = lead.Name,
            CustomerPhone = lead.Phone,
            BranchCode = string.IsNullOrWhiteSpace(branchCode) ? "SR-HN-01" : branchCode.Trim().ToUpperInvariant(),
            SalesPerson = salesPerson?.Trim() ?? lead.SalesPerson,
            ProvinceCode = prov,
            VehicleListPrice = model.ListPrice,
            DiscountAmount = disc,
            AccessoriesAmount = acc,
            RollingEstimateTotal = rolling.TotalRollingPayable,
            DiscountPct = pct,
            ApprovalTier = tier,
            ApprovalStatus = status,
            Note = note?.Trim(),
            ValidUntil = DateTime.Today.AddDays(15)
        };
        db.ShowroomQuotations.Add(q);
        Audit("ShowroomQuotation", q.QuoteNo, "Create", null, q.ApprovalStatus, q.SalesPerson ?? "sales", $"Báo giá {model.Name}, CK {pct}% (Cấp duyệt: {tier})");
        await db.SaveChangesAsync();
        return q;
    }

    private static void RequireQuote(ShowroomQuotation q, string action, params string[] allowed)
    {
        if (allowed.Contains(q.ApprovalStatus)) return;
        var now = q.ApprovalStatus switch
        {
            "Approved" => "đã duyệt", "SentToCustomer" => "đã gửi khách", "Accepted" => "khách đã chấp nhận",
            "Converted" => "đã chuyển thành thương vụ", "Rejected" => "đã bị từ chối", _ => q.ApprovalStatus
        };
        throw new InvalidOperationException($"Báo giá {q.QuoteNo} {now}, không thể {action}.");
    }

    public async Task<ShowroomQuotation?> RequestQuotationApprovalAsync(int id)
    {
        var q = await db.ShowroomQuotations.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return null;
        RequireQuote(q, "trình duyệt", "Draft", "Rejected", "PendingManager", "PendingDirector");
        var prev = q.ApprovalStatus;
        q.ApprovalStatus = q.DiscountPct > 10m ? "PendingDirector" : "PendingManager";
        q.ApprovalTier = q.DiscountPct > 10m ? "Director" : "Manager";
        Audit("ShowroomQuotation", q.QuoteNo, "RequestApproval", prev, q.ApprovalStatus, q.SalesPerson ?? "sales", $"Trình duyệt CK {q.DiscountPct}%");
        await db.SaveChangesAsync();
        return q;
    }

    public async Task<ShowroomQuotation?> ApproveQuotationAsync(int id, string? approver)
    {
        var q = await db.ShowroomQuotations.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return null;
        RequireQuote(q, "phê duyệt", "PendingManager", "PendingDirector");
        var prev = q.ApprovalStatus;
        q.ApprovalStatus = "Approved";
        q.ApprovedBy = string.IsNullOrWhiteSpace(approver) ? (q.ApprovalTier == "Director" ? "Giám đốc Showroom" : "Trưởng phòng KD") : approver.Trim();
        q.RejectReason = null;
        Audit("ShowroomQuotation", q.QuoteNo, "Approve", prev, q.ApprovalStatus, q.ApprovedBy, $"Phê duyệt CK {q.DiscountPct}%");
        await db.SaveChangesAsync();
        return q;
    }

    public async Task<ShowroomQuotation?> RejectQuotationAsync(int id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần nhập lý do từ chối chiết khấu.");
        var q = await db.ShowroomQuotations.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return null;
        RequireQuote(q, "từ chối", "PendingManager", "PendingDirector");
        var prev = q.ApprovalStatus;
        q.ApprovalStatus = "Rejected";
        q.RejectReason = reason.Trim();
        Audit("ShowroomQuotation", q.QuoteNo, "Reject", prev, q.ApprovalStatus, "manager", q.RejectReason);
        await db.SaveChangesAsync();
        return q;
    }

    public async Task<ShowroomQuotation?> SendQuotationAsync(int id)
    {
        var q = await db.ShowroomQuotations.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return null;
        if (q.DiscountPct > 5m && q.ApprovalStatus is not ("Approved" or "SentToCustomer" or "Accepted"))
            throw new InvalidOperationException($"Báo giá giảm {q.DiscountPct}% (>5%) bắt buộc phải được Phê duyệt ({q.ApprovalTier}) trước khi gửi khách.");
        if (q.ApprovalStatus is "Rejected" or "Converted")
            RequireQuote(q, "gửi khách");
        var prev = q.ApprovalStatus;
        q.ApprovalStatus = "SentToCustomer";
        Audit("ShowroomQuotation", q.QuoteNo, "Send", prev, q.ApprovalStatus, q.SalesPerson ?? "sales", "Đã gửi báo giá cho khách hàng");
        await db.SaveChangesAsync();
        return q;
    }

    public async Task<(Deal deal, ShowroomQuotation quote)> ConvertQuotationToDealAsync(int id)
    {
        var q = await db.ShowroomQuotations.FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy báo giá.");
        if (q.DiscountPct > 5m && q.ApprovalStatus is not ("Approved" or "SentToCustomer" or "Accepted"))
            throw new InvalidOperationException($"Báo giá {q.QuoteNo} giảm {q.DiscountPct}% chưa được phê duyệt — không thể chốt thành Thương vụ!");
        if (q.ConvertedDealId.HasValue)
            throw new InvalidOperationException($"Báo giá {q.QuoteNo} đã được chuyển thành Deal trước đó.");
        if (q.ApprovalStatus == "Rejected") RequireQuote(q, "chốt thành thương vụ");

        var model = await db.Models.FirstOrDefaultAsync(m => m.Id == q.ModelId) ?? throw new InvalidOperationException("Không tìm thấy mẫu xe.");
        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == q.LeadId) ?? throw new InvalidOperationException("Không tìm thấy khách hàng.");
        var rolling = TaxAndLoanService.CalculateRollingCost(q.VehicleListPrice, q.DiscountAmount, q.AccessoriesAmount, q.ProvinceCode, model.FuelType, model.Segment, model.Seats ?? 5, model.TaxBasePrice);

        var dealId = await showroomSvc.CreateDealAsync(new Deal
        {
            LeadId = lead.Id,
            ModelId = model.Id,
            Price = q.VehicleListPrice,
            Discount = q.DiscountAmount,
            AccessoriesAmount = q.AccessoriesAmount,
            IsPriceVatInclusive = true,
            ProvinceCode = rolling.ProvinceCode,
            TaxBasePrice = rolling.TaxBasePrice,
            VatAmount = rolling.ExtractedVat,
            RegistrationFee = rolling.RegistrationFee,
            PlateFee = rolling.PlateFee,
            InsuranceAmount = rolling.PhysicalInsuranceFee + rolling.TndsFee + rolling.InspectionFee + rolling.RoadFee,
            BranchCode = q.BranchCode,
            QuotationNo = q.QuoteNo,
            BuyerName = lead.Name,
            BuyerPhone = lead.Phone,
            BuyerIdNo = lead.IdentityNo,
            BuyerAddress = lead.Address,
            SalesPerson = q.SalesPerson ?? lead.SalesPerson
        });

        var deal = await showroomSvc.GetDealAsync(dealId) ?? throw new InvalidOperationException("Lỗi tạo thương vụ.");
        q.ApprovalStatus = "Converted";
        q.ConvertedDealId = deal.Id;
        Audit("ShowroomQuotation", q.QuoteNo, "ConvertToDeal", "Approved", "Converted", q.SalesPerson ?? "sales", $"Chốt thành Thương vụ {deal.Code}");
        await db.SaveChangesAsync();
        return (deal, q);
    }

    // ───────────────────────── Payments & Loan Applications ─────────────────────────
    public async Task<EnterprisePaged<PaymentReceipt>> ListPaymentsAsync(string? receiptType, string? q, int page = 1, int pageSize = 15)
    {
        var list = await db.PaymentReceipts.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(receiptType))
            list = list.Where(x => string.Equals(x.ReceiptType, receiptType.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.ReceiptNo.Contains(q, StringComparison.OrdinalIgnoreCase) || x.DealCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public Task<List<PaymentReceipt>> ListDealPaymentsAsync(int dealId)
        => db.PaymentReceipts.AsNoTracking().Where(x => x.DealId == dealId).OrderByDescending(x => x.Id).ToListAsync();

    public async Task<PaymentReceipt> CreatePaymentAsync(int dealId, string receiptType, string paymentMethod, decimal amount, string? bankRefNo, string? note)
    {
        if (amount <= 0) throw new InvalidOperationException("Số tiền thu phải > 0.");
        var deal = await db.Deals.Include(d => d.Lead).FirstOrDefaultAsync(d => d.Id == dealId) ?? throw new InvalidOperationException("Không tìm thấy thương vụ.");
        if (deal.Status == DealStatus.Cancelled) throw new InvalidOperationException($"Thương vụ {deal.Code} đã hủy, không thể lập phiếu thu.");
        var prefix = $"PT-{DateTime.Now:yyMMdd}-";
        var receipt = new PaymentReceipt
        {
            OrgId = Org,
            ReceiptNo = DocNo.Next(await db.PaymentReceipts.Where(x => x.ReceiptNo.StartsWith(prefix)).Select(x => x.ReceiptNo).ToListAsync(), prefix, 3),
            DealId = deal.Id,
            DealCode = deal.Code,
            CustomerName = deal.BuyerName ?? deal.Lead?.Name ?? "",
            ReceiptType = string.IsNullOrWhiteSpace(receiptType) ? "Deposit" : receiptType.Trim(),
            PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "VietQR" : paymentMethod.Trim(),
            BankRefNo = bankRefNo?.Trim(),
            Amount = amount,
            VerificationStatus = "Pending",
            Note = note?.Trim()
        };
        db.PaymentReceipts.Add(receipt);
        Audit("PaymentReceipt", receipt.ReceiptNo, "Create", null, "Pending", "sales", $"Lập phiếu thu {receipt.ReceiptType} {amount:N0} đ cho {deal.Code}");
        await db.SaveChangesAsync();
        return receipt;
    }

    public async Task<PaymentReceipt?> VerifyPaymentAsync(int id, string? actor)
    {
        var r = await db.PaymentReceipts.FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return null;
        if (r.VerificationStatus == "Verified") return r;
        var deal = await db.Deals.Include(d => d.HandoverChecklist).Include(d => d.Lead).FirstOrDefaultAsync(d => d.Id == r.DealId);
        if (deal?.Status == DealStatus.Cancelled)
            throw new InvalidOperationException($"Thương vụ {deal.Code} đã hủy, không thể xác nhận phiếu {r.ReceiptNo}.");
        r.VerificationStatus = "Verified";
        r.VerifiedBy = string.IsNullOrWhiteSpace(actor) ? "Kế toán trưởng" : actor.Trim();
        r.VerifiedAt = DateTime.Now;

        if (deal != null)
        {
            if (r.ReceiptType is "Deposit" or "Counterpart" or "TradeInOffset")
            {
                // Khi còn báo giá, DepositAmount là tiền cọc dự kiến; phiếu thật đầu tiên thay số đó, không cộng dồn.
                deal.DepositAmount = deal.Status == DealStatus.Quoted ? r.Amount : deal.DepositAmount + r.Amount;
                deal.DepositAt ??= DateTime.Now;
                if (deal.Status == DealStatus.Quoted)
                {
                    deal.Status = DealStatus.Deposited;
                    deal.FunnelStage = ShowroomFunnelStage.DepositPaid;
                }
                if (deal.HandoverChecklist != null) deal.HandoverChecklist.DepositCleared = true;
            }
            else if (r.ReceiptType is "BankDisbursement")
            {
                deal.BankApproved = true;
                if (deal.HandoverChecklist != null) deal.HandoverChecklist.BankDisbursementCleared = true;
            }
        }
        Audit("PaymentReceipt", r.ReceiptNo, "Verify", "Pending", "Verified", r.VerifiedBy, $"Đối soát xác nhận tiền về cho {r.DealCode}: {r.Amount:N0} đ");
        await db.SaveChangesAsync();
        return r;
    }

    public async Task<EnterprisePaged<LoanApplication>> ListLoansAsync(string? status, string? q, int page = 1, int pageSize = 15)
    {
        var list = await db.LoanApplications.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(status))
            list = list.Where(x => string.Equals(x.Status, status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.LoanNo.Contains(q, StringComparison.OrdinalIgnoreCase) || x.DealCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<LoanApplication> CreateLoanAsync(int dealId, string bankCode, decimal loanAmount, int termMonths, decimal? ratePct, string? note)
    {
        if (loanAmount <= 0) throw new InvalidOperationException("Số tiền vay phải > 0.");
        var deal = await db.Deals.Include(d => d.Lead).FirstOrDefaultAsync(d => d.Id == dealId) ?? throw new InvalidOperationException("Không tìm thấy thương vụ.");
        if (deal.Status is DealStatus.Cancelled or DealStatus.Delivered)
            throw new InvalidOperationException($"Thương vụ {deal.Code} {(deal.Status == DealStatus.Cancelled ? "đã hủy" : "đã giao xe")}, không thể nộp hồ sơ vay.");
        if (loanAmount > deal.TotalPayable)
            throw new InvalidOperationException($"Số tiền vay vượt tổng phải trả của thương vụ ({deal.TotalPayable:N0} đ).");
        if (string.IsNullOrWhiteSpace(bankCode)) throw new InvalidOperationException("Cần chọn ngân hàng.");
        var prefix = $"LN-{DateTime.Now:yyMMdd}-";
        var bank = await db.BankPartners.FirstOrDefaultAsync(b => b.BankCode == bankCode.Trim().ToUpperInvariant());
        var loan = new LoanApplication
        {
            OrgId = Org,
            LoanNo = DocNo.Next(await db.LoanApplications.Where(x => x.LoanNo.StartsWith(prefix)).Select(x => x.LoanNo).ToListAsync(), prefix, 3),
            DealId = deal.Id,
            DealCode = deal.Code,
            CustomerName = deal.BuyerName ?? deal.Lead?.Name ?? "",
            BankCode = bank?.BankCode ?? bankCode.Trim().ToUpperInvariant(),
            BankName = bank?.BankName ?? bankCode,
            LoanAmount = loanAmount,
            LtvPct = deal.Price > 0 ? Math.Round(loanAmount * 100m / deal.Price, 1) : 75m,
            TermMonths = termMonths > 0 ? termMonths : 60,
            InterestRatePct = ratePct ?? bank?.PreferentialRatePct ?? 7.9m,
            Status = "Submitted",
            Note = note?.Trim()
        };
        deal.PaymentMethod = PayMethod.Installment;
        deal.BankName = loan.BankName;
        deal.LoanAmount = loanAmount;
        db.LoanApplications.Add(loan);
        Audit("LoanApplication", loan.LoanNo, "Create", null, "Submitted", "sales", $"Nộp hồ sơ vay {loan.BankName} ({loanAmount:N0} đ) cho {deal.Code}");
        await db.SaveChangesAsync();
        return loan;
    }

    private static readonly string[] LoanSteps = ["CollectingDocs", "Submitted", "Appraised", "GuaranteeIssued", "MortgageRegistered", "Disbursed"];

    public async Task<LoanApplication?> TransitionLoanAsync(int id, string nextStatus, string? guaranteeNo, string? rejectReason, string? note)
    {
        var loan = await db.LoanApplications.FirstOrDefaultAsync(x => x.Id == id);
        if (loan is null) return null;
        var prev = loan.Status;
        var next = nextStatus?.Trim() ?? "";
        if (string.Equals(prev, "Disbursed", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(prev, "Rejected", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Hồ sơ vay {loan.LoanNo} đã ở trạng thái kết thúc ({prev}), không thể chuyển sang {next}.");
        if (string.Equals(prev, next, StringComparison.OrdinalIgnoreCase))
            return loan;
        if (Array.IndexOf(LoanSteps, next) <= Array.IndexOf(LoanSteps, prev) && next != "Rejected" || !LoanSteps.Append("Rejected").Contains(next))
            throw new InvalidOperationException($"Không thể chuyển hồ sơ vay {loan.LoanNo} từ {prev} sang '{next}'.");
        if (next == "Disbursed" && prev is "CollectingDocs" or "Submitted")
            throw new InvalidOperationException($"Hồ sơ vay {loan.LoanNo} chưa được ngân hàng thẩm định, chưa thể giải ngân.");
        var deal = await db.Deals.Include(d => d.HandoverChecklist).Include(d => d.Lead).FirstOrDefaultAsync(d => d.Id == loan.DealId);
        if (deal?.Status == DealStatus.Cancelled && next != "Rejected")
            throw new InvalidOperationException($"Thương vụ {deal.Code} đã hủy, chỉ có thể từ chối hồ sơ vay.");

        if (next == "GuaranteeIssued")
        {
            loan.Status = "GuaranteeIssued";
            loan.GuaranteeNo = string.IsNullOrWhiteSpace(guaranteeNo) ? $"BL-{loan.BankCode}-{loan.DealCode}" : guaranteeNo.Trim();
            loan.GuaranteeAmount = loan.LoanAmount;
            if (deal != null)
            {
                deal.BankApproved = true;
                if (deal.FunnelStage < ShowroomFunnelStage.BankLoanApproval) deal.FunnelStage = ShowroomFunnelStage.BankLoanApproval;
                if (deal.HandoverChecklist != null) deal.HandoverChecklist.BankDisbursementCleared = true;
            }
        }
        else if (next == "Disbursed")
        {
            loan.Status = "Disbursed";
            loan.GuaranteeNo ??= $"BL-{loan.BankCode}-{loan.DealCode}";
            loan.GuaranteeAmount = loan.LoanAmount;
            loan.DisbursedAt = DateTime.Now;
            if (deal != null)
            {
                deal.BankApproved = true;
                if (deal.HandoverChecklist != null) deal.HandoverChecklist.BankDisbursementCleared = true;
                var prefix = $"PT-GN-{DateTime.Now:yyMMdd}-";
                db.PaymentReceipts.Add(new PaymentReceipt
                {
                    OrgId = Org,
                    ReceiptNo = DocNo.Next(await db.PaymentReceipts.Where(x => x.ReceiptNo.StartsWith(prefix)).Select(x => x.ReceiptNo).ToListAsync(), prefix, 3),
                    DealId = deal.Id, DealCode = deal.Code, CustomerName = loan.CustomerName,
                    ReceiptType = "BankDisbursement", PaymentMethod = "Giải ngân Ngân hàng",
                    BankRefNo = loan.GuaranteeNo, Amount = loan.LoanAmount,
                    VerificationStatus = "Verified", VerifiedBy = loan.BankName, VerifiedAt = DateTime.Now,
                    Note = $"Giải ngân từ hồ sơ {loan.LoanNo}"
                });
            }
        }
        else if (next == "Rejected")
        {
            if (string.IsNullOrWhiteSpace(rejectReason)) throw new InvalidOperationException("Cần nhập lý do ngân hàng từ chối.");
            loan.Status = "Rejected";
            loan.RejectReason = rejectReason.Trim();
        }
        else
        {
            loan.Status = next;
        }
        if (!string.IsNullOrWhiteSpace(note)) loan.Note = note.Trim();
        Audit("LoanApplication", loan.LoanNo, "Transition", prev, loan.Status, loan.BankName, $"Cập nhật hồ sơ vay {loan.DealCode} -> {loan.Status}");
        await db.SaveChangesAsync();
        return loan;
    }

    // ───────────────────────── VIN Swap & Outbox & Audit ─────────────────────────
    public async Task<(bool ok, string msg, Deal? deal)> SwapDealVinAsync(int dealId, string newVin, string reason, string? actor)
    {
        if (string.IsNullOrWhiteSpace(newVin)) return (false, "Cần nhập số VIN mới.", null);
        if (string.IsNullOrWhiteSpace(reason)) return (false, "Cần nhập lý do đổi VIN.", null);
        var d = await db.Deals.Include(x => x.HandoverChecklist).Include(x => x.Model).Include(x => x.Lead).FirstOrDefaultAsync(x => x.Id == dealId);
        if (d is null) return (false, "Không tìm thấy thương vụ.", null);
        if (d.Status is DealStatus.Delivered or DealStatus.Cancelled)
            return (false, "Chỉ được đổi VIN cho thương vụ chưa giao và chưa hủy.", d);

        var normVin = newVin.Trim().ToUpperInvariant();
        if (await db.Deals.AnyAsync(x => x.Id != dealId && x.Status != DealStatus.Cancelled && x.Vin == normVin))
            return (false, $"Số VIN {normVin} đang được gán cho thương vụ khác.", d);

        var oldVin = d.Vin;
        if (!string.IsNullOrWhiteSpace(oldVin))
        {
            var oldUnit = await db.VehicleUnits.FirstOrDefaultAsync(u => u.Vin == oldVin);
            if (oldUnit != null) { oldUnit.Status = "InStock"; oldUnit.ReservedDealId = null; oldUnit.ReservedDealCode = null; }
        }

        var newUnit = await db.VehicleUnits.FirstOrDefaultAsync(u => u.Vin == normVin);
        if (newUnit != null)
        {
            if (newUnit.Status is "Delivered" or "Damaged")
                return (false, $"Xe {normVin} đang ở trạng thái {newUnit.Status} — không thể điều chuyển.", d);
            newUnit.Status = "Allocated";
            newUnit.ReservedDealId = d.Id;
            newUnit.ReservedDealCode = d.Code;
            d.EngineNo = newUnit.EngineNo ?? d.EngineNo;
            d.ChassisNo = newUnit.ChassisNo ?? d.ChassisNo;
            d.Color = newUnit.ExteriorColor;
        }
        d.Vin = normVin;

        // Guard: Reset PDI identity verification so KTV must re-verify swapped VIN
        if (d.HandoverChecklist != null)
        {
            d.HandoverChecklist.VinVerified = false;
            d.HandoverChecklist.EngineNoVerified = false;
            d.HandoverChecklist.ChassisNoVerified = false;
            d.HandoverChecklist.UpdatedAt = DateTime.Now;
        }

        db.DealVinHistories.Add(new DealVinHistory
        {
            OrgId = Org, DealId = d.Id, DealCode = d.Code, OldVin = oldVin, NewVin = normVin,
            Reason = reason.Trim(), ChangedBy = string.IsNullOrWhiteSpace(actor) ? "showroom-mgr" : actor.Trim()
        });
        Audit("Deal", d.Code, "SwapVin", oldVin, normVin, actor ?? "showroom-mgr", $"Đổi VIN từ {oldVin ?? "trống"} -> {normVin}: {reason.Trim()}");
        await db.SaveChangesAsync();
        return (true, $"Đã đổi VIN {oldVin ?? "—"} → {normVin} và reset xác minh PDI.", d);
    }

    public async Task<EnterprisePaged<IntegrationOutbox>> ListOutboxAsync(string? status, int page = 1, int pageSize = 25)
    {
        var list = await db.IntegrationOutboxes.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(status))
            list = list.Where(x => string.Equals(x.Status, status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    public async Task<IntegrationOutbox?> RetryOutboxAsync(int id)
    {
        var ev = await db.IntegrationOutboxes.FirstOrDefaultAsync(x => x.Id == id);
        if (ev is null) return null;
        if (ev.Status == "Sent") return ev; // đã gửi rồi thì không gửi lần hai (tránh cộng điểm, cấp đơn trùng)
        var deal = await db.Deals.Include(x => x.Model).FirstOrDefaultAsync(x => x.Id == ev.DealId);
        var payload = deal is null ? null : DeliveryPayload.For(ev.TargetService, deal);
        ev.RetryCount++;
        if (payload is null)
        {
            ev.Status = "Failed";
            ev.ResponseSummary = deal is null ? "Không còn thương vụ gốc, không gửi lại được" : $"App chưa nối {ev.TargetService}, không gửi lại được";
            await db.SaveChangesAsync();
            return ev;
        }
        try
        {
            var baseUrl = ev.TargetService switch
            {
                "MiniInsurance" => Environment.GetEnvironmentVariable("MINIINSURANCE_URL") ?? "https://miniinsurance-n1vy.onrender.com",
                "MiniStamp" => Environment.GetEnvironmentVariable("MINISTAMP_URL") ?? "https://ministamp-adcz.onrender.com",
                "MiniLoyalty" => Environment.GetEnvironmentVariable("MINILOYALTY_URL") ?? "https://miniloyalty-28im.onrender.com",
                _ => Environment.GetEnvironmentVariable("MININOTIFY_URL") ?? "https://mininotify-take.onrender.com"
            };
            var http = httpFactory.CreateClient();
            http.Timeout = TimeSpan.FromSeconds(5);
            var res = await http.PostAsJsonAsync($"{baseUrl}{ev.Endpoint}", payload);
            ev.Status = res.IsSuccessStatusCode ? "Sent" : "Failed";
            ev.HttpStatus = (int)res.StatusCode;
            ev.ResponseSummary = res.IsSuccessStatusCode ? "Retry thành công" : $"HTTP {(int)res.StatusCode}";
            if (res.IsSuccessStatusCode)
            {
                ev.SentAt = DateTime.Now;
                if (ev.TargetService is "MiniInsurance" or "MiniStamp")
                {
                    var body = await res.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                    var code = body.TryGetProperty(ev.TargetService == "MiniStamp" ? "qrId" : "code", out var c) ? c.GetString() : null;
                    if (code != null && ev.TargetService == "MiniStamp") deal!.WarrantyStampCode = code;
                    else if (code != null) deal!.InsurancePolicyCode = code;
                    ev.ResponseSummary = code ?? ev.ResponseSummary;
                }
            }
        }
        catch (Exception ex)
        {
            ev.Status = "Failed";
            ev.HttpStatus = 504;
            ev.ResponseSummary = $"Retry #{ev.RetryCount} lỗi: {(ex.Message.Length > 90 ? ex.Message[..90] : ex.Message)}";
        }
        Audit("IntegrationOutbox", ev.EventNo, "Retry", "Failed", ev.Status, "ops", $"{ev.TargetService} -> {ev.ResponseSummary}");
        await db.SaveChangesAsync();
        return ev;
    }

    public async Task<EnterprisePaged<AuditLog>> ListAuditLogsAsync(string? entityType, string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.AuditLogs.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(entityType))
            list = list.Where(x => string.Equals(x.EntityType, entityType.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            list = list.Where(x => x.EntityCode.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Detail.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Actor.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return PageList(list, page, pageSize);
    }

    // ───────────────────────── 10-View Enterprise BI Report ─────────────────────────
    public async Task<EnterpriseBiReport> GetEnterpriseBiReportAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null)
    {
        var baseBi = await showroomSvc.GetConversionFunnelReportAsync(from, to, salesPerson);
        var consultants = await db.SalesConsultants.AsNoTracking().ToListAsync();
        var leads = await db.Leads.AsNoTracking().ToListAsync();
        var deals = await db.Deals.Include(d => d.Model).Include(d => d.Lead).AsNoTracking().ToListAsync();
        var units = await db.VehicleUnits.AsNoTracking().ToListAsync();
        var demos = await db.DemoVehicles.AsNoTracking().ToListAsync();
        var tds = await db.TestDrives.Include(t => t.Model).AsNoTracking().ToListAsync();
        var loans = await db.LoanApplications.AsNoTracking().ToListAsync();
        var outbox = await db.IntegrationOutboxes.AsNoTracking().ToListAsync();

        // View 3: Sales Consultant Leaderboard
        var leaderboard = consultants.Select(c =>
        {
            var cLeads = leads.Count(l => string.Equals(l.SalesPerson, c.FullName, StringComparison.OrdinalIgnoreCase));
            var cTds = tds.Count(t => t.Status == TestDriveStatus.Done && string.Equals(t.SalesPerson, c.FullName, StringComparison.OrdinalIgnoreCase));
            var cDeals = deals.Where(d => d.Status != DealStatus.Cancelled && string.Equals(d.SalesPerson, c.FullName, StringComparison.OrdinalIgnoreCase)).ToList();
            var deliv = cDeals.Count(d => d.Status == DealStatus.Delivered);
            var rev = cDeals.Sum(d => d.FinalPrice);
            var avgDisc = cDeals.Sum(d => d.Price) > 0 ? Math.Round(cDeals.Sum(d => d.Discount) * 100m / cDeals.Sum(d => d.Price), 2) : 0m;
            var att = c.MonthlyTargetUnits > 0 ? Math.Round(deliv * 100m / c.MonthlyTargetUnits, 1) : 0m;
            return new ConsultantRankMetric(c.StaffCode, c.FullName, c.BranchCode, c.MonthlyTargetUnits, cLeads, cTds, deliv, att, rev, avgDisc);
        }).OrderByDescending(x => x.Revenue).ToList();

        // View 5: VIN Stock Aging & DIO
        var today = DateTime.Today;
        var activeStock = units.Where(u => u.Status != "Delivered").Select(u =>
        {
            var age = Math.Max(0, (int)(today - u.ArrivalDate.Date).TotalDays);
            var bucket = age <= 30 ? "0-30 ngày" : age <= 60 ? "31-60 ngày" : age <= 90 ? "61-90 ngày" : ">90 ngày";
            return new VinInventoryAgingRow(u.Vin, u.ModelCode, u.ModelName, u.BranchCode, u.ExteriorColor, u.Status, age, bucket, u.CostPrice);
        }).OrderByDescending(r => r.AgeDays).ToList();

        var totalStockVal = activeStock.Sum(s => s.CostPrice);
        var avgDays = activeStock.Count > 0 ? Math.Round((decimal)activeStock.Average(s => s.AgeDays), 1) : 0m;
        var bucketOrder = new[] { "0-30 ngày", "31-60 ngày", "61-90 ngày", ">90 ngày" };
        var buckets = bucketOrder.Select(b =>
        {
            var sub = activeStock.Where(x => x.Bucket == b).ToList();
            var val = sub.Sum(x => x.CostPrice);
            return new VinAgingBucketMetric(b, sub.Count, val, totalStockVal > 0 ? Math.Round(val * 100m / totalStockVal, 1) : 0m);
        }).ToList();

        // View 6: AR & Bank Loan Disbursement Pipeline
        var loanPipe = loans.GroupBy(l => l.Status).Select(g => (object)new
        {
            status = g.Key,
            count = g.Count(),
            amount = g.Sum(x => x.LoanAmount)
        }).ToList();
        var totalRec = deals.Where(d => d.Status != DealStatus.Cancelled && d.Status != DealStatus.Delivered).Sum(d => Math.Max(0m, d.Remaining));
        var totalDisb = loans.Where(l => l.Status == "Disbursed").Sum(l => l.LoanAmount);

        // View 7: Test Drive Fleet Utilization & CSAT
        var demoUtil = demos.Select(dv =>
        {
            var matches = tds.Where(t => t.DemoVehicleCode == dv.VehicleCode || t.ModelId == dv.ModelId).ToList();
            var done = matches.Where(m => m.Status == TestDriveStatus.Done).ToList();
            var csat = done.Any(m => m.FeedbackScore.HasValue) ? Math.Round((decimal)done.Where(m => m.FeedbackScore.HasValue).Average(m => m.FeedbackScore!.Value), 2) : 5m;
            return new TestDriveUtilizationMetric(dv.VehicleCode, dv.PlateNo, dv.ModelName, dv.BranchCode, dv.CurrentOdo, matches.Count, done.Count, csat);
        }).OrderByDescending(x => x.BookingsCount).ToList();

        // View 8: Lost & Cancel Pareto
        var lostReasons = leads.Where(l => !string.IsNullOrWhiteSpace(l.LostReason))
            .Select(l => (Cat: "LeadLost", Reason: l.LostReason!))
            .Concat(deals.Where(d => d.Status == DealStatus.Cancelled && !string.IsNullOrWhiteSpace(d.CancelReason))
                .Select(d => (Cat: "DealCancel", Reason: d.CancelReason!)))
            .ToList();
        var totalReasons = Math.Max(1, lostReasons.Count);
        var pareto = lostReasons.GroupBy(x => new { x.Cat, x.Reason })
            .Select(g => new ReasonParetoMetric(g.Key.Cat, g.Key.Reason, g.Count(), Math.Round(g.Count() * 100m / totalReasons, 1)))
            .OrderByDescending(x => x.Count).ToList();

        // View 9: Tax Ledger (VAT + LPTB + Plate Fee)
        var taxRows = deals.Where(d => d.Status != DealStatus.Cancelled).Select(d => new TaxLedgerRow(
            d.Code, d.BuyerName ?? d.Lead?.Name ?? "—", d.Model?.Name ?? "—", d.ProvinceCode ?? "HN",
            Math.Max(0m, d.FinalPrice - d.VatAmount), d.VatAmount, d.RegistrationFee, d.PlateFee, d.EinvoiceNo)).ToList();

        return new EnterpriseBiReport(
            DateTime.Now,
            baseBi,
            leaderboard,
            buckets,
            activeStock,
            totalStockVal,
            avgDays,
            loanPipe,
            totalRec,
            totalDisb,
            demoUtil,
            pareto,
            taxRows,
            taxRows.Sum(x => x.VatAmount),
            taxRows.Sum(x => x.RegistrationFee),
            outbox.Count(o => o.Status == "Sent"),
            outbox.Count(o => o.Status == "Failed"));
    }

    public async Task<object> GetWorkflowLiveCountsAsync()
    {
        var activeLeads = await db.Leads.AsNoTracking().CountAsync(l => l.Stage != LeadStage.Delivered && l.Stage != LeadStage.Lost);
        var scheduledTd = await db.TestDrives.AsNoTracking().CountAsync(t => t.Status == TestDriveStatus.Scheduled);
        var quotesTotal = await db.ShowroomQuotations.AsNoTracking().CountAsync();
        var quotesPending = await db.ShowroomQuotations.AsNoTracking().CountAsync(q => q.ApprovalStatus == "PendingManager" || q.ApprovalStatus == "PendingDirector");
        var vinReserved = await db.VehicleUnits.AsNoTracking().CountAsync(v => v.Status == "Reserved");
        var vinInStock = await db.VehicleUnits.AsNoTracking().CountAsync(v => v.Status == "InStock");
        var paymentsPending = await db.PaymentReceipts.AsNoTracking().CountAsync(p => p.VerificationStatus != "Verified");
        var dealsOpen = await db.Deals.AsNoTracking().Where(d => d.Status == DealStatus.Quoted || d.Status == DealStatus.Deposited).Include(d => d.HandoverChecklist).ToListAsync();
        var handoverPending = dealsOpen.Count(d => d.HandoverChecklist == null || d.HandoverChecklist.PdiPassedCount < d.HandoverChecklist.PdiTotalCount || !d.HandoverChecklist.VinVerified);
        var platePending = dealsOpen.Count(d => string.IsNullOrWhiteSpace(d.LicensePlate) || d.Remaining > 0);
        var deliveredCount = await db.Deals.AsNoTracking().CountAsync(d => d.Status == DealStatus.Delivered);
        var agingOver60 = await db.VehicleUnits.AsNoTracking().CountAsync(v => v.Status != "Delivered" && v.ArrivalDate <= DateTime.Today.AddDays(-60));

        return new
        {
            b1Count = activeLeads + scheduledTd,
            b1TestDrives = scheduledTd,
            b2Count = quotesTotal,
            b3Pending = quotesPending,
            b3Reserved = vinReserved,
            b3InStock = vinInStock,
            b4Count = dealsOpen.Count,
            b4PaymentsPending = paymentsPending,
            b5PendingPdi = handoverPending,
            b6PendingPlate = platePending,
            b7Delivered = deliveredCount,
            b7AgingOver60 = agingOver60
        };
    }

    public async Task<(bool ok, string msg, VehicleUnit? unit)> ReserveVehicle48hAsync(int vehicleId, int? dealId, string? note, string? actor)
    {
        var unit = await db.VehicleUnits.FirstOrDefaultAsync(v => v.Id == vehicleId);
        if (unit is null) return (false, "Không tìm thấy xe VIN trong kho.", null);
        if (unit.Status is "Delivered" or "Damaged")
            return (false, $"Xe {unit.Vin} đang ở trạng thái {unit.Status}, không thể giữ chỗ 48h.", unit);
        if (unit.ReservedDealId.HasValue && unit.ReservedDealId != dealId)
            return (false, $"Xe {unit.Vin} đang giữ cho thương vụ {unit.ReservedDealCode}. Hãy nhả giữ chỗ trước.", unit);

        Deal? deal = null;
        if (dealId is > 0)
        {
            deal = await db.Deals.FirstOrDefaultAsync(d => d.Id == dealId.Value);
            if (deal is null) return (false, "Không tìm thấy thương vụ liên kết.", unit);
            if (deal.Status is DealStatus.Cancelled or DealStatus.Delivered)
                return (false, $"Thương vụ {deal.Code} đã đóng, không thể giữ xe.", unit);
            unit.ReservedDealId = deal.Id;
            unit.ReservedDealCode = deal.Code;
            if (string.IsNullOrWhiteSpace(deal.Vin))
            {
                deal.Vin = unit.Vin;
                deal.EngineNo = unit.EngineNo ?? deal.EngineNo;
                deal.ChassisNo = unit.ChassisNo ?? deal.ChassisNo;
                deal.Color = unit.ExteriorColor;
            }
        }

        unit.Status = "Reserved";
        var expiry = DateTime.Now.AddHours(48);
        unit.Note = $"Giữ chỗ 48h đến {expiry:dd/MM HH:mm}" + (string.IsNullOrWhiteSpace(note) ? "" : $" · {note.Trim()}");
        Audit("VehicleUnit", unit.Vin, "Reserve48h", "InStock", "Reserved", actor ?? "Giám đốc SR",
            $"Giữ chỗ VIN {unit.Vin} 48h {(deal != null ? $"cho Deal {deal.Code}" : "")} đến {expiry:dd/MM/yyyy HH:mm}");
        await db.SaveChangesAsync();
        return (true, $"Đã giữ chỗ VIN {unit.Vin} trong 48 giờ (đến {expiry:dd/MM HH:mm}).", unit);
    }

    public async Task<(bool ok, string msg, VehicleUnit? unit)> ReleaseVehicleHoldAsync(int vehicleId, string? actor)
    {
        var unit = await db.VehicleUnits.FirstOrDefaultAsync(v => v.Id == vehicleId);
        if (unit is null) return (false, "Không tìm thấy xe VIN.", null);
        var prev = unit.Status;
        if (prev is not ("Reserved" or "Allocated"))
            return (false, $"Xe {unit.Vin} không ở trạng thái giữ chỗ nên không có gì để nhả.", unit);
        var holder = await db.Deals.FirstOrDefaultAsync(d => d.Vin == unit.Vin && d.Status != DealStatus.Cancelled);
        if (holder?.Status == DealStatus.Delivered)
            return (false, $"Xe {unit.Vin} đã giao theo thương vụ {holder.Code}.", unit);
        if (holder != null) { holder.Vin = null; holder.EngineNo = null; holder.ChassisNo = null; }
        unit.Status = "InStock";
        unit.ReservedDealId = null;
        unit.ReservedDealCode = null;
        unit.Note = "Đã giải phóng giữ chỗ về kho InStock";
        Audit("VehicleUnit", unit.Vin, "ReleaseHold", prev, "InStock", actor ?? "Giám đốc SR", $"Nhả giữ chỗ VIN {unit.Vin}");
        await db.SaveChangesAsync();
        return (true, $"Đã nhả giữ chỗ VIN {unit.Vin} về kho sẵn bán.", unit);
    }

    public async Task<(bool ok, string msg, Deal? deal)> RegisterDealPlateAsync(int dealId, string licensePlate, string? einvoiceNo, string? actor)
    {
        if (string.IsNullOrWhiteSpace(licensePlate))
            return (false, "Vui lòng nhập Biển số đăng ký.", null);
        var deal = await db.Deals.Include(d => d.HandoverChecklist).FirstOrDefaultAsync(d => d.Id == dealId);
        if (deal is null) return (false, "Không tìm thấy thương vụ.", null);

        if (deal.Status == DealStatus.Cancelled) return (false, "Thương vụ đã hủy, không thể đăng ký biển số.", deal);

        var plate = licensePlate.Trim().ToUpperInvariant();
        if (await db.Deals.AnyAsync(d => d.Id != dealId && d.Status != DealStatus.Cancelled && d.LicensePlate == plate))
            return (false, $"Biển số {plate} đã gán cho thương vụ khác.", deal);
        deal.LicensePlate = plate;
        if (!string.IsNullOrWhiteSpace(einvoiceNo))
        {
            deal.EinvoiceNo = einvoiceNo.Trim().ToUpperInvariant();
            if (deal.HandoverChecklist != null)
            {
                deal.HandoverChecklist.EinvoiceNo = deal.EinvoiceNo;
                deal.HandoverChecklist.EinvoiceIssued = true;
            }
        }
        Audit("Deal", deal.Code, "RegisterPlate", null, plate, actor ?? "Kế toán", $"Cập nhật biển số {plate} & HĐĐT {deal.EinvoiceNo ?? "—"} cho {deal.Code}");
        await db.SaveChangesAsync();
        return (true, $"Đã cập nhật biển số {plate} cho thương vụ {deal.Code}.", deal);
    }
}
