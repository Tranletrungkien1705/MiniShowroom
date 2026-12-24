using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;

namespace MiniShowroom.Services;

public record ShowDash(
    int Leads,
    int Active,
    int TestDrivesWeek,
    int DealsOpen,
    decimal RevenueMonth,
    List<(LeadStage Stage, int Count)> Funnel,
    List<(ShowroomFunnelStage Stage, int Count)> EnterpriseFunnel);

public sealed record FunnelStageMetric(
    int Stage,
    string StageName,
    int ExactCount,
    int ReachedCount,
    decimal ConversionFromPrevPct,
    decimal ConversionFromTopPct);

public sealed record LeadSourceRoiMetric(
    int Source,
    string SourceName,
    int LeadsCount,
    int TestDrivesCount,
    int DealsCount,
    int DeliveredCount,
    decimal ConversionRatePct,
    decimal TotalRevenue,
    decimal TotalDiscount,
    decimal AvgDealValue);

public sealed record ModelRevenueMetric(
    int ModelId,
    string ModelCode,
    string ModelName,
    int UnitsQuoted,
    int UnitsDeposited,
    int UnitsDelivered,
    decimal ListValue,
    decimal TotalDiscount,
    decimal DiscountLeakagePct,
    decimal NetRevenue,
    decimal EstimatedMargin);

public sealed record DeliveryPipelineItem(
    int DealId,
    string DealCode,
    string CustomerName,
    string ModelName,
    string? Vin,
    string StatusText,
    string FunnelText,
    int PdiPassedCount,
    int PdiTotalCount,
    bool IsReadyForHandover,
    List<string> BlockingReasons,
    int DaysInPipeline);

public sealed record ConversionFunnelBiReport(
    DateTime GeneratedAt,
    int TotalLeads,
    int ActiveLeads,
    int DeliveredCount,
    int LostCount,
    int CancelledCount,
    decimal WinRatePct,
    decimal AvgCycleDays,
    decimal TotalGrossRevenue,
    decimal TotalDiscount,
    decimal DiscountLeakagePct,
    decimal EstimatedGrossMargin,
    decimal MarginPct,
    List<FunnelStageMetric> Stages,
    List<LeadSourceRoiMetric> SourceRoi,
    List<ModelRevenueMetric> ModelMetrics,
    List<DeliveryPipelineItem> DeliveryPipeline);

public sealed class HandoverChecklistUpdateReq
{
    public bool VinVerified { get; set; }
    public bool EngineNoVerified { get; set; }
    public bool ChassisNoVerified { get; set; }
    public List<PdiCheckItem>? PdiItems { get; set; }
    public string? PdiInspector { get; set; }
    public bool DepositCleared { get; set; }
    public bool BankDisbursementCleared { get; set; }
    public string? EinvoiceNo { get; set; }
    public bool EinvoiceIssued { get; set; }
    public bool AccessoriesVerified { get; set; }
    public string? AccessoriesNote { get; set; }
    public string? CustomerSignOffName { get; set; }
    public string? HandoverNotes { get; set; }
}

public interface IShowroomService
{
    Task<List<VehicleModel>> ModelsAsync(bool activeOnly = false, string? q = null, string? fuelType = null);
    Task<int> CreateModelAsync(VehicleModel m);
    Task<(bool ok, string msg)> UpdateModelAsync(int id, VehicleModel input);
    Task<(bool ok, string msg, bool isActive)> ToggleModelAsync(int id);
    Task<(bool ok, string msg)> DeleteModelAsync(int id);

    Task<List<Lead>> LeadsAsync(LeadStage? stage, string? q, ShowroomFunnelStage? funnelStage = null);
    Task<Lead?> GetLeadAsync(int id);
    Task<int> CreateLeadAsync(Lead l);
    Task<(bool ok, string msg)> UpdateLeadAsync(int id, Lead input);
    Task<(bool ok, string msg)> DeleteLeadAsync(int id);
    Task AdvanceAsync(int leadId, LeadStage to);
    Task<(bool ok, string msg, Lead? lead)> TransitionFunnelAsync(int leadId, ShowroomFunnelStage to, string? reason = null, int? dealId = null);

    Task<List<TestDrive>> TestDrivesAsync(TestDriveStatus? status = null, int? modelId = null, string? q = null);
    Task<int> BookTestDriveAsync(TestDrive td);
    Task<(bool ok, string msg)> UpdateTestDriveAsync(int id, TestDrive input);
    Task<(bool ok, string msg)> DeleteTestDriveAsync(int id);
    Task SetTestDriveStatusAsync(int id, TestDriveStatus st);

    Task<int> CreateDealAsync(Deal d);
    Task<(bool ok, string msg)> UpdateDealAsync(int id, Deal input);
    Task<(bool ok, string msg)> DeleteDealAsync(int id);
    Task<(bool ok, string msg)> DealActionAsync(int dealId, DealStatus to);
    Task<(bool ok, string msg)> DealActionAsync(int dealId, DealStatus to, string? cancelReason, bool enforceChecklistGuard = false);
    Task<(bool ok, string msg)> AssignVehicleAsync(int dealId, string? vin, string? engineNo, string? chassisNo, string? color, string? plate);
    Task<List<Deal>> DealsAsync(DealStatus? status, ShowroomFunnelStage? funnelStage = null, string? q = null);
    Task<Deal?> GetDealAsync(int id);

    Task<(HandoverChecklist checklist, Deal deal)?> GetOrCreateHandoverChecklistAsync(int dealId);
    Task<(bool ok, string msg, HandoverChecklist? checklist, Deal? deal)> SaveHandoverChecklistAsync(int dealId, HandoverChecklistUpdateReq req);
    Task<(bool ok, string msg, Deal? deal)> CompleteHandoverAsync(int dealId);
    Task<List<(Deal Deal, HandoverChecklist? Checklist)>> ListHandoverPipelineAsync();

    Task<ShowDash> DashboardAsync();
    Task<ConversionFunnelBiReport> GetConversionFunnelReportAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null);
}

public class ShowroomService(AppDbContext db, IHttpClientFactory httpFactory, ILogger<ShowroomService>? logger = null) : IShowroomService
{
    private static string InsuranceUrl => Environment.GetEnvironmentVariable("MINIINSURANCE_URL") ?? "https://miniinsurance-n1vy.onrender.com";
    private static string NotifyUrl => Environment.GetEnvironmentVariable("MININOTIFY_URL") ?? "https://mininotify-take.onrender.com";
    private static string StampUrl => Environment.GetEnvironmentVariable("MINISTAMP_URL") ?? "https://ministamp-adcz.onrender.com";
    private static string LoyaltyUrl => Environment.GetEnvironmentVariable("MINILOYALTY_URL") ?? "https://miniloyalty-28im.onrender.com";

    private static readonly Dictionary<ShowroomFunnelStage, ShowroomFunnelStage[]> ValidFunnelTransitions = new()
    {
        [ShowroomFunnelStage.WalkIn] = [ShowroomFunnelStage.TestDriveScheduled, ShowroomFunnelStage.Quoted, ShowroomFunnelStage.Lost],
        [ShowroomFunnelStage.TestDriveScheduled] = [ShowroomFunnelStage.TestDriveDone, ShowroomFunnelStage.Quoted, ShowroomFunnelStage.Lost],
        [ShowroomFunnelStage.TestDriveDone] = [ShowroomFunnelStage.Quoted, ShowroomFunnelStage.DepositPaid, ShowroomFunnelStage.Lost],
        [ShowroomFunnelStage.Quoted] = [ShowroomFunnelStage.DepositPaid, ShowroomFunnelStage.Lost, ShowroomFunnelStage.Cancelled],
        [ShowroomFunnelStage.DepositPaid] = [ShowroomFunnelStage.BankLoanApproval, ShowroomFunnelStage.HandoverCompleted, ShowroomFunnelStage.Cancelled, ShowroomFunnelStage.Lost],
        [ShowroomFunnelStage.BankLoanApproval] = [ShowroomFunnelStage.HandoverCompleted, ShowroomFunnelStage.Cancelled, ShowroomFunnelStage.Lost],
        [ShowroomFunnelStage.HandoverCompleted] = [],
        [ShowroomFunnelStage.Lost] = [ShowroomFunnelStage.WalkIn],
        [ShowroomFunnelStage.Cancelled] = [ShowroomFunnelStage.WalkIn]
    };

    private async Task OnDeliveredAsync(Deal d)
    {
        var http = httpFactory.CreateClient();
        http.Timeout = TimeSpan.FromSeconds(12);

        try
        {
            var res = await http.PostAsJsonAsync($"{InsuranceUrl}/api/ext/auto-policy", DeliveryPayload.For("MiniInsurance", d)!);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<AutoPolicyResult>();
                if (body?.code is { } code)
                {
                    d.InsurancePolicyCode = code;
                }
                db.IntegrationOutboxes.Add(new IntegrationOutbox
                {
                    OrgId = d.OrgId, EventNo = $"EV-{d.Code}-INS", DealId = d.Id, DealCode = d.Code,
                    TargetService = "MiniInsurance", Endpoint = "/api/ext/auto-policy",
                    PayloadSummary = $"BH {d.Model?.Name} ({d.BuyerName})", Status = "Sent", HttpStatus = (int)res.StatusCode,
                    ResponseSummary = d.InsurancePolicyCode ?? "OK", SentAt = DateTime.Now
                });
            }
            else
            {
                db.IntegrationOutboxes.Add(new IntegrationOutbox
                {
                    OrgId = d.OrgId, EventNo = $"EV-{d.Code}-INS", DealId = d.Id, DealCode = d.Code,
                    TargetService = "MiniInsurance", Endpoint = "/api/ext/auto-policy",
                    PayloadSummary = $"BH {d.Model?.Name} ({d.BuyerName})", Status = "Failed", HttpStatus = (int)res.StatusCode,
                    ResponseSummary = $"HTTP {(int)res.StatusCode}"
                });
                logger?.LogWarning("MiniInsurance returned HTTP {Status} for Deal {DealCode}", (int)res.StatusCode, d.Code);
            }
        }
        catch (Exception ex)
        {
            db.IntegrationOutboxes.Add(new IntegrationOutbox
            {
                OrgId = d.OrgId, EventNo = $"EV-{d.Code}-INS", DealId = d.Id, DealCode = d.Code,
                TargetService = "MiniInsurance", Endpoint = "/api/ext/auto-policy",
                PayloadSummary = $"BH {d.Model?.Name} ({d.BuyerName})", Status = "Failed", HttpStatus = 504,
                ResponseSummary = ex.Message
            });
            logger?.LogWarning(ex, "MiniInsurance sync failed for Deal {DealCode}", d.Code);
        }

        try
        {
            var res = await http.PostAsJsonAsync($"{StampUrl}/api/ext/vehicle-stamp", DeliveryPayload.For("MiniStamp", d)!);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<VehicleStampResult>();
                if (body?.qrId is { } qr) d.WarrantyStampCode = qr;
                db.IntegrationOutboxes.Add(new IntegrationOutbox
                {
                    OrgId = d.OrgId, EventNo = $"EV-{d.Code}-STP", DealId = d.Id, DealCode = d.Code,
                    TargetService = "MiniStamp", Endpoint = "/api/ext/vehicle-stamp",
                    PayloadSummary = $"Tem QR VIN {d.Vin}", Status = "Sent", HttpStatus = (int)res.StatusCode,
                    ResponseSummary = d.WarrantyStampCode ?? "OK", SentAt = DateTime.Now
                });
            }
            else
            {
                db.IntegrationOutboxes.Add(new IntegrationOutbox
                {
                    OrgId = d.OrgId, EventNo = $"EV-{d.Code}-STP", DealId = d.Id, DealCode = d.Code,
                    TargetService = "MiniStamp", Endpoint = "/api/ext/vehicle-stamp",
                    PayloadSummary = $"Tem QR VIN {d.Vin}", Status = "Failed", HttpStatus = (int)res.StatusCode,
                    ResponseSummary = $"HTTP {(int)res.StatusCode}"
                });
            }
        }
        catch (Exception ex)
        {
            db.IntegrationOutboxes.Add(new IntegrationOutbox
            {
                OrgId = d.OrgId, EventNo = $"EV-{d.Code}-STP", DealId = d.Id, DealCode = d.Code,
                TargetService = "MiniStamp", Endpoint = "/api/ext/vehicle-stamp",
                PayloadSummary = $"Tem QR VIN {d.Vin}", Status = "Failed", HttpStatus = 504,
                ResponseSummary = ex.Message
            });
            logger?.LogWarning(ex, "MiniStamp sync failed for Deal {DealCode}", d.Code);
        }

        try
        {
            var res = await http.PostAsJsonAsync($"{NotifyUrl}/api/send", DeliveryPayload.For("MiniNotify", d)!);
            db.IntegrationOutboxes.Add(new IntegrationOutbox
            {
                OrgId = d.OrgId, EventNo = $"EV-{d.Code}-NTF", DealId = d.Id, DealCode = d.Code,
                TargetService = "MiniNotify", Endpoint = "/api/send",
                PayloadSummary = $"SMS tới {d.BuyerPhone}", Status = res.IsSuccessStatusCode ? "Sent" : "Failed",
                HttpStatus = (int)res.StatusCode, ResponseSummary = res.IsSuccessStatusCode ? "OK" : $"HTTP {(int)res.StatusCode}",
                SentAt = res.IsSuccessStatusCode ? DateTime.Now : null
            });
        }
        catch (Exception ex)
        {
            db.IntegrationOutboxes.Add(new IntegrationOutbox
            {
                OrgId = d.OrgId, EventNo = $"EV-{d.Code}-NTF", DealId = d.Id, DealCode = d.Code,
                TargetService = "MiniNotify", Endpoint = "/api/send",
                PayloadSummary = $"SMS tới {d.BuyerPhone}", Status = "Failed", HttpStatus = 504,
                ResponseSummary = ex.Message
            });
            logger?.LogWarning(ex, "MiniNotify sync failed for Deal {DealCode}", d.Code);
        }

        try
        {
            var res = await http.PostAsJsonAsync($"{LoyaltyUrl}/api/ext/auto-earn", DeliveryPayload.For("MiniLoyalty", d)!);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<AutoEarnResult>();
                if (body?.memberCode is { } mc)
                    d.LoyaltyInfo = $"{mc} +{body.earned:N0}đ → {body.balance:N0}đ ({body.rank}){(body.enrolled ? " • hội viên mới" : "")}";
                db.IntegrationOutboxes.Add(new IntegrationOutbox
                {
                    OrgId = d.OrgId, EventNo = $"EV-{d.Code}-LOY", DealId = d.Id, DealCode = d.Code,
                    TargetService = "MiniLoyalty", Endpoint = "/api/ext/auto-earn",
                    PayloadSummary = $"Tích điểm {d.FinalPrice:N0} đ", Status = "Sent", HttpStatus = (int)res.StatusCode,
                    ResponseSummary = d.LoyaltyInfo ?? "OK", SentAt = DateTime.Now
                });
            }
            else
            {
                db.IntegrationOutboxes.Add(new IntegrationOutbox
                {
                    OrgId = d.OrgId, EventNo = $"EV-{d.Code}-LOY", DealId = d.Id, DealCode = d.Code,
                    TargetService = "MiniLoyalty", Endpoint = "/api/ext/auto-earn",
                    PayloadSummary = $"Tích điểm {d.FinalPrice:N0} đ", Status = "Failed", HttpStatus = (int)res.StatusCode,
                    ResponseSummary = $"HTTP {(int)res.StatusCode}"
                });
            }
        }
        catch (Exception ex)
        {
            db.IntegrationOutboxes.Add(new IntegrationOutbox
            {
                OrgId = d.OrgId, EventNo = $"EV-{d.Code}-LOY", DealId = d.Id, DealCode = d.Code,
                TargetService = "MiniLoyalty", Endpoint = "/api/ext/auto-earn",
                PayloadSummary = $"Tích điểm {d.FinalPrice:N0} đ", Status = "Failed", HttpStatus = 504,
                ResponseSummary = ex.Message
            });
            logger?.LogWarning(ex, "MiniLoyalty sync failed for Deal {DealCode}", d.Code);
        }

        if (!string.IsNullOrWhiteSpace(d.Vin))
        {
            var unit = await db.VehicleUnits.FirstOrDefaultAsync(u => u.OrgId == d.OrgId && u.Vin == d.Vin);
            if (unit != null) { unit.Status = "Delivered"; unit.PdiStatus = "Passed"; }
        }
        try { await db.SaveChangesAsync(); } catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("[VinaCore] Suppressed error: {0}", ex.Message); }
    }

    private sealed record AutoPolicyResult(int policyId, string code, string insurer, decimal premium);
    private sealed record VehicleStampResult(string qrId, string pin, string product, string? warrantyEnd, string? verifyUrl);
    private sealed record AutoEarnResult(string memberCode, bool enrolled, int earned, int balance, string? rank);

    // ───────────────────────── Models CRUD ─────────────────────────
    public async Task<List<VehicleModel>> ModelsAsync(bool activeOnly = false, string? q = null, string? fuelType = null)
    {
        var query = db.Models.AsNoTracking();
        if (activeOnly) query = query.Where(m => m.IsActive);
        if (!string.IsNullOrWhiteSpace(fuelType))
            query = query.Where(m => m.FuelType != null && m.FuelType == fuelType.Trim());
        var list = await query.OrderBy(m => m.Name).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(m =>
                m.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || m.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (m.Variant?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (m.Segment?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        return list;
    }

    public async Task<int> CreateModelAsync(VehicleModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Code)) m.Code = DocNo.Next(await db.Models.Where(x => x.Code.StartsWith("MD")).Select(x => x.Code).ToListAsync(), "MD", 3);
        m.Code = m.Code.Trim().ToUpperInvariant();
        if (m.TaxBasePrice <= 0) m.TaxBasePrice = m.ListPrice;
        db.Models.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    public async Task<(bool ok, string msg)> UpdateModelAsync(int id, VehicleModel input)
    {
        var m = await db.Models.FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return (false, "Không tìm thấy mẫu xe.");
        if (string.IsNullOrWhiteSpace(input.Name)) return (false, "Cần tên mẫu xe.");
        var code = string.IsNullOrWhiteSpace(input.Code) ? m.Code : input.Code.Trim().ToUpperInvariant();
        if (await db.Models.AnyAsync(x => x.Id != id && x.Code == code))
            return (false, $"Mã xe {code} đã tồn tại.");

        m.Code = code;
        m.Name = input.Name.Trim();
        m.Variant = input.Variant?.Trim();
        m.ListPrice = Math.Max(0m, input.ListPrice);
        m.TaxBasePrice = input.TaxBasePrice > 0 ? input.TaxBasePrice : m.ListPrice;
        m.CostPrice = Math.Max(0m, input.CostPrice);
        m.Color = input.Color?.Trim();
        m.ModelYear = input.ModelYear;
        m.FuelType = input.FuelType?.Trim();
        m.Seats = input.Seats;
        m.Segment = input.Segment?.Trim();
        m.WarrantyMonths = input.WarrantyMonths > 0 ? input.WarrantyMonths : 36;
        m.IsActive = input.IsActive;
        m.ImageUrl = string.IsNullOrWhiteSpace(input.ImageUrl) ? null : input.ImageUrl.Trim();
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật mẫu xe.");
    }

    public async Task<(bool ok, string msg, bool isActive)> ToggleModelAsync(int id)
    {
        var m = await db.Models.FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return (false, "Không tìm thấy mẫu xe.", false);
        m.IsActive = !m.IsActive;
        await db.SaveChangesAsync();
        return (true, m.IsActive ? "Đã mở bán lại mẫu xe." : "Đã tạm ngừng bán mẫu xe.", m.IsActive);
    }

    public async Task<(bool ok, string msg)> DeleteModelAsync(int id)
    {
        var m = await db.Models.FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return (false, "Không tìm thấy mẫu xe.");
        if (await db.Deals.AnyAsync(d => d.ModelId == id) || await db.TestDrives.AnyAsync(t => t.ModelId == id))
            return (false, "Mẫu xe đã phát sinh lịch lái thử hoặc thương vụ — vui lòng chọn Ngừng bán thay vì xóa.");

        await db.Leads.Where(l => l.ModelId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.ModelId, (int?)null));

        db.Models.Remove(m);
        await db.SaveChangesAsync();
        return (true, "Đã xóa mẫu xe.");
    }

    // ───────────────────────── Leads CRUD & Funnel ─────────────────────────
    public async Task<List<Lead>> LeadsAsync(LeadStage? stage, string? q, ShowroomFunnelStage? funnelStage = null)
    {
        var query = db.Leads.AsNoTracking().Include(l => l.Model).AsQueryable();
        if (stage.HasValue) query = query.Where(l => l.Stage == stage.Value);
        if (funnelStage.HasValue) query = query.Where(l => l.FunnelStage == funnelStage.Value);
        var list = await query.ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(l =>
                l.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || l.Phone.Contains(term, StringComparison.OrdinalIgnoreCase)
                || l.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (l.SalesPerson?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        return list.OrderByDescending(l => l.CreatedAt).ToList();
    }

    public Task<Lead?> GetLeadAsync(int id) =>
        db.Leads.Include(l => l.Model)
          .Include(l => l.TestDrives).ThenInclude(t => t.Model)
          .Include(l => l.Deals).ThenInclude(d => d.Model)
          .FirstOrDefaultAsync(l => l.Id == id);

    public async Task<int> CreateLeadAsync(Lead l)
    {
        var prefix = $"LD{DateTime.Now:yyMM}";
        l.Code = DocNo.Next(await db.Leads.Where(x => x.Code.StartsWith(prefix)).Select(x => x.Code).ToListAsync(), prefix, 4);
        l.Stage = LeadStage.New;
        l.FunnelStage = ShowroomFunnelStage.WalkIn;
        if (string.IsNullOrWhiteSpace(l.ProvinceCode) && !string.IsNullOrWhiteSpace(l.Address))
            l.ProvinceCode = TaxAndLoanService.ResolveProvince(l.Address).Code;
        db.Leads.Add(l);
        await db.SaveChangesAsync();
        return l.Id;
    }

    public async Task<(bool ok, string msg)> UpdateLeadAsync(int id, Lead input)
    {
        var l = await db.Leads.FirstOrDefaultAsync(x => x.Id == id);
        if (l == null) return (false, "Không tìm thấy khách hàng.");
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Phone))
            return (false, "Cần họ tên và số điện thoại.");

        l.Name = input.Name.Trim();
        l.Phone = input.Phone.Trim();
        l.Email = input.Email?.Trim();
        l.IdentityNo = input.IdentityNo?.Trim();
        l.Address = input.Address?.Trim();
        l.ProvinceCode = !string.IsNullOrWhiteSpace(input.ProvinceCode)
            ? input.ProvinceCode.Trim().ToUpperInvariant()
            : (!string.IsNullOrWhiteSpace(input.Address) ? TaxAndLoanService.ResolveProvince(input.Address).Code : l.ProvinceCode);
        l.Source = input.Source;
        l.ModelId = input.ModelId;
        l.SalesPerson = input.SalesPerson?.Trim();
        l.Note = input.Note?.Trim();
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật hồ sơ khách hàng.");
    }

    public async Task<(bool ok, string msg)> DeleteLeadAsync(int id)
    {
        var l = await db.Leads.Include(x => x.Deals).FirstOrDefaultAsync(x => x.Id == id);
        if (l == null) return (false, "Không tìm thấy khách hàng.");
        if (l.Deals.Any(d => d.Status is DealStatus.Deposited or DealStatus.Delivered))
            return (false, "Không thể xóa khách hàng đang có thương vụ đã đặt cọc hoặc đã giao xe.");

        db.Leads.Remove(l);
        await db.SaveChangesAsync();
        return (true, "Đã xóa khách hàng.");
    }

    public async Task AdvanceAsync(int leadId, LeadStage to)
    {
        if (!Enum.IsDefined(to)) throw new InvalidOperationException("Giai đoạn khách hàng không hợp lệ.");
        var l = await db.Leads.FirstOrDefaultAsync(x => x.Id == leadId) ?? throw new InvalidOperationException("Không tìm thấy khách hàng.");
        l.Stage = to;
        l.FunnelStage = Ui.MapLeadStageToFunnel(to);
        if (to == LeadStage.Lost) l.LostAt = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task<(bool ok, string msg, Lead? lead)> TransitionFunnelAsync(
        int leadId,
        ShowroomFunnelStage to,
        string? reason = null,
        int? dealId = null)
    {
        var l = await db.Leads
            .Include(x => x.TestDrives)
            .Include(x => x.Deals).ThenInclude(d => d.HandoverChecklist)
            .FirstOrDefaultAsync(x => x.Id == leadId);

        if (l == null) return (false, "Không tìm thấy khách hàng.", null);

        if (l.FunnelStage == to)
            return (true, $"Khách hàng đã ở giai đoạn {Ui.Funnel(to).text}.", l);

        if (!ValidFunnelTransitions.TryGetValue(l.FunnelStage, out var allowed) || !allowed.Contains(to))
            return (false, $"Không thể chuyển phễu từ '{Ui.Funnel(l.FunnelStage).text}' sang '{Ui.Funnel(to).text}'.", l);

        if (to is ShowroomFunnelStage.Lost or ShowroomFunnelStage.Cancelled)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return (false, "Cần nhập lý do bắt buộc khi đóng Mất khách / Hủy hợp đồng.", l);

            l.LostReason = reason.Trim();
            l.LostAt = DateTime.Now;
            l.FunnelStage = to;
            l.Stage = LeadStage.Lost;

            if (to == ShowroomFunnelStage.Cancelled)
            {
                var targetDeal = dealId.HasValue
                    ? l.Deals.FirstOrDefault(d => d.Id == dealId.Value)
                    : l.Deals.OrderByDescending(d => d.CreatedAt).FirstOrDefault(d => d.Status is DealStatus.Quoted or DealStatus.Deposited);
                if (targetDeal != null)
                {
                    targetDeal.Status = DealStatus.Cancelled;
                    targetDeal.FunnelStage = ShowroomFunnelStage.Cancelled;
                    targetDeal.CancelReason = reason.Trim();
                    await ReleaseUnitAsync(targetDeal);
                }
            }

            await db.SaveChangesAsync();
            return (true, $"Đã chuyển trạng thái: {Ui.Funnel(to).text}.", l);
        }

        // Mở lại từ Lost/Cancelled về WalkIn
        if (l.FunnelStage is ShowroomFunnelStage.Lost or ShowroomFunnelStage.Cancelled && to == ShowroomFunnelStage.WalkIn)
        {
            l.FunnelStage = ShowroomFunnelStage.WalkIn;
            l.Stage = LeadStage.Contacted;
            l.LostAt = null;
            l.LostReason = null;
            await db.SaveChangesAsync();
            return (true, "Đã mở lại hồ sơ khách hàng về Tiếp nhận.", l);
        }

        var deal = dealId.HasValue
            ? l.Deals.FirstOrDefault(d => d.Id == dealId.Value)
            : l.Deals.OrderByDescending(d => d.CreatedAt).FirstOrDefault(d => d.Status != DealStatus.Cancelled);

        switch (to)
        {
            case ShowroomFunnelStage.TestDriveScheduled:
                if (l.TestDrives.Count == 0)
                    return (false, "Cần đặt ít nhất 1 lịch lái thử trước khi chuyển sang Đã hẹn lái thử.", l);
                break;

            case ShowroomFunnelStage.TestDriveDone:
                if (!l.TestDrives.Any(t => t.Status == TestDriveStatus.Done))
                    return (false, "Cần hoàn thành ít nhất 1 buổi lái thử trước khi chuyển sang Đã lái thử.", l);
                break;

            case ShowroomFunnelStage.Quoted:
                if (deal == null)
                    return (false, "Cần tạo thương vụ / báo giá trước khi chuyển sang Đã báo giá.", l);
                deal.FunnelStage = ShowroomFunnelStage.Quoted;
                break;

            case ShowroomFunnelStage.DepositPaid:
                if (deal == null)
                    return (false, "Cần có thương vụ để ghi nhận đặt cọc.", l);
                if (deal.DepositAmount <= 0)
                    return (false, "Số tiền đặt cọc phải lớn hơn 0 trước khi chuyển sang Đã đặt cọc.", l);
                if (deal.Status == DealStatus.Quoted)
                {
                    deal.Status = DealStatus.Deposited;
                    deal.DepositAt ??= DateTime.Now;
                }
                deal.FunnelStage = ShowroomFunnelStage.DepositPaid;
                break;

            case ShowroomFunnelStage.BankLoanApproval:
                if (deal == null)
                    return (false, "Cần có thương vụ trả góp để chuyển sang Thẩm định vay NH.", l);
                if (deal.PaymentMethod != PayMethod.Installment || deal.LoanAmount <= 0)
                    return (false, "Chỉ chuyển sang Duyệt vay NH đối với thương vụ trả góp có số tiền vay > 0.", l);
                deal.FunnelStage = ShowroomFunnelStage.BankLoanApproval;
                deal.BankApproved = true;
                break;

            case ShowroomFunnelStage.HandoverCompleted:
                if (deal == null)
                    return (false, "Cần có thương vụ đã cọc để bàn giao xe.", l);
                if (deal.DepositAmount <= 0)
                    return (false, "Không thể hoàn tất giao xe khi chưa ghi nhận tiền đặt cọc (> 0).", l);
                if (string.IsNullOrWhiteSpace(deal.Vin))
                    return (false, "Không thể hoàn tất giao xe khi thương vụ chưa gán số VIN.", l);

                var hc = deal.HandoverChecklist ?? await db.HandoverChecklists.FirstOrDefaultAsync(h => h.DealId == deal.Id);
                if (hc == null)
                    return (false, "Chưa lập Biên bản kiểm tra giao xe (PDI 12 hạng mục) — không thể hoàn tất giao xe.", l);

                var reasons = hc.GetBlockingReasons(deal);
                if (reasons.Count > 0)
                    return (false, $"Chưa đủ điều kiện giao xe: {string.Join(" ", reasons)}", l);

                deal.Status = DealStatus.Delivered;
                deal.FunnelStage = ShowroomFunnelStage.HandoverCompleted;
                deal.DeliveredAt ??= DateTime.Now;
                break;
        }

        l.FunnelStage = to;
        l.Stage = Ui.MapFunnelToLeadStage(to);
        await db.SaveChangesAsync();

        if (to == ShowroomFunnelStage.HandoverCompleted && deal != null)
            await OnDeliveredAsync(deal);

        return (true, $"Đã chuyển phễu sang: {Ui.Funnel(to).text}.", l);
    }

    private static LeadStage Max(LeadStage a, LeadStage b) => (LeadStage)Math.Max((int)a, (int)b);
    private static ShowroomFunnelStage MaxFunnel(ShowroomFunnelStage a, ShowroomFunnelStage b) => (ShowroomFunnelStage)Math.Max((int)a, (int)b);

    private static void Bump(Lead l, LeadStage minStage)
    {
        if (l.Stage is LeadStage.Lost or LeadStage.Delivered) return;
        l.Stage = Max(l.Stage, minStage);
        var mapped = Ui.MapLeadStageToFunnel(minStage);
        if (l.FunnelStage < ShowroomFunnelStage.Lost)
            l.FunnelStage = MaxFunnel(l.FunnelStage, mapped);
    }

    // ───────────────────────── Test Drives CRUD ─────────────────────────
    public async Task<List<TestDrive>> TestDrivesAsync(TestDriveStatus? status = null, int? modelId = null, string? q = null)
    {
        var query = db.TestDrives.AsNoTracking().Include(t => t.Lead).Include(t => t.Model).AsQueryable();
        if (status.HasValue) query = query.Where(t => t.Status == status.Value);
        if (modelId.HasValue) query = query.Where(t => t.ModelId == modelId.Value);
        var list = await query.ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(t =>
                (t.Lead?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (t.Lead?.Phone.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (t.Model?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (t.Note?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        return list.OrderByDescending(t => t.ScheduledAt).ToList();
    }

    public async Task<int> BookTestDriveAsync(TestDrive td)
    {
        var l = await db.Leads.FirstOrDefaultAsync(x => x.Id == td.LeadId)
            ?? throw new KeyNotFoundException("Không tìm thấy lead.");
        var sched = td.ScheduledAt == default ? DateTime.Now.AddDays(1) : td.ScheduledAt;
        td.ScheduledAt = sched;

        var winStart = sched.AddMinutes(-15);
        var winEnd = sched.AddMinutes(15);
        var conflict = await db.TestDrives
            .Where(t => t.Status == TestDriveStatus.Scheduled && t.ScheduledAt >= winStart && t.ScheduledAt <= winEnd)
            .FirstOrDefaultAsync(t =>
                (!string.IsNullOrWhiteSpace(td.DemoVehicleCode) && t.DemoVehicleCode == td.DemoVehicleCode)
                || (string.IsNullOrWhiteSpace(td.DemoVehicleCode) && t.ModelId == td.ModelId));
        if (conflict != null)
            throw new InvalidOperationException($"Xe lái thử đã có lịch hẹn trùng khung giờ ({conflict.ScheduledAt:dd/MM/yyyy HH:mm}) — vui lòng chọn giờ hoặc xe khác.");

        db.TestDrives.Add(td);
        Bump(l, LeadStage.TestDriven);
        await db.SaveChangesAsync();
        return td.Id;
    }

    public async Task<(bool ok, string msg)> UpdateTestDriveAsync(int id, TestDrive input)
    {
        var td = await db.TestDrives.Include(x => x.Lead).FirstOrDefaultAsync(x => x.Id == id);
        if (td == null) return (false, "Không tìm thấy lịch lái thử.");
        if (!await db.Models.AnyAsync(m => m.Id == input.ModelId))
            return (false, "Mẫu xe không hợp lệ.");

        td.ModelId = input.ModelId;
        td.ScheduledAt = input.ScheduledAt == default ? td.ScheduledAt : input.ScheduledAt;
        td.Status = input.Status;
        td.DriverLicenseNo = input.DriverLicenseNo?.Trim();
        td.SalesPerson = input.SalesPerson?.Trim();
        td.OdoStart = input.OdoStart;
        td.OdoEnd = input.OdoEnd;
        td.FeedbackScore = input.FeedbackScore;
        td.Note = input.Note?.Trim();

        if (td.Status == TestDriveStatus.Done && td.Lead != null)
            Bump(td.Lead, LeadStage.TestDriven);

        await db.SaveChangesAsync();
        return (true, "Đã cập nhật lịch lái thử.");
    }

    public async Task<(bool ok, string msg)> DeleteTestDriveAsync(int id)
    {
        var td = await db.TestDrives.FirstOrDefaultAsync(x => x.Id == id);
        if (td == null) return (false, "Không tìm thấy lịch lái thử.");
        db.TestDrives.Remove(td);
        await db.SaveChangesAsync();
        return (true, "Đã xóa lịch lái thử.");
    }

    public async Task SetTestDriveStatusAsync(int id, TestDriveStatus st)
    {
        var td = await db.TestDrives.Include(x => x.Lead).FirstOrDefaultAsync(x => x.Id == id) ?? throw new InvalidOperationException("Không tìm thấy lịch lái thử.");
        if (!Enum.IsDefined(st)) throw new InvalidOperationException("Trạng thái lái thử không hợp lệ.");
        td.Status = st;
        if (st == TestDriveStatus.Done && td.Lead != null)
            Bump(td.Lead, LeadStage.TestDriven);
        await db.SaveChangesAsync();
    }

    // ───────────────────────── Deals CRUD & State Machine ─────────────────────────
    public async Task<int> CreateDealAsync(Deal d)
    {
        var l = await db.Leads.FirstOrDefaultAsync(x => x.Id == d.LeadId)
            ?? throw new KeyNotFoundException("Không tìm thấy lead.");
        var prefix = $"DL{DateTime.Now:yyMM}-";
        d.Code = DocNo.Next(await db.Deals.Where(x => x.Code.StartsWith(prefix)).Select(x => x.Code).ToListAsync(), prefix, 3);
        d.Status = DealStatus.Quoted;
        d.FunnelStage = ShowroomFunnelStage.Quoted;
        if (d.VatAmount <= 0 && d.IsPriceVatInclusive)
            d.VatAmount = TaxAndLoanService.ExtractVatFromInclusive(d.FinalPrice);
        db.Deals.Add(d);
        Bump(l, LeadStage.Quoted);
        await db.SaveChangesAsync();
        return d.Id;
    }

    public async Task<(bool ok, string msg)> UpdateDealAsync(int id, Deal input)
    {
        var d = await db.Deals.Include(x => x.Model).FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return (false, "Không tìm thấy thương vụ.");
        if (d.Status == DealStatus.Delivered)
            return (false, "Thương vụ đã giao xe — không thể sửa giá trị hợp đồng.");
        if (d.Status == DealStatus.Cancelled)
            return (false, "Thương vụ đã hủy — không thể sửa giá trị hợp đồng.");

        d.Price = input.Price > 0 ? input.Price : d.Price;
        d.Discount = Math.Clamp(input.Discount, 0m, d.Price);
        d.DepositAmount = Math.Max(0m, input.DepositAmount);
        d.IsPriceVatInclusive = input.IsPriceVatInclusive;
        d.ProvinceCode = !string.IsNullOrWhiteSpace(input.ProvinceCode) ? input.ProvinceCode.Trim().ToUpperInvariant() : d.ProvinceCode;
        d.TaxBasePrice = input.TaxBasePrice > 0 ? input.TaxBasePrice : (d.Model?.TaxBasePrice > 0 ? d.Model.TaxBasePrice : d.Price);
        d.VatAmount = input.VatAmount >= 0 ? input.VatAmount : TaxAndLoanService.ExtractVatFromInclusive(d.FinalPrice);
        d.RegistrationFee = Math.Max(0m, input.RegistrationFee);
        d.PlateFee = Math.Max(0m, input.PlateFee);
        d.InsuranceAmount = Math.Max(0m, input.InsuranceAmount);
        d.AccessoriesAmount = Math.Max(0m, input.AccessoriesAmount);
        d.PaymentMethod = input.PaymentMethod;
        d.BankName = input.BankName?.Trim();
        d.LoanAmount = input.PaymentMethod == PayMethod.Installment ? Math.Max(0m, input.LoanAmount) : 0m;
        d.LoanTermMonths = input.LoanTermMonths > 0 ? input.LoanTermMonths : d.LoanTermMonths;
        d.AnnualInterestRate = input.AnnualInterestRate > 0 ? input.AnnualInterestRate : d.AnnualInterestRate;
        d.ExpectedDelivery = input.ExpectedDelivery;
        d.Color = input.Color?.Trim();
        if (!string.IsNullOrWhiteSpace(input.SalesPerson)) d.SalesPerson = input.SalesPerson.Trim();
        if (!string.IsNullOrWhiteSpace(input.BuyerName)) d.BuyerName = input.BuyerName.Trim();
        if (!string.IsNullOrWhiteSpace(input.BuyerPhone)) d.BuyerPhone = input.BuyerPhone.Trim();
        if (!string.IsNullOrWhiteSpace(input.BuyerIdNo)) d.BuyerIdNo = input.BuyerIdNo.Trim();
        if (!string.IsNullOrWhiteSpace(input.BuyerAddress)) d.BuyerAddress = input.BuyerAddress.Trim();

        await db.SaveChangesAsync();
        return (true, "Đã cập nhật thương vụ.");
    }

    public async Task<(bool ok, string msg)> DeleteDealAsync(int id)
    {
        var d = await db.Deals.FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return (false, "Không tìm thấy thương vụ.");
        if (d.Status == DealStatus.Delivered)
            return (false, "Không thể xóa thương vụ đã giao xe.");
        if (d.Status == DealStatus.Deposited)
            return (false, "Thương vụ đã nhận cọc — hãy hủy thay vì xóa.");
        if (await db.PaymentReceipts.AnyAsync(p => p.DealId == id) || await db.LoanApplications.AnyAsync(l => l.DealId == id))
            return (false, "Thương vụ đã có phiếu thu hoặc hồ sơ vay — hãy hủy thay vì xóa.");

        await ReleaseUnitAsync(d);

        db.Deals.Remove(d);
        await db.SaveChangesAsync();
        return (true, "Đã xóa thương vụ.");
    }

    /// <summary>Trả xe đang giữ cho thương vụ về kho. Không đụng xe đã giao, xe hỏng hoặc xe của thương vụ khác.</summary>
    private async Task ReleaseUnitAsync(Deal d)
    {
        if (string.IsNullOrWhiteSpace(d.Vin)) return;
        var unit = await db.VehicleUnits.FirstOrDefaultAsync(u => u.Vin == d.Vin);
        if (unit is null || unit.Status is "Delivered" or "Damaged") return;
        if (unit.ReservedDealId.HasValue && unit.ReservedDealId != d.Id) return;
        unit.Status = "InStock"; unit.ReservedDealId = null; unit.ReservedDealCode = null;
    }

    public Task<(bool ok, string msg)> DealActionAsync(int dealId, DealStatus to)
        => DealActionAsync(dealId, to, cancelReason: null, enforceChecklistGuard: false);

    public async Task<(bool ok, string msg)> DealActionAsync(int dealId, DealStatus to, string? cancelReason, bool enforceChecklistGuard = false)
    {
        var d = await db.Deals
            .Include(x => x.Lead)
            .Include(x => x.Model)
            .Include(x => x.HandoverChecklist)
            .FirstOrDefaultAsync(x => x.Id == dealId);
        if (d == null) return (false, "Không tìm thấy thương vụ.");

        bool ok = to switch
        {
            DealStatus.Deposited => d.Status == DealStatus.Quoted,
            DealStatus.Delivered => d.Status == DealStatus.Deposited,
            DealStatus.Cancelled => d.Status is DealStatus.Quoted or DealStatus.Deposited,
            _ => false
        };
        if (!ok) return (false, "Chuyển trạng thái không hợp lệ.");

        if (to == DealStatus.Deposited && enforceChecklistGuard && d.DepositAmount <= 0)
            return (false, "Cần nhập số tiền cọc lớn hơn 0 trước khi ghi nhận đặt cọc.");

        if (to == DealStatus.Delivered && string.IsNullOrWhiteSpace(d.Vin))
            return (false, "Chưa gán xe (VIN) cho thương vụ — không thể giao.");

        if (to == DealStatus.Delivered && enforceChecklistGuard)
        {
            if (d.DepositAmount <= 0)
                return (false, "Thương vụ chưa ghi nhận tiền đặt cọc (> 0).");
            var hc = d.HandoverChecklist;
            if (hc == null)
                return (false, "Chưa có biên bản PDI / kiểm tra giao xe.");
            var blocking = hc.GetBlockingReasons(d);
            if (blocking.Count > 0)
                return (false, $"Chưa đủ điều kiện giao xe: {string.Join(" ", blocking)}");
        }

        var prevStatus = d.Status.ToString();
        d.Status = to;
        if (to == DealStatus.Deposited)
        {
            d.DepositAt = DateTime.Now;
            d.FunnelStage = d.PaymentMethod == PayMethod.Installment && d.BankApproved
                ? ShowroomFunnelStage.BankLoanApproval
                : ShowroomFunnelStage.DepositPaid;
            Bump(d.Lead, LeadStage.Deposited);
        }
        else if (to == DealStatus.Delivered)
        {
            d.DeliveredAt = DateTime.Now;
            d.FunnelStage = ShowroomFunnelStage.HandoverCompleted;
            d.Lead.Stage = LeadStage.Delivered;
            d.Lead.FunnelStage = ShowroomFunnelStage.HandoverCompleted;
        }
        else if (to == DealStatus.Cancelled)
        {
            d.FunnelStage = ShowroomFunnelStage.Cancelled;
            d.CancelReason = string.IsNullOrWhiteSpace(cancelReason) ? d.CancelReason : cancelReason.Trim();
            if (!string.IsNullOrWhiteSpace(d.CancelReason))
            {
                d.Lead.LostReason = d.CancelReason;
            }
            await ReleaseUnitAsync(d);
        }
        db.AuditLogs.Add(new AuditLog
        {
            OrgId = d.OrgId, EntityType = "Deal", EntityCode = d.Code, Action = $"DealAction:{to}",
            FromState = prevStatus, ToState = to.ToString(),
            Actor = d.SalesPerson ?? "showroom", Detail = cancelReason ?? $"Cập nhật thương vụ -> {to}"
        });

        await db.SaveChangesAsync();
        if (to == DealStatus.Delivered) await OnDeliveredAsync(d);
        return (true, to switch
        {
            DealStatus.Deposited => "Đã ghi nhận đặt cọc.",
            DealStatus.Delivered => "Đã giao xe — chốt deal!",
            _ => "Đã hủy thương vụ."
        });
    }

    public async Task<(bool ok, string msg)> AssignVehicleAsync(int dealId, string? vin, string? engineNo, string? chassisNo, string? color, string? plate)
    {
        var d = await db.Deals.FirstOrDefaultAsync(x => x.Id == dealId);
        if (d == null) return (false, "Không tìm thấy thương vụ.");
        if (d.Status is DealStatus.Cancelled) return (false, "Thương vụ đã hủy.");
        if (string.IsNullOrWhiteSpace(vin)) return (false, "Cần số VIN.");

        var normalizedVin = vin.Trim().ToUpperInvariant();
        if (await db.Deals.AnyAsync(x => x.Id != dealId && x.Status != DealStatus.Cancelled && x.Vin == normalizedVin))
            return (false, $"Số VIN {normalizedVin} đã được gán cho thương vụ khác.");
        if (d.Status == DealStatus.Delivered && !string.Equals(d.Vin, normalizedVin, StringComparison.OrdinalIgnoreCase))
            return (false, "Thương vụ đã giao xe — không thể đổi sang xe khác.");
        var newUnit = await db.VehicleUnits.FirstOrDefaultAsync(u => u.Vin == normalizedVin);
        if (newUnit != null && d.Status != DealStatus.Delivered)
        {
            if (newUnit.Status is "Delivered" or "Damaged")
                return (false, $"Xe {normalizedVin} {(newUnit.Status == "Damaged" ? "đang hỏng" : "đã giao cho khách")} — không thể gán.");
            if (newUnit.ReservedDealId.HasValue && newUnit.ReservedDealId != dealId)
                return (false, $"Xe {normalizedVin} đang giữ chỗ cho thương vụ {newUnit.ReservedDealCode}.");
        }

        var prevVin = d.Vin;
        d.Vin = normalizedVin;
        d.EngineNo = engineNo?.Trim();
        d.ChassisNo = chassisNo?.Trim();
        if (!string.IsNullOrWhiteSpace(color)) d.Color = color.Trim();
        if (!string.IsNullOrWhiteSpace(plate)) d.LicensePlate = plate.Trim().ToUpperInvariant();

        if (!string.IsNullOrWhiteSpace(prevVin) && !string.Equals(prevVin, normalizedVin, StringComparison.OrdinalIgnoreCase))
        {
            var oldUnit = await db.VehicleUnits.FirstOrDefaultAsync(u => u.Vin == prevVin);
            if (oldUnit != null && oldUnit.Status is not ("Delivered" or "Damaged")) { oldUnit.Status = "InStock"; oldUnit.ReservedDealId = null; oldUnit.ReservedDealCode = null; }
        }
        if (newUnit != null && d.Status != DealStatus.Delivered) { newUnit.Status = "Allocated"; newUnit.ReservedDealId = d.Id; newUnit.ReservedDealCode = d.Code; }

        await db.SaveChangesAsync();
        return (true, "Đã gán xe cho thương vụ.");
    }

    public async Task<List<Deal>> DealsAsync(DealStatus? status, ShowroomFunnelStage? funnelStage = null, string? q = null)
    {
        var query = db.Deals.AsNoTracking().Include(d => d.Model).Include(d => d.Lead).Include(d => d.HandoverChecklist).AsQueryable();
        if (status.HasValue) query = query.Where(d => d.Status == status.Value);
        if (funnelStage.HasValue) query = query.Where(d => d.FunnelStage == funnelStage.Value);
        var list = await query.ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(d =>
                d.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (d.BuyerName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (d.Lead?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (d.Vin?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (d.Model?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        return list.OrderByDescending(d => d.CreatedAt).ToList();
    }

    public Task<Deal?> GetDealAsync(int id) =>
        db.Deals.Include(d => d.Model).Include(d => d.Lead).Include(d => d.HandoverChecklist).FirstOrDefaultAsync(d => d.Id == id);

    // ───────────────────────── Handover & PDI Checklist ─────────────────────────
    public async Task<(HandoverChecklist checklist, Deal deal)?> GetOrCreateHandoverChecklistAsync(int dealId)
    {
        var d = await db.Deals.Include(x => x.Model).Include(x => x.Lead).Include(x => x.HandoverChecklist)
            .FirstOrDefaultAsync(x => x.Id == dealId);
        if (d == null) return null;

        if (d.HandoverChecklist == null)
        {
            var pdi = HandoverChecklist.CreateDefaultPdiItems();
            var hc = new HandoverChecklist
            {
                OrgId = d.OrgId,
                DealId = d.Id,
                VinVerified = !string.IsNullOrWhiteSpace(d.Vin),
                EngineNoVerified = !string.IsNullOrWhiteSpace(d.EngineNo),
                ChassisNoVerified = !string.IsNullOrWhiteSpace(d.ChassisNo),
                PdiItemsJson = JsonSerializer.Serialize(pdi),
                PdiPassedCount = 0,
                PdiTotalCount = pdi.Count,
                DepositCleared = d.DepositAmount > 0,
                BankDisbursementCleared = d.PaymentMethod != PayMethod.Installment || d.BankApproved,
                EinvoiceNo = d.EinvoiceNo ?? $"TT78-{d.Code}",
                EinvoiceIssued = d.Status == DealStatus.Delivered,
                EinvoiceXmlPreview = TaxAndLoanService.BuildDealEinvoiceXml(d),
                AccessoriesVerified = d.Status == DealStatus.Delivered,
                CustomerSignOffName = d.Status == DealStatus.Delivered ? (d.BuyerName ?? d.Lead?.Name) : null,
                UpdatedAt = DateTime.Now
            };
            db.HandoverChecklists.Add(hc);
            await db.SaveChangesAsync();
            d.HandoverChecklist = hc;
        }
        else if (string.IsNullOrWhiteSpace(d.HandoverChecklist.EinvoiceXmlPreview))
        {
            d.HandoverChecklist.EinvoiceXmlPreview = TaxAndLoanService.BuildDealEinvoiceXml(d, d.HandoverChecklist.EinvoiceNo);
            await db.SaveChangesAsync();
        }

        return (d.HandoverChecklist, d);
    }

    public async Task<(bool ok, string msg, HandoverChecklist? checklist, Deal? deal)> SaveHandoverChecklistAsync(
        int dealId,
        HandoverChecklistUpdateReq req)
    {
        var pair = await GetOrCreateHandoverChecklistAsync(dealId);
        if (pair == null) return (false, "Không tìm thấy thương vụ.", null, null);
        var (hc, d) = pair.Value;

        hc.VinVerified = req.VinVerified;
        hc.EngineNoVerified = req.EngineNoVerified;
        hc.ChassisNoVerified = req.ChassisNoVerified;

        var items = req.PdiItems is { Count: > 0 } ? req.PdiItems : hc.ParsePdiItems();
        hc.PdiItemsJson = JsonSerializer.Serialize(items);
        hc.PdiTotalCount = items.Count;
        hc.PdiPassedCount = items.Count(i => i.Checked);
        hc.PdiInspector = req.PdiInspector?.Trim();
        if (hc.PdiPassedCount == hc.PdiTotalCount && hc.PdiCompletedAt == null)
            hc.PdiCompletedAt = DateTime.Now;
        else if (hc.PdiPassedCount < hc.PdiTotalCount)
            hc.PdiCompletedAt = null;

        hc.DepositCleared = req.DepositCleared;
        hc.BankDisbursementCleared = req.BankDisbursementCleared;
        hc.EinvoiceNo = string.IsNullOrWhiteSpace(req.EinvoiceNo) ? (hc.EinvoiceNo ?? $"TT78-{d.Code}") : req.EinvoiceNo.Trim();
        hc.EinvoiceIssued = req.EinvoiceIssued;
        hc.EinvoiceXmlPreview = TaxAndLoanService.BuildDealEinvoiceXml(d, hc.EinvoiceNo);
        hc.AccessoriesVerified = req.AccessoriesVerified;
        hc.AccessoriesNote = req.AccessoriesNote?.Trim();
        hc.CustomerSignOffName = req.CustomerSignOffName?.Trim();
        hc.CustomerSignedAt = !string.IsNullOrWhiteSpace(hc.CustomerSignOffName) ? (hc.CustomerSignedAt ?? DateTime.Now) : null;
        hc.HandoverNotes = req.HandoverNotes?.Trim();
        hc.UpdatedAt = DateTime.Now;

        if (hc.EinvoiceIssued) d.EinvoiceNo = hc.EinvoiceNo;
        if (hc.BankDisbursementCleared && d.PaymentMethod == PayMethod.Installment) d.BankApproved = true;

        await db.SaveChangesAsync();
        return (true, "Đã lưu biên bản kiểm tra giao xe (PDI & Checklist).", hc, d);
    }

    public async Task<(bool ok, string msg, Deal? deal)> CompleteHandoverAsync(int dealId)
    {
        var pair = await GetOrCreateHandoverChecklistAsync(dealId);
        if (pair == null) return (false, "Không tìm thấy thương vụ.", null);
        var (hc, d) = pair.Value;

        if (d.Status == DealStatus.Delivered)
            return (true, "Thương vụ đã hoàn tất bàn giao trước đó.", d);
        if (d.Status == DealStatus.Quoted)
            return (false, "Thương vụ đang ở trạng thái Báo giá — cần ghi nhận Đặt cọc trước khi giao xe.", d);
        if (d.Status == DealStatus.Cancelled)
            return (false, "Thương vụ đã hủy.", d);

        var reasons = hc.GetBlockingReasons(d);
        if (reasons.Count > 0)
            return (false, $"Chưa thể bàn giao xe: {string.Join(" ", reasons)}", d);

        var (ok, msg) = await DealActionAsync(dealId, DealStatus.Delivered, null, enforceChecklistGuard: true);
        var updated = await GetDealAsync(dealId);
        return (ok, msg, updated);
    }

    public async Task<List<(Deal Deal, HandoverChecklist? Checklist)>> ListHandoverPipelineAsync()
    {
        var deals = await db.Deals.AsNoTracking()
            .Include(d => d.Model)
            .Include(d => d.Lead)
            .Include(d => d.HandoverChecklist)
            .Where(d => d.Status != DealStatus.Cancelled)
            .OrderByDescending(d => d.CreatedAt)
            .AsNoTracking()
            .ToListAsync();
        return deals.Select(d => (d, d.HandoverChecklist)).ToList();
    }

    // ───────────────────────── Dashboard & Conversion Funnel BI ─────────────────────────
    public async Task<ShowDash> DashboardAsync()
    {
        var leads = await db.Leads.AsNoTracking().ToListAsync();
        var deals = await db.Deals.AsNoTracking().ToListAsync();
        var weekAgo = DateTime.Now.AddDays(-7);
        var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

        var funnel = new List<(LeadStage, int)>();
        foreach (LeadStage s in Enum.GetValues(typeof(LeadStage)))
            funnel.Add((s, leads.Count(l => l.Stage == s)));

        var enterpriseFunnel = new List<(ShowroomFunnelStage, int)>();
        foreach (ShowroomFunnelStage s in Enum.GetValues(typeof(ShowroomFunnelStage)))
            enterpriseFunnel.Add((s, leads.Count(l => l.FunnelStage == s)));

        return new ShowDash(
            leads.Count,
            leads.Count(l => l.Stage is not (LeadStage.Delivered or LeadStage.Lost)),
            await db.TestDrives.CountAsync(t => t.ScheduledAt >= weekAgo),
            deals.Count(d => d.Status is DealStatus.Quoted or DealStatus.Deposited),
            deals.Where(d => d.Status == DealStatus.Delivered && d.DeliveredAt >= monthStart).Sum(d => d.TotalPayable),
            funnel,
            enterpriseFunnel);
    }

    public async Task<ConversionFunnelBiReport> GetConversionFunnelReportAsync(DateTime? from = null, DateTime? to = null, string? salesPerson = null)
    {
        var leadsQuery = db.Leads.Include(l => l.Model).Include(l => l.TestDrives).Include(l => l.Deals).ThenInclude(d => d.HandoverChecklist).AsNoTracking();
        var dealsQuery = db.Deals.Include(d => d.Model).Include(d => d.Lead).Include(d => d.HandoverChecklist).AsNoTracking();
        var tdsQuery = db.TestDrives.Include(t => t.Lead).AsNoTracking();

        if (from.HasValue)
        {
            leadsQuery = leadsQuery.Where(l => l.CreatedAt >= from.Value);
            dealsQuery = dealsQuery.Where(d => d.CreatedAt >= from.Value);
            tdsQuery = tdsQuery.Where(t => t.ScheduledAt >= from.Value);
        }
        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1).AddTicks(-1);
            leadsQuery = leadsQuery.Where(l => l.CreatedAt <= end);
            dealsQuery = dealsQuery.Where(d => d.CreatedAt <= end);
            tdsQuery = tdsQuery.Where(t => t.ScheduledAt <= end);
        }

        var leads = await leadsQuery.AsNoTracking().ToListAsync();
        var deals = await dealsQuery.AsNoTracking().ToListAsync();
        var tds = await tdsQuery.AsNoTracking().ToListAsync();

        if (!string.IsNullOrWhiteSpace(salesPerson))
        {
            var sp = salesPerson.Trim();
            leads = leads.Where(l => string.Equals(l.SalesPerson, sp, StringComparison.OrdinalIgnoreCase)).ToList();
            deals = deals.Where(d => string.Equals(d.SalesPerson, sp, StringComparison.OrdinalIgnoreCase)).ToList();
            tds = tds.Where(t => string.Equals(t.SalesPerson ?? t.Lead?.SalesPerson, sp, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var totalLeads = leads.Count;
        var deliveredDeals = deals.Where(d => d.Status == DealStatus.Delivered).ToList();
        var lostCount = leads.Count(l => l.FunnelStage == ShowroomFunnelStage.Lost || l.Stage == LeadStage.Lost);
        var cancelledCount = deals.Count(d => d.Status == DealStatus.Cancelled);
        var deliveredCount = Math.Max(deliveredDeals.Count, leads.Count(l => l.FunnelStage == ShowroomFunnelStage.HandoverCompleted));

        var cycleDaysList = deliveredDeals
            .Where(d => d.DeliveredAt.HasValue && d.Lead != null)
            .Select(d => Math.Max(0.5, (d.DeliveredAt!.Value - d.Lead!.CreatedAt).TotalDays))
            .ToList();
        var avgCycleDays = cycleDaysList.Count > 0 ? Math.Round((decimal)cycleDaysList.Average(), 1) : 0m;

        var activePipelineDeals = deals.Where(d => d.Status != DealStatus.Cancelled).ToList();
        var totalGrossRevenue = activePipelineDeals.Sum(d => d.FinalPrice);
        var totalListValue = activePipelineDeals.Sum(d => d.Price);
        var totalDiscount = activePipelineDeals.Sum(d => d.Discount);
        var discountLeakagePct = totalListValue > 0 ? Math.Round(totalDiscount * 100m / totalListValue, 2) : 0m;

        decimal netRevSum = 0m, marginSum = 0m;
        foreach (var d in activePipelineDeals)
        {
            var netRev = d.FinalPrice - (d.IsPriceVatInclusive ? TaxAndLoanService.ExtractVatFromInclusive(d.FinalPrice) : 0m);
            var estCost = d.Model?.CostPrice > 0 ? d.Model.CostPrice : Math.Round(d.Price / 1.10m * 0.85m, 0);
            netRevSum += netRev;
            marginSum += netRev - estCost;
        }
        var marginPct = netRevSum > 0 ? Math.Round(marginSum * 100m / netRevSum, 2) : 0m;

        // 7-stage cumulative & exact funnel metrics
        var coreStages = new[]
        {
            ShowroomFunnelStage.WalkIn,
            ShowroomFunnelStage.TestDriveScheduled,
            ShowroomFunnelStage.TestDriveDone,
            ShowroomFunnelStage.Quoted,
            ShowroomFunnelStage.DepositPaid,
            ShowroomFunnelStage.BankLoanApproval,
            ShowroomFunnelStage.HandoverCompleted
        };

        var stageMetrics = new List<FunnelStageMetric>();
        int? prevReached = null;
        foreach (var st in coreStages)
        {
            var exact = leads.Count(l => l.FunnelStage == st);
            int reached = st switch
            {
                ShowroomFunnelStage.WalkIn => totalLeads,
                ShowroomFunnelStage.TestDriveScheduled => leads.Count(l => l.FunnelStage >= ShowroomFunnelStage.TestDriveScheduled && l.FunnelStage <= ShowroomFunnelStage.HandoverCompleted || l.TestDrives.Count > 0),
                ShowroomFunnelStage.TestDriveDone => leads.Count(l => (l.FunnelStage >= ShowroomFunnelStage.TestDriveDone && l.FunnelStage <= ShowroomFunnelStage.HandoverCompleted) || l.TestDrives.Any(t => t.Status == TestDriveStatus.Done)),
                ShowroomFunnelStage.Quoted => leads.Count(l => (l.FunnelStage >= ShowroomFunnelStage.Quoted && l.FunnelStage <= ShowroomFunnelStage.HandoverCompleted) || l.Deals.Count > 0),
                ShowroomFunnelStage.DepositPaid => leads.Count(l => (l.FunnelStage >= ShowroomFunnelStage.DepositPaid && l.FunnelStage <= ShowroomFunnelStage.HandoverCompleted) || l.Deals.Any(d => d.Status is DealStatus.Deposited or DealStatus.Delivered)),
                ShowroomFunnelStage.BankLoanApproval => leads.Count(l => l.FunnelStage is ShowroomFunnelStage.BankLoanApproval or ShowroomFunnelStage.HandoverCompleted || l.Deals.Any(d => d.PaymentMethod == PayMethod.Installment && (d.BankApproved || d.Status == DealStatus.Delivered))),
                ShowroomFunnelStage.HandoverCompleted => deliveredCount,
                _ => exact
            };

            var convPrev = prevReached is > 0 ? Math.Round(reached * 100m / prevReached.Value, 1) : (totalLeads > 0 ? 100m : 0m);
            var convTop = totalLeads > 0 ? Math.Round(reached * 100m / totalLeads, 1) : 0m;
            stageMetrics.Add(new FunnelStageMetric((int)st, Ui.Funnel(st).text, exact, reached, convPrev, convTop));
            prevReached = Math.Max(reached, 1);
        }

        // Lead Source ROI
        var sourceRoi = Enum.GetValues<LeadSource>().Select(src =>
        {
            var srcLeads = leads.Where(l => l.Source == src).ToList();
            var srcLeadIds = srcLeads.Select(l => l.Id).ToHashSet();
            var srcDeals = deals.Where(d => srcLeadIds.Contains(d.LeadId) && d.Status != DealStatus.Cancelled).ToList();
            var srcDelivered = srcDeals.Where(d => d.Status == DealStatus.Delivered).ToList();
            var srcTds = tds.Count(t => srcLeadIds.Contains(t.LeadId));
            var rev = srcDeals.Sum(d => d.FinalPrice);
            var disc = srcDeals.Sum(d => d.Discount);
            var conv = srcLeads.Count > 0 ? Math.Round(srcDelivered.Count * 100m / srcLeads.Count, 1) : 0m;
            var avgVal = srcDeals.Count > 0 ? Math.Round(rev / srcDeals.Count, 0) : 0m;
            return new LeadSourceRoiMetric((int)src, Ui.Source(src), srcLeads.Count, srcTds, srcDeals.Count, srcDelivered.Count, conv, rev, disc, avgVal);
        }).OrderByDescending(x => x.TotalRevenue).ThenByDescending(x => x.LeadsCount).ToList();

        // Revenue & Discount Leakage by Model
        var modelMetrics = deals
            .Where(d => d.Status != DealStatus.Cancelled && d.Model != null)
            .GroupBy(d => d.Model!)
            .Select(g =>
            {
                var listVal = g.Sum(d => d.Price);
                var disc = g.Sum(d => d.Discount);
                var netRev = g.Sum(d => d.FinalPrice - (d.IsPriceVatInclusive ? TaxAndLoanService.ExtractVatFromInclusive(d.FinalPrice) : 0m));
                var estCost = g.Sum(d => d.Model!.CostPrice > 0 ? d.Model.CostPrice : Math.Round(d.Price / 1.10m * 0.85m, 0));
                return new ModelRevenueMetric(
                    g.Key.Id,
                    g.Key.Code,
                    g.Key.Name,
                    g.Count(d => d.Status == DealStatus.Quoted),
                    g.Count(d => d.Status == DealStatus.Deposited),
                    g.Count(d => d.Status == DealStatus.Delivered),
                    listVal,
                    disc,
                    listVal > 0 ? Math.Round(disc * 100m / listVal, 2) : 0m,
                    netRev,
                    netRev - estCost);
            })
            .OrderByDescending(m => m.NetRevenue)
            .ToList();

        // Delivery Pipeline Status
        var deliveryPipeline = deals
            .Where(d => d.Status != DealStatus.Cancelled)
            .OrderBy(d => d.Status)
            .ThenByDescending(d => d.CreatedAt)
            .Select(d =>
            {
                var hc = d.HandoverChecklist;
                var blocking = hc != null ? hc.GetBlockingReasons(d) : ["Chưa khởi tạo checklist bàn giao PDI"];
                return new DeliveryPipelineItem(
                    d.Id,
                    d.Code,
                    d.BuyerName ?? d.Lead?.Name ?? "—",
                    d.Model?.Name ?? "—",
                    d.Vin,
                    Ui.Deal(d.Status).text,
                    Ui.Funnel(d.FunnelStage).text,
                    hc?.PdiPassedCount ?? 0,
                    hc?.PdiTotalCount ?? 12,
                    d.Status == DealStatus.Delivered || blocking.Count == 0,
                    d.Status == DealStatus.Delivered ? [] : blocking,
                    Math.Max(0, (int)(DateTime.Now - d.CreatedAt).TotalDays));
            }).ToList();

        return new ConversionFunnelBiReport(
            DateTime.Now,
            totalLeads,
            leads.Count(l => l.Stage is not (LeadStage.Delivered or LeadStage.Lost)),
            deliveredCount,
            lostCount,
            cancelledCount,
            totalLeads > 0 ? Math.Round(deliveredCount * 100m / totalLeads, 1) : 0m,
            avgCycleDays,
            totalGrossRevenue,
            totalDiscount,
            discountLeakagePct,
            marginSum,
            marginPct,
            stageMetrics,
            sourceRoi,
            modelMetrics,
            deliveryPipeline);
    }
}

/// <summary>Nội dung gửi sang app khác khi giao xe. Lượt gửi đầu và lượt gửi lại dùng chung để không lệch nhau.</summary>
public static class DeliveryPayload
{
    public static object? For(string service, Deal d) => service switch
    {
        "MiniInsurance" => new { plate = d.LicensePlate ?? d.Vin ?? d.Code, vehicleModel = d.Model?.Name, customerName = d.BuyerName, customerPhone = d.BuyerPhone, sumInsured = d.Price },
        "MiniStamp" => new { vehicleModel = d.Model?.Name, vin = d.Vin, plate = d.LicensePlate, buyerPhone = d.BuyerPhone },
        "MiniNotify" => new
        {
            channel = "Sms",
            to = d.BuyerPhone ?? "",
            subject = "",
            body = $"Chuc mung {d.BuyerName} da nhan xe {d.Model?.Name} (HD {d.Code}). BH TNDS: {d.InsurancePolicyCode ?? "dang lap"}."
        },
        "MiniLoyalty" => new { phone = d.BuyerPhone, name = d.BuyerName, amount = d.FinalPrice, refNo = d.Code },
        _ => null
    };
}
