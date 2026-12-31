using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;
using MiniShowroom.Services;

namespace MiniShowroom.Controllers;

[Authorize]
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public class ApiV1Controller(IShowroomService svc, ICache cache, ITenantContext tenant, AppDbContext db) : ControllerBase
{
    private Task InvalidateDashCacheAsync() => cache.RemoveByPrefixAsync($"show:dash:{tenant.OrgId}");

    private static PagedResult<T> Paginate<T>(IReadOnlyList<T> all, int page, int pageSize)
    {
        var size = Math.Clamp(pageSize, 1, 100);
        var total = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        var safePage = Math.Clamp(page, 1, totalPages);
        var items = all.Skip((safePage - 1) * size).Take(size).ToList();
        return new PagedResult<T>(items, total, safePage, size, totalPages);
    }

    // ───────────────────────── Orgs / Tenant Switcher ─────────────────────────
    [HttpGet("orgs")]
    public async Task<IActionResult> Orgs()
    {
        var orgs = await db.Orgs.AsNoTracking().IgnoreQueryFilters().OrderBy(o => o.CreatedAt).ToListAsync();
        var cur = orgs.FirstOrDefault(o => o.Id == tenant.OrgId) ?? orgs.FirstOrDefault();
        // Khóa API chỉ trả cho quản trị viên và chỉ của showroom đang chọn.
        var curKey = TenantContext.IsAdmin(User) ? cur?.ApiKey : null;
        return Ok(new
        {
            currentOrgId = tenant.OrgId,
            currentOrgName = cur?.Name ?? "Demo Showroom",
            currentApiKey = curKey,
            items = orgs.Select(o => new OrgDto(o.Id, o.Name, o.Id == cur?.Id ? curKey : null, o.CreatedAt, o.Id == tenant.OrgId, o.TaxCode, o.LegalName, o.Address, o.Network, o.LogoUrl)).ToList()
        });
    }

    [HttpPut("orgs/{id:guid}")]
    public async Task<IActionResult> UpdateOrg(Guid id, [FromBody] UpdateOrgReq r)
    {
        if (string.IsNullOrWhiteSpace(r.Name)) return BadRequest(new { error = "Cần tên showroom / tổ chức." });
        var org = await db.Orgs.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == id);
        if (org == null) return NotFound(new { error = "Không tìm thấy tổ chức/showroom." });
        // Chỉ cho phép sửa tổ chức đang kích hoạt (đã xác thực khóa thuê bao) để tránh sửa chéo tenant.
        if (org.Id != tenant.OrgId) return StatusCode(403, new { error = "Hãy chuyển sang showroom này trước khi chỉnh sửa." });
        org.Name = r.Name.Trim();
        org.TaxCode = r.TaxCode?.Trim(); org.LegalName = r.LegalName?.Trim();
        org.Address = r.Address?.Trim(); org.Network = r.Network?.Trim(); org.LogoUrl = r.LogoUrl?.Trim();
        await db.SaveChangesAsync();
        Response.Cookies.Append("org_name", org.Name, new CookieOptions { IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(30), SameSite = SameSiteMode.Lax });
        return Ok(new { ok = true, orgId = org.Id, name = org.Name });
    }

    [HttpPost("orgs/switch")]
    public async Task<IActionResult> SwitchOrg([FromBody] SwitchOrgReq r)
    {
        // Chọn theo mã tổ chức cần quyền quản trị; người giữ khóa API thì chỉ vào được tổ chức của khóa đó.
        if (r.OrgId is null && string.IsNullOrWhiteSpace(r.ApiKey))
            return BadRequest(new { error = "Cần chọn tổ chức." });
        if (r.OrgId is not null && !TenantContext.IsAdmin(User))
            return StatusCode(403, new { error = "Chỉ quản trị viên được chuyển tổ chức." });
        var key = r.ApiKey?.Trim();
        var org = await db.Orgs.IgnoreQueryFilters().FirstOrDefaultAsync(o => r.OrgId != null ? o.Id == r.OrgId : o.ApiKey == key);
        if (org == null) return NotFound(new { error = "Không tìm thấy tổ chức/showroom." });

        var opt = new CookieOptions { IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(30), SameSite = SameSiteMode.Lax };
        // HttpOnly: cookie này mang khóa API nên script trong trang không được đọc.
        Response.Cookies.Append(TenantContext.CookieName, org.ApiKey, new CookieOptions { IsEssential = true, HttpOnly = true, Expires = opt.Expires, SameSite = opt.SameSite });
        Response.Cookies.Append("org_name", org.Name, opt);
        return Ok(new { ok = true, orgId = org.Id, name = org.Name });
    }

    [HttpPost("orgs/reset")]
    public IActionResult ResetOrg()
    {
        Response.Cookies.Delete(TenantContext.CookieName);
        Response.Cookies.Delete("org_name");
        return Ok(new { ok = true, orgId = TenantContext.DefaultOrgId, name = "Demo Showroom" });
    }

    // ───────────────────────── Dashboard ─────────────────────────
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var key = $"show:dash:{tenant.OrgId}";
        var cached = await cache.GetAsync<DashboardDto>(key);
        if (cached != null) { Response.Headers["X-Cache"] = "HIT"; return Ok(cached); }

        var d = await svc.DashboardAsync();
        var dto = new DashboardDto(
            d.Leads, d.Active, d.TestDrivesWeek, d.DealsOpen, d.RevenueMonth,
            d.Funnel.Select(f => new FunnelDto((int)f.Stage, Ui.Stage(f.Stage).text, f.Count)).ToList(),
            d.EnterpriseFunnel.Select(f => new FunnelDto((int)f.Stage, Ui.Funnel(f.Stage).text, f.Count)).ToList());
        await cache.SetAsync(key, dto, TimeSpan.FromSeconds(30));
        Response.Headers["X-Cache"] = "MISS";
        return Ok(dto);
    }

    // ───────────────────────── Models CRUD ─────────────────────────
    [HttpGet("models")]
    public async Task<IActionResult> Models(
        [FromQuery] bool activeOnly = false,
        [FromQuery] string? q = null,
        [FromQuery] string? fuelType = null,
        [FromQuery] int? page = null,
        [FromQuery] int pageSize = 15)
    {
        var all = (await svc.ModelsAsync(activeOnly, q, fuelType)).Select(ToModelDto).ToList();
        return page.HasValue ? Ok(Paginate(all, page.Value, pageSize)) : Ok(all);
    }

    [HttpPost("models")]
    public async Task<IActionResult> CreateModel([FromBody] ModelReq r)
    {
        if (string.IsNullOrWhiteSpace(r.Name)) return BadRequest(new { error = "Cần tên mẫu xe." });
        var id = await svc.CreateModelAsync(new VehicleModel
        {
            Name = r.Name.Trim(),
            Code = r.Code ?? "",
            Variant = r.Variant,
            ListPrice = r.ListPrice,
            TaxBasePrice = r.TaxBasePrice ?? 0m,
            CostPrice = r.CostPrice ?? 0m,
            Color = r.Color,
            ModelYear = r.ModelYear,
            FuelType = r.FuelType,
            Seats = r.Seats,
            Segment = r.Segment,
            WarrantyMonths = r.WarrantyMonths ?? 36,
            IsActive = r.IsActive ?? true,
            ImageUrl = r.ImageUrl
        });
        return Ok(new { id });
    }

    [HttpPut("models/{id:int}")]
    public async Task<IActionResult> UpdateModel(int id, [FromBody] ModelReq r)
    {
        var (ok, msg) = await svc.UpdateModelAsync(id, new VehicleModel
        {
            Code = r.Code ?? "",
            Name = r.Name,
            Variant = r.Variant,
            ListPrice = r.ListPrice,
            TaxBasePrice = r.TaxBasePrice ?? 0m,
            CostPrice = r.CostPrice ?? 0m,
            Color = r.Color,
            ModelYear = r.ModelYear,
            FuelType = r.FuelType,
            Seats = r.Seats,
            Segment = r.Segment,
            WarrantyMonths = r.WarrantyMonths ?? 36,
            IsActive = r.IsActive ?? true,
            ImageUrl = r.ImageUrl
        });
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpPatch("models/{id:int}/toggle")]
    public async Task<IActionResult> ToggleModel(int id)
    {
        var (ok, msg, isActive) = await svc.ToggleModelAsync(id);
        return ok ? Ok(new { ok, msg, isActive }) : NotFound(new { ok, error = msg });
    }

    [HttpDelete("models/{id:int}")]
    public async Task<IActionResult> DeleteModel(int id)
    {
        var (ok, msg) = await svc.DeleteModelAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    // ───────────────────────── Leads CRUD & Funnel ─────────────────────────
    [HttpGet("leads")]
    public async Task<IActionResult> Leads(
        [FromQuery] LeadStage? stage,
        [FromQuery] ShowroomFunnelStage? funnelStage,
        [FromQuery] string? q,
        [FromQuery] int? page = null,
        [FromQuery] int pageSize = 15)
    {
        var all = (await svc.LeadsAsync(stage, q, funnelStage)).Select(ToLeadDto).ToList();
        return page.HasValue ? Ok(Paginate(all, page.Value, pageSize)) : Ok(all);
    }

    [HttpGet("leads/{id:int}")]
    public async Task<IActionResult> Lead(int id)
    {
        var l = await svc.GetLeadAsync(id);
        if (l == null) return NotFound(new { error = "Không tìm thấy lead." });
        return Ok(new LeadDetailDto(
            ToLeadDto(l),
            l.TestDrives.OrderByDescending(t => t.ScheduledAt).Select(ToTestDriveDto).ToList(),
            l.Deals.OrderByDescending(d => d.CreatedAt).Select(ToDealDto).ToList()));
    }

    [HttpPost("leads")]
    public async Task<IActionResult> CreateLead([FromBody] LeadReq r)
    {
        if (string.IsNullOrWhiteSpace(r.Name) || string.IsNullOrWhiteSpace(r.Phone))
            return BadRequest(new { error = "Cần tên và SĐT." });
        var id = await svc.CreateLeadAsync(new Lead
        {
            Name = r.Name.Trim(),
            Phone = r.Phone.Trim(),
            Email = r.Email,
            IdentityNo = r.IdentityNo,
            Address = r.Address,
            ProvinceCode = r.ProvinceCode,
            Source = (LeadSource)r.Source,
            ModelId = r.ModelId,
            SalesPerson = r.SalesPerson,
            Note = r.Note
        });
        await InvalidateDashCacheAsync();
        return Ok(new { id });
    }

    [HttpPut("leads/{id:int}")]
    public async Task<IActionResult> UpdateLead(int id, [FromBody] LeadReq r)
    {
        var (ok, msg) = await svc.UpdateLeadAsync(id, new Lead
        {
            Name = r.Name,
            Phone = r.Phone,
            Email = r.Email,
            IdentityNo = r.IdentityNo,
            Address = r.Address,
            ProvinceCode = r.ProvinceCode,
            Source = (LeadSource)r.Source,
            ModelId = r.ModelId,
            SalesPerson = r.SalesPerson,
            Note = r.Note
        });
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpDelete("leads/{id:int}")]
    public async Task<IActionResult> DeleteLead(int id)
    {
        var (ok, msg) = await svc.DeleteLeadAsync(id);
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpPost("leads/{id:int}/advance")]
    public async Task<IActionResult> Advance(int id, [FromBody] AdvanceReq r)
    {
        var to = (LeadStage)r.To;
        try { await svc.AdvanceAsync(id, to); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        await InvalidateDashCacheAsync();
        return Ok(new { ok = true, stage = r.To, stageText = Ui.Stage(to).text });
    }

    [HttpPost("leads/{id:int}/funnel")]
    public async Task<IActionResult> TransitionFunnel(int id, [FromBody] FunnelTransitionReq r)
    {
        var to = (ShowroomFunnelStage)r.To;
        var (ok, msg, lead) = await svc.TransitionFunnelAsync(id, to, r.Reason, r.DealId);
        if (!ok) return BadRequest(new { ok, error = msg });
        await InvalidateDashCacheAsync();
        return Ok(new
        {
            ok,
            msg,
            funnelStage = (int)lead!.FunnelStage,
            funnelText = Ui.Funnel(lead.FunnelStage).text,
            stage = (int)lead.Stage,
            stageText = Ui.Stage(lead.Stage).text
        });
    }

    // ───────────────────────── Test Drives CRUD ─────────────────────────
    [HttpGet("testdrives")]
    public async Task<IActionResult> TestDrives(
        [FromQuery] TestDriveStatus? status = null,
        [FromQuery] int? modelId = null,
        [FromQuery] string? q = null,
        [FromQuery] int? page = null,
        [FromQuery] int pageSize = 15)
    {
        var all = (await svc.TestDrivesAsync(status, modelId, q)).Select(ToTestDriveDto).ToList();
        return page.HasValue ? Ok(Paginate(all, page.Value, pageSize)) : Ok(all);
    }

    [HttpPost("testdrives")]
    public async Task<IActionResult> BookTestDrive([FromBody] TestDriveReq r)
    {
        try
        {
            var id = await svc.BookTestDriveAsync(new TestDrive
            {
                LeadId = r.LeadId,
                ModelId = r.ModelId,
                ScheduledAt = r.ScheduledAt == default ? DateTime.Now.AddDays(1) : r.ScheduledAt,
                DriverLicenseNo = r.DriverLicenseNo,
                DemoVehicleCode = r.DemoVehicleCode,
                SalesPerson = r.SalesPerson,
                Note = r.Note
            });
            await InvalidateDashCacheAsync();
            return Ok(new { id });
        }
        catch (KeyNotFoundException) { return BadRequest(new { error = "Lead không hợp lệ." }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPut("testdrives/{id:int}")]
    public async Task<IActionResult> UpdateTestDrive(int id, [FromBody] TestDriveUpdateReq r)
    {
        var (ok, msg) = await svc.UpdateTestDriveAsync(id, new TestDrive
        {
            ModelId = r.ModelId,
            ScheduledAt = r.ScheduledAt,
            Status = (TestDriveStatus)r.Status,
            DriverLicenseNo = r.DriverLicenseNo,
            SalesPerson = r.SalesPerson,
            OdoStart = r.OdoStart,
            OdoEnd = r.OdoEnd,
            FeedbackScore = r.FeedbackScore,
            Note = r.Note
        });
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpDelete("testdrives/{id:int}")]
    public async Task<IActionResult> DeleteTestDrive(int id)
    {
        var (ok, msg) = await svc.DeleteTestDriveAsync(id);
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpPost("testdrives/{id:int}/status")]
    public async Task<IActionResult> SetTdStatus(int id, [FromBody] TdStatusReq r)
    {
        try { await svc.SetTestDriveStatusAsync(id, (TestDriveStatus)r.Status); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        await InvalidateDashCacheAsync();
        return Ok(new { ok = true });
    }

    // ───────────────────────── Deals CRUD ─────────────────────────
    [HttpGet("deals")]
    public async Task<IActionResult> Deals(
        [FromQuery] DealStatus? status,
        [FromQuery] ShowroomFunnelStage? funnelStage = null,
        [FromQuery] string? q = null,
        [FromQuery] int? page = null,
        [FromQuery] int pageSize = 15)
    {
        var all = (await svc.DealsAsync(status, funnelStage, q)).Select(ToDealDto).ToList();
        return page.HasValue ? Ok(Paginate(all, page.Value, pageSize)) : Ok(all);
    }

    [HttpGet("deals/{id:int}")]
    public async Task<IActionResult> Deal(int id)
    {
        var d = await svc.GetDealAsync(id);
        return d == null ? NotFound(new { error = "Không tìm thấy thương vụ." }) : Ok(ToDealDto(d));
    }

    [HttpPost("deals")]
    public async Task<IActionResult> CreateDeal([FromBody] DealReq r)
    {
        var m = (await svc.ModelsAsync()).FirstOrDefault(x => x.Id == r.ModelId);
        if (m == null) return BadRequest(new { error = "Mẫu xe không hợp lệ." });
        var lead = await svc.GetLeadAsync(r.LeadId);
        if (lead == null) return BadRequest(new { error = "Lead không hợp lệ." });

        var price = r.Price > 0 ? r.Price : m.ListPrice;
        var province = !string.IsNullOrWhiteSpace(r.ProvinceCode) ? r.ProvinceCode : (lead.ProvinceCode ?? lead.Address);
        var rolling = TaxAndLoanService.CalculateRollingCost(
            price, r.Discount, r.AccessoriesAmount, province, m.FuelType, m.Segment, m.Seats ?? 5, m.TaxBasePrice);

        var isVatIncl = r.IsPriceVatInclusive ?? true;
        var vat = r.VatAmount ?? rolling.ExtractedVat;
        var reg = r.RegistrationFee ?? rolling.RegistrationFee;
        var plate = r.PlateFee ?? rolling.PlateFee;
        var ins = r.InsuranceAmount ?? (rolling.PhysicalInsuranceFee + rolling.TndsFee + rolling.InspectionFee + rolling.RoadFee);

        var id = await svc.CreateDealAsync(new Deal
        {
            LeadId = r.LeadId,
            ModelId = r.ModelId,
            Price = price,
            Discount = Math.Clamp(r.Discount, 0m, price),
            DepositAmount = Math.Max(0m, r.DepositAmount),
            IsPriceVatInclusive = isVatIncl,
            ProvinceCode = rolling.ProvinceCode,
            TaxBasePrice = rolling.TaxBasePrice,
            VatAmount = vat,
            RegistrationFee = reg,
            PlateFee = plate,
            InsuranceAmount = ins,
            AccessoriesAmount = Math.Max(0m, r.AccessoriesAmount),
            PaymentMethod = (PayMethod)r.PaymentMethod,
            BankName = r.BankName,
            LoanAmount = (PayMethod)r.PaymentMethod == PayMethod.Installment ? r.LoanAmount : 0m,
            LoanTermMonths = r.LoanTermMonths ?? 60,
            AnnualInterestRate = r.AnnualInterestRate ?? 7.9m,
            ExpectedDelivery = r.ExpectedDelivery,
            Color = r.Color ?? m.Color,
            SalesPerson = r.SalesPerson ?? lead.SalesPerson,
            BuyerName = lead.Name,
            BuyerIdNo = lead.IdentityNo,
            BuyerPhone = lead.Phone,
            BuyerAddress = lead.Address
        });
        await InvalidateDashCacheAsync();
        return Ok(new { id });
    }

    [HttpPut("deals/{id:int}")]
    public async Task<IActionResult> UpdateDeal(int id, [FromBody] DealUpdateReq r)
    {
        var cur = await svc.GetDealAsync(id);
        if (cur == null) return NotFound(new { error = "Không tìm thấy thương vụ." });

        var price = r.Price > 0 ? r.Price : cur.Price;
        var province = !string.IsNullOrWhiteSpace(r.ProvinceCode) ? r.ProvinceCode : cur.ProvinceCode;
        var rolling = TaxAndLoanService.CalculateRollingCost(
            price, r.Discount, r.AccessoriesAmount, province, cur.Model?.FuelType, cur.Model?.Segment, cur.Model?.Seats ?? 5, cur.Model?.TaxBasePrice ?? 0m);

        var (ok, msg) = await svc.UpdateDealAsync(id, new Deal
        {
            Price = price,
            Discount = r.Discount,
            DepositAmount = r.DepositAmount,
            IsPriceVatInclusive = r.IsPriceVatInclusive ?? cur.IsPriceVatInclusive,
            ProvinceCode = rolling.ProvinceCode,
            TaxBasePrice = rolling.TaxBasePrice,
            VatAmount = r.VatAmount ?? rolling.ExtractedVat,
            RegistrationFee = r.RegistrationFee ?? rolling.RegistrationFee,
            PlateFee = r.PlateFee ?? rolling.PlateFee,
            InsuranceAmount = r.InsuranceAmount ?? cur.InsuranceAmount,
            AccessoriesAmount = r.AccessoriesAmount,
            PaymentMethod = (PayMethod)r.PaymentMethod,
            BankName = r.BankName,
            LoanAmount = r.LoanAmount,
            LoanTermMonths = r.LoanTermMonths ?? cur.LoanTermMonths,
            AnnualInterestRate = r.AnnualInterestRate ?? cur.AnnualInterestRate,
            ExpectedDelivery = r.ExpectedDelivery,
            Color = r.Color,
            SalesPerson = r.SalesPerson,
            BuyerName = r.BuyerName,
            BuyerPhone = r.BuyerPhone,
            BuyerIdNo = r.BuyerIdNo,
            BuyerAddress = r.BuyerAddress
        });
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpDelete("deals/{id:int}")]
    public async Task<IActionResult> DeleteDeal(int id)
    {
        var (ok, msg) = await svc.DeleteDealAsync(id);
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpPost("deals/{id:int}/action")]
    public async Task<IActionResult> DealAction(int id, [FromBody] DealActionReq r)
    {
        var (ok, msg) = await svc.DealActionAsync(id, (DealStatus)r.To, r.CancelReason, enforceChecklistGuard: true);
        if (ok) await InvalidateDashCacheAsync();
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpPost("deals/{id:int}/assign-vehicle")]
    public async Task<IActionResult> AssignVehicle(int id, [FromBody] AssignVehicleReq r)
    {
        var (ok, msg) = await svc.AssignVehicleAsync(id, r.Vin, r.EngineNo, r.ChassisNo, r.Color, r.LicensePlate);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    // ───────────────────────── Calculator & Tax Engine ─────────────────────────
    [HttpGet("calculator/presets")]
    public async Task<IActionResult> CalculatorPresets()
    {
        var models = (await svc.ModelsAsync(activeOnly: true)).Select(ToModelDto).ToList();
        return Ok(new
        {
            provinces = TaxAndLoanService.Provinces,
            banks = TaxAndLoanService.Banks,
            models
        });
    }

    [HttpPost("calculator/simulate")]
    public async Task<IActionResult> SimulateLoan([FromBody] LoanSimulationRequest req, [FromQuery] bool strictInput = false)
    {
        if (strictInput) return await SimulateStrictAdvisorAsync(req.StrictInputs);
        VehicleModel? model = null;
        if (req.ModelId.HasValue)
            model = (await svc.ModelsAsync()).FirstOrDefault(m => m.Id == req.ModelId.Value);

        if (model == null && req.ListPrice <= 0)
            return BadRequest(new { error = "Cần chọn mẫu xe hoặc nhập giá xe > 0." });

        var result = TaxAndLoanService.SimulateLoan(req, model);
        return Ok(result);
    }

    // ───────────────────────── Handover & PDI Checklist ─────────────────────────
    // Opt-in only; legacy action above retains original payload/default behavior.
    private async Task<IActionResult> SimulateStrictAdvisorAsync(StrictCalculatorInputs? input)
    {
        Response.Headers.CacheControl = "private, no-store";
        var denied = new { error = "Cần thông tin mô phỏng đầy đủ, hợp lệ theo danh mục hiện tại." };
        if (input is null) return BadRequest(denied);
        // Numeric precision guard, not a financing limit.
        static bool Money(decimal? v) => v.HasValue && v.Value >= 0m && v.Value <= 9000000000000m && decimal.Truncate(v.Value) == v.Value;
        static bool Explicit(string? v) => !string.IsNullOrWhiteSpace(v) && v == v.Trim();
        if (!Money(input.ListPrice) || input.ListPrice!.Value <= 0 || !Money(input.Discount) || input.Discount > input.ListPrice ||
            !Money(input.AccessoriesAmount) || !Explicit(input.ProvinceCode) || !Explicit(input.BankCode) ||
            !Explicit(input.FuelType) || !Explicit(input.Segment) || input.Seats is not (>=1 and <=100) ||
            !input.IsCorporate.HasValue || !input.IncludePhysicalInsurance.HasValue ||
            !input.AnnualInterestRate.HasValue || input.AnnualInterestRate is < 0 or > 35 ||
            !input.TermMonths.HasValue || !new[] { 12,24,36,48,60,72,84,96 }.Contains(input.TermMonths.Value) ||
            !TaxAndLoanService.Provinces.Any(x => x.Code == input.ProvinceCode) || !TaxAndLoanService.Banks.Any(x => x.Code == input.BankCode) ||
            !input.DownPaymentPercent.HasValue || !Money(input.DownPaymentAmount)) return BadRequest(denied);
        if (input.DownPaymentMode == "percent")
        {
            if (input.DownPaymentPercent is < 0 or > 100 || input.DownPaymentAmount != 0) return BadRequest(denied);
        }
        else if (input.DownPaymentMode == "vnd")
        {
            if (input.DownPaymentPercent != 0 || input.DownPaymentAmount > input.ListPrice - input.Discount) return BadRequest(denied);
        }
        else return BadRequest(denied);
        VehicleModel? model = null;
        if (input.Mode == "model")
        {
            if (input.ModelId is not > 0) return BadRequest(denied);
            model = await db.Models.AsNoTracking().SingleOrDefaultAsync(m => m.OrgId == tenant.OrgId && m.Id == input.ModelId.Value && m.IsActive);
            if (model is null || model.FuelType != input.FuelType || model.Segment != input.Segment || model.Seats != input.Seats) return BadRequest(denied);
        }
        else if (input.Mode == "custom")
        {
            if (input.ModelId is not null || !new[] { "Xăng","Dầu","Hybrid","Điện" }.Contains(input.FuelType) ||
                !new[] { "Passenger","Pickup","Van" }.Contains(input.Segment)) return BadRequest(denied);
        }
        else return BadRequest(denied);
        var canonical = new LoanSimulationRequest
        {
            ModelId = model?.Id, ListPrice = input.ListPrice.Value, Discount = input.Discount!.Value, AccessoriesAmount = input.AccessoriesAmount!.Value,
            ProvinceCode = input.ProvinceCode!, FuelType = input.FuelType, Segment = input.Segment, Seats = input.Seats!.Value,
            IsCorporate = input.IsCorporate.Value, IncludePhysicalInsurance = input.IncludePhysicalInsurance.Value,
            DownPaymentMode = input.DownPaymentMode!, DownPaymentPercent = input.DownPaymentPercent.Value, DownPaymentAmount = input.DownPaymentAmount!.Value,
            BankCode = input.BankCode!, AnnualInterestRate = input.AnnualInterestRate, TermMonths = input.TermMonths.Value
        };
        // Echo exactly the accepted advisor inputs. No internal model cost/Org/credentials are returned.
        var accepted = new { mode = input.Mode, canonical.ModelId, canonical.ListPrice, canonical.Discount, canonical.AccessoriesAmount,
            canonical.ProvinceCode, canonical.FuelType, canonical.Segment, canonical.Seats, canonical.IsCorporate, canonical.IncludePhysicalInsurance,
            canonical.DownPaymentMode, canonical.DownPaymentPercent, canonical.DownPaymentAmount, canonical.BankCode, canonical.AnnualInterestRate, canonical.TermMonths };
        return Ok(new { input = accepted, result = TaxAndLoanService.SimulateLoan(canonical, model) });
    }
    [HttpGet("handovers")]
    public async Task<IActionResult> ListHandovers()
    {
        var items = await svc.ListHandoverPipelineAsync();
        return Ok(items.Select(pair =>
        {
            var d = pair.Deal;
            var hc = pair.Checklist;
            var blocking = hc != null ? hc.GetBlockingReasons(d) : ["Chưa khởi tạo checklist bàn giao"];
            return new
            {
                dealId = d.Id,
                dealCode = d.Code,
                customerName = d.BuyerName ?? d.Lead?.Name ?? "—",
                customerPhone = d.BuyerPhone ?? d.Lead?.Phone ?? "—",
                modelName = d.Model?.Name ?? "—",
                vin = d.Vin,
                status = (int)d.Status,
                statusText = Ui.Deal(d.Status).text,
                funnelStage = (int)d.FunnelStage,
                funnelText = Ui.Funnel(d.FunnelStage).text,
                pdiPassedCount = hc?.PdiPassedCount ?? 0,
                pdiTotalCount = hc?.PdiTotalCount ?? 12,
                isReady = d.Status == DealStatus.Delivered || blocking.Count == 0,
                blockingReasons = d.Status == DealStatus.Delivered ? Array.Empty<string>() : blocking.ToArray(),
                einvoiceNo = hc?.EinvoiceNo ?? d.EinvoiceNo,
                insurancePolicyCode = d.InsurancePolicyCode,
                warrantyStampCode = d.WarrantyStampCode,
                loyaltyInfo = d.LoyaltyInfo
            };
        }));
    }

    [HttpGet("deals/{id:int}/handover")]
    public async Task<IActionResult> GetHandoverChecklist(int id)
    {
        var pair = await svc.GetOrCreateHandoverChecklistAsync(id);
        if (pair == null) return NotFound(new { error = "Không tìm thấy thương vụ." });
        var (hc, d) = pair.Value;
        return Ok(ToHandoverDto(hc, d, await SmsSentAsync(d)));
    }

    [HttpPut("deals/{id:int}/handover")]
    public async Task<IActionResult> SaveHandoverChecklist(int id, [FromBody] HandoverChecklistUpdateReq req)
    {
        var (ok, msg, hc, d) = await svc.SaveHandoverChecklistAsync(id, req);
        if (!ok || hc == null || d == null) return BadRequest(new { ok, error = msg });
        return Ok(new { ok, msg, handover = ToHandoverDto(hc, d, await SmsSentAsync(d)) });
    }

    [HttpPost("deals/{id:int}/handover/complete")]
    public async Task<IActionResult> CompleteHandover(int id)
    {
        var (ok, msg, deal) = await svc.CompleteHandoverAsync(id);
        if (!ok) return BadRequest(new { ok, error = msg });
        await InvalidateDashCacheAsync();
        return Ok(new { ok, msg, deal = deal != null ? ToDealDto(deal) : null });
    }

    // ───────────────────────── Reports BI ─────────────────────────
    [HttpGet("reports/conversion-funnel")]
    public async Task<IActionResult> ConversionFunnelReport(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? salesPerson = null)
    {
        var report = await svc.GetConversionFunnelReportAsync(from, to, salesPerson);
        return Ok(report);
    }

    // ───────────────────────── Mappers ─────────────────────────
    private static ModelDto ToModelDto(VehicleModel m) => new(
        m.Id, m.Code, m.Name, m.Variant, m.ListPrice,
        m.TaxBasePrice > 0 ? m.TaxBasePrice : m.ListPrice, m.CostPrice,
        m.Color, m.ModelYear, m.FuelType, m.Seats, m.Segment, m.WarrantyMonths, m.IsActive, m.ImageUrl);

    private static LeadDto ToLeadDto(Lead l) => new(
        l.Id, l.Code, l.Name, l.Phone, l.Email, l.IdentityNo, l.Address, l.ProvinceCode,
        (int)l.Source, Ui.Source(l.Source), l.ModelId, l.Model?.Name,
        (int)l.Stage, Ui.Stage(l.Stage).text, Ui.Stage(l.Stage).css,
        (int)l.FunnelStage, Ui.Funnel(l.FunnelStage).text, Ui.Funnel(l.FunnelStage).css,
        l.LostReason, l.SalesPerson, l.Note, l.CreatedAt);

    private static TestDriveDto ToTestDriveDto(TestDrive t) => new(
        t.Id, t.LeadId, t.Lead?.Code ?? "", t.Lead?.Name ?? "", t.Lead?.Phone ?? "",
        t.ModelId, t.Model?.Name ?? "", t.ScheduledAt,
        (int)t.Status, Ui.TD(t.Status).text, Ui.TD(t.Status).css,
        t.DriverLicenseNo, t.SalesPerson ?? t.Lead?.SalesPerson, t.OdoStart, t.OdoEnd, t.FeedbackScore, t.Note);

    private static DealDto ToDealDto(Deal d) => new(
        d.Id, d.Code, d.LeadId, d.Lead?.Name, d.ModelId, d.Model?.Name ?? "",
        d.Price, d.Discount, d.FinalPrice, d.DepositAmount, d.IsPriceVatInclusive, d.ProvinceCode, d.TaxBasePrice,
        d.VatAmount, d.RegistrationFee, d.PlateFee, d.InsuranceAmount, d.AccessoriesAmount, d.TotalPayable, d.Remaining,
        (int)d.PaymentMethod, d.PaymentMethod.ToString(), d.BankName, d.LoanAmount, d.LoanTermMonths, d.AnnualInterestRate, d.BankApproved,
        d.Vin, d.EngineNo, d.ChassisNo, d.Color, d.LicensePlate,
        d.BuyerName, d.BuyerIdNo, d.BuyerPhone, d.BuyerAddress, d.SalesPerson,
        (int)d.Status, Ui.Deal(d.Status).text, Ui.Deal(d.Status).css,
        (int)d.FunnelStage, Ui.Funnel(d.FunnelStage).text, d.CancelReason,
        d.CreatedAt, d.DepositAt, d.ExpectedDelivery, d.DeliveredAt,
        d.EinvoiceNo, d.InsurancePolicyCode, d.WarrantyStampCode, d.LoyaltyInfo);

    // Theo nhật ký gửi thật, không suy từ trạng thái giao xe.
    private Task<bool> SmsSentAsync(Deal d) => db.IntegrationOutboxes.AsNoTracking().AnyAsync(x => x.DealId == d.Id && x.TargetService == "MiniNotify" && x.Status == "Sent");

    private static object ToHandoverDto(HandoverChecklist hc, Deal d, bool smsSent)
    {
        var blocking = hc.GetBlockingReasons(d);
        return new
        {
            id = hc.Id,
            dealId = d.Id,
            deal = ToDealDto(d),
            vinVerified = hc.VinVerified,
            engineNoVerified = hc.EngineNoVerified,
            chassisNoVerified = hc.ChassisNoVerified,
            pdiItems = hc.ParsePdiItems(),
            pdiPassedCount = hc.PdiPassedCount,
            pdiTotalCount = hc.PdiTotalCount,
            pdiInspector = hc.PdiInspector,
            pdiCompletedAt = hc.PdiCompletedAt,
            depositCleared = hc.DepositCleared,
            bankDisbursementCleared = hc.BankDisbursementCleared,
            einvoiceNo = hc.EinvoiceNo,
            einvoiceIssued = hc.EinvoiceIssued,
            einvoiceXmlPreview = hc.EinvoiceXmlPreview,
            accessoriesVerified = hc.AccessoriesVerified,
            accessoriesNote = hc.AccessoriesNote,
            customerSignOffName = hc.CustomerSignOffName,
            customerSignedAt = hc.CustomerSignedAt,
            handoverNotes = hc.HandoverNotes,
            updatedAt = hc.UpdatedAt,
            isReady = d.Status == DealStatus.Delivered || blocking.Count == 0,
            blockingReasons = d.Status == DealStatus.Delivered ? Array.Empty<string>() : blocking.ToArray(),
            integrations = new[]
            {
                new { service = "QinvoiceLite", endpoint = "/api/v1/invoices/xml-tt78", field = "EinvoiceNo", value = hc.EinvoiceNo ?? d.EinvoiceNo, synced = hc.EinvoiceIssued || !string.IsNullOrWhiteSpace(d.EinvoiceNo) },
                new { service = "MiniInsurance", endpoint = "/api/ext/auto-policy", field = "InsurancePolicyCode", value = d.InsurancePolicyCode, synced = !string.IsNullOrWhiteSpace(d.InsurancePolicyCode) },
                new { service = "MiniStamp", endpoint = "/api/ext/vehicle-stamp", field = "WarrantyStampCode", value = d.WarrantyStampCode, synced = !string.IsNullOrWhiteSpace(d.WarrantyStampCode) },
                new { service = "MiniLoyalty", endpoint = "/api/ext/auto-earn", field = "LoyaltyInfo", value = d.LoyaltyInfo, synced = !string.IsNullOrWhiteSpace(d.LoyaltyInfo) },
                new { service = "MiniNotify", endpoint = "/api/send", field = "SmsDelivered", value = smsSent ? $"Đã gửi tới {d.BuyerPhone}" : null, synced = smsSent }
            }
        };
    }
}

// ───────────────────────── DTOs & request records ─────────────────────────
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize, int TotalPages);
public record OrgDto(Guid Id, string Name, string? ApiKey, DateTime CreatedAt, bool IsCurrent, string? TaxCode = null, string? LegalName = null, string? Address = null, string? Network = null, string? LogoUrl = null);
public record UpdateOrgReq(string Name, string? TaxCode, string? LegalName, string? Address, string? Network, string? LogoUrl);
public record DashboardDto(int Leads, int Active, int TestDrivesWeek, int DealsOpen, decimal RevenueMonth, List<FunnelDto> Funnel, List<FunnelDto> EnterpriseFunnel);
public record FunnelDto(int Stage, string StageText, int Count);
public record ModelDto(int Id, string Code, string Name, string? Variant, decimal ListPrice, decimal TaxBasePrice, decimal CostPrice, string? Color,
    int? ModelYear, string? FuelType, int? Seats, string? Segment, int WarrantyMonths, bool IsActive, string? ImageUrl = null);
public record LeadDto(int Id, string Code, string Name, string Phone, string? Email, string? IdentityNo, string? Address, string? ProvinceCode,
    int Source, string SourceText, int? ModelId, string? ModelName,
    int Stage, string StageText, string StageCss,
    int FunnelStage, string FunnelText, string FunnelCss, string? LostReason,
    string? SalesPerson, string? Note, DateTime CreatedAt);
public record TestDriveDto(int Id, int LeadId, string LeadCode, string LeadName, string LeadPhone,
    int ModelId, string ModelName, DateTime ScheduledAt, int Status, string StatusText, string StatusCss,
    string? DriverLicenseNo, string? SalesPerson, int? OdoStart, int? OdoEnd, int? FeedbackScore, string? Note);
public record DealDto(int Id, string Code, int LeadId, string? LeadName, int ModelId, string ModelName,
    decimal Price, decimal Discount, decimal FinalPrice, decimal DepositAmount, bool IsPriceVatInclusive, string? ProvinceCode, decimal TaxBasePrice,
    decimal VatAmount, decimal RegistrationFee, decimal PlateFee, decimal InsuranceAmount, decimal AccessoriesAmount, decimal TotalPayable, decimal Remaining,
    int PaymentMethod, string PaymentMethodText, string? BankName, decimal LoanAmount, int LoanTermMonths, decimal AnnualInterestRate, bool BankApproved,
    string? Vin, string? EngineNo, string? ChassisNo, string? Color, string? LicensePlate,
    string? BuyerName, string? BuyerIdNo, string? BuyerPhone, string? BuyerAddress, string? SalesPerson,
    int Status, string StatusText, string StatusCss,
    int FunnelStage, string FunnelText, string? CancelReason,
    DateTime CreatedAt, DateTime? DepositAt, DateTime? ExpectedDelivery, DateTime? DeliveredAt,
    string? EinvoiceNo, string? InsurancePolicyCode, string? WarrantyStampCode, string? LoyaltyInfo);
public record LeadDetailDto(LeadDto Lead, List<TestDriveDto> TestDrives, List<DealDto> Deals);

public class SwitchOrgReq { public Guid? OrgId { get; set; } public string? ApiKey { get; set; } }
public class ModelReq
{
    public string Name { get; set; } = ""; public string? Code { get; set; } public string? Variant { get; set; }
    public decimal ListPrice { get; set; } public decimal? TaxBasePrice { get; set; } public decimal? CostPrice { get; set; }
    public string? Color { get; set; } public int? ModelYear { get; set; } public string? FuelType { get; set; }
    public int? Seats { get; set; } public string? Segment { get; set; } public int? WarrantyMonths { get; set; }
    public bool? IsActive { get; set; } public string? ImageUrl { get; set; }
}
public class LeadReq
{
    public string Name { get; set; } = ""; public string Phone { get; set; } = ""; public string? Email { get; set; }
    public string? IdentityNo { get; set; } public string? Address { get; set; } public string? ProvinceCode { get; set; }
    public int Source { get; set; } public int? ModelId { get; set; } public string? SalesPerson { get; set; } public string? Note { get; set; }
}
public class AdvanceReq { public int To { get; set; } }
public class FunnelTransitionReq { public int To { get; set; } public string? Reason { get; set; } public int? DealId { get; set; } }
public class TestDriveReq
{
    public int LeadId { get; set; } public int ModelId { get; set; } public DateTime ScheduledAt { get; set; }
    public string? DriverLicenseNo { get; set; } public string? DemoVehicleCode { get; set; }
    public string? SalesPerson { get; set; } public string? Note { get; set; }
}
public class TestDriveUpdateReq
{
    public int ModelId { get; set; } public DateTime ScheduledAt { get; set; } public int Status { get; set; }
    public string? DriverLicenseNo { get; set; } public string? SalesPerson { get; set; }
    public int? OdoStart { get; set; } public int? OdoEnd { get; set; } public int? FeedbackScore { get; set; }
    public string? Note { get; set; }
}
public class TdStatusReq { public int Status { get; set; } }
public class DealReq
{
    public int LeadId { get; set; } public int ModelId { get; set; }
    public decimal Price { get; set; } public decimal Discount { get; set; } public decimal DepositAmount { get; set; }
    public bool? IsPriceVatInclusive { get; set; } public string? ProvinceCode { get; set; }
    public decimal? VatAmount { get; set; } public decimal? RegistrationFee { get; set; } public decimal? PlateFee { get; set; }
    public decimal? InsuranceAmount { get; set; } public decimal AccessoriesAmount { get; set; }
    public int PaymentMethod { get; set; } public string? BankName { get; set; } public decimal LoanAmount { get; set; }
    public int? LoanTermMonths { get; set; } public decimal? AnnualInterestRate { get; set; }
    public DateTime? ExpectedDelivery { get; set; } public string? Color { get; set; } public string? SalesPerson { get; set; }
}
public class DealUpdateReq
{
    public decimal Price { get; set; } public decimal Discount { get; set; } public decimal DepositAmount { get; set; }
    public bool? IsPriceVatInclusive { get; set; } public string? ProvinceCode { get; set; }
    public decimal? VatAmount { get; set; } public decimal? RegistrationFee { get; set; } public decimal? PlateFee { get; set; }
    public decimal? InsuranceAmount { get; set; } public decimal AccessoriesAmount { get; set; }
    public int PaymentMethod { get; set; } public string? BankName { get; set; } public decimal LoanAmount { get; set; }
    public int? LoanTermMonths { get; set; } public decimal? AnnualInterestRate { get; set; }
    public DateTime? ExpectedDelivery { get; set; } public string? Color { get; set; } public string? SalesPerson { get; set; }
    public string? BuyerName { get; set; } public string? BuyerPhone { get; set; } public string? BuyerIdNo { get; set; } public string? BuyerAddress { get; set; }
}
public class DealActionReq { public int To { get; set; } public string? CancelReason { get; set; } public bool EnforceChecklistGuard { get; set; } }
public class AssignVehicleReq
{
    public string? Vin { get; set; } public string? EngineNo { get; set; } public string? ChassisNo { get; set; }
    public string? Color { get; set; } public string? LicensePlate { get; set; }
}
