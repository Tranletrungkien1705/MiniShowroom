using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;
using VinaCore.Core.Copilot;

namespace MiniShowroom.Services;

internal static class ShowroomCopilotScopeHelper
{
    public static (IServiceScope Scope, Guid OrgId) CreateTenantScope(
        IServiceScopeFactory scopeFactory,
        IHttpContextAccessor? httpAccessor,
        CopilotActorContext actor)
    {
        var scope = scopeFactory.CreateScope();
        var httpTenant = httpAccessor?.HttpContext?.RequestServices.GetService<ITenantContext>();
        var scopedTenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        // Set OrgId BEFORE resolving AppDbContext / IShowroomService because AppDbContext caches _orgId in ctor.
        if (httpTenant is not null && httpTenant.OrgId != Guid.Empty)
        {
            scopedTenant.OrgId = httpTenant.OrgId;
        }
        else if (Guid.TryParse(actor.TenantId, out var tid) && tid != Guid.Empty)
        {
            scopedTenant.OrgId = tid;
        }
        return (scope, scopedTenant.OrgId);
    }

    public static string? GetArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    public static decimal? GetDecimalArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null && decimal.TryParse(val.ToString(), out var d))
                return d;
        }
        return null;
    }

    public static VehicleModel? MatchModel(string? hint, IEnumerable<VehicleModel> models)
    {
        var list = models.ToList();
        if (list.Count == 0) return null;
        if (string.IsNullOrWhiteSpace(hint)) return list[0];

        var norm = VinaVietnameseIntentRouter.Normalize(hint);
        var exact = list.FirstOrDefault(m =>
            norm.Contains(VinaVietnameseIntentRouter.Normalize(m.Name)) ||
            norm.Contains(VinaVietnameseIntentRouter.Normalize(m.Code)));
        if (exact is not null) return exact;

        foreach (var kw in new[] { "Tucson", "Accent", "Santa Fe", "Creta", "IONIQ 5", "IONIQ", "Stargazer", "Custin", "Palisade", "Elantra", "Venue" })
        {
            var nkw = VinaVietnameseIntentRouter.Normalize(kw);
            if (norm.Contains(nkw))
            {
                var hit = list.FirstOrDefault(m =>
                    VinaVietnameseIntentRouter.Normalize(m.Name).Contains(nkw) ||
                    VinaVietnameseIntentRouter.Normalize(m.Code).Contains(nkw));
                if (hit is not null) return hit;
            }
        }
        return list[0];
    }
}

public sealed class CheckDemoAndStockCarsTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "check_demo_and_stock_cars";
    public string DisplayName => "Kiểm tra xe lái thử & tồn showroom";
    public string Description => "Tra cứu đội xe Demo lái thử sẵn sàng và tồn kho xe thực tế (VIN) tại Showroom.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Lễ tân", "TVBH", "QL Showroom", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "xe lai thu", "xe demo", "ton showroom", "ton kho", "kiem tra xe",
        "check demo", "doi xe", "xe co san", "kiem tra ton"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("model", "string", "Tên hoặc mã dòng xe", false),
        new("branch", "string", "Mã chi nhánh showroom", false),
        new("query", "string", "Nội dung yêu cầu gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, _) = ShowroomCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var queryText = ShowroomCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var modelKey = ShowroomCopilotScopeHelper.GetArg(arguments, "model");
            var branchKey = ShowroomCopilotScopeHelper.GetArg(arguments, "branch");

            var demos = await db.DemoVehicles.AsNoTracking().OrderBy(d => d.ModelName).ToListAsync(ct);
            var stock = await db.VehicleUnits.AsNoTracking().OrderBy(v => v.Status == "InStock" ? 0 : 1).ThenBy(v => v.ModelName).ToListAsync(ct);

            var filterTerm = modelKey;
            if (string.IsNullOrWhiteSpace(filterTerm))
            {
                var norm = VinaVietnameseIntentRouter.Normalize(queryText);
                foreach (var kw in new[] { "Tucson", "Accent", "Santa Fe", "Creta", "IONIQ", "Stargazer", "Custin", "Palisade", "Elantra" })
                {
                    if (norm.Contains(VinaVietnameseIntentRouter.Normalize(kw)))
                    {
                        filterTerm = kw;
                        break;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(filterTerm))
            {
                var nf = VinaVietnameseIntentRouter.Normalize(filterTerm);
                demos = demos.Where(d => VinaVietnameseIntentRouter.Normalize(d.ModelName).Contains(nf) || VinaVietnameseIntentRouter.Normalize(d.VehicleCode).Contains(nf)).ToList();
                stock = stock.Where(v => VinaVietnameseIntentRouter.Normalize(v.ModelName).Contains(nf) || VinaVietnameseIntentRouter.Normalize(v.ModelCode).Contains(nf)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(branchKey))
            {
                var bf = branchKey.Trim().ToUpperInvariant();
                demos = demos.Where(d => d.BranchCode.Contains(bf, StringComparison.OrdinalIgnoreCase)).ToList();
                stock = stock.Where(v => v.BranchCode.Contains(bf, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var availDemos = demos.Count(d => d.Status == "Available");
            var inStockUnits = stock.Count(v => v.Status is "InStock" or "ReadyForDelivery");

            var rows = new List<IReadOnlyList<string>>();
            foreach (var d in demos.Take(6))
            {
                rows.Add(["Xe Demo", d.PlateNo, d.ModelName, d.BranchCode, $"{d.Status} · ODO {d.CurrentOdo:N0}km"]);
            }
            foreach (var v in stock.Take(8))
            {
                rows.Add(["Tồn VIN", v.Vin, $"{v.ModelName} ({v.ExteriorColor})", v.BranchCode, $"{v.Status} · PDI {v.PdiStatus}"]);
            }

            return new CopilotToolResult(
                Summary: $"Showroom hiện có {availDemos}/{demos.Count} xe lái thử sẵn sàng (Available) và {inStockUnits}/{stock.Count} xe tồn kho giao ngay" +
                         (string.IsNullOrWhiteSpace(filterTerm) ? "." : $" cho dòng {filterTerm}."),
                Table: new CopilotTableData("Xe Demo lái thử & Tồn kho Showroom", ["Nhóm", "Biển số / VIN", "Dòng xe", "Chi nhánh", "Tình trạng"], rows),
                ExportLinks:
                [
                    new CopilotExportLink("Xuất Excel Showroom", "xlsx", "/api/v1/export/showroom.xlsx"),
                    new CopilotExportLink("In PDF Kho VIN", "pdf", "/api/v1/masters/vehicles/export.pdf")
                ]);
        }
    }
}

public sealed class CreateTestDriveDraftTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "create_test_drive_draft";
    public string DisplayName => "Tạo yêu cầu lái thử cho khách hàng";
    public string Description => "Tạo hồ sơ khách hàng (Lead nếu chưa có) và đặt lịch lái thử xe Demo trong Showroom (qua Confirm Card).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Lễ tân", "TVBH", "QL Showroom", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "dat lich", "tao lich", "tao yeu cau lai thu", "hen lai thu", "dang ky lai thu",
        "dat xe lai thu", "book test drive", "test drive", "lai thu cho"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Tên khách hàng", true),
        new("phone", "string", "Số điện thoại khách hàng", true),
        new("model", "string", "Dòng xe muốn lái thử", false),
        new("date", "string", "Ngày hẹn (yyyy-MM-dd)", false),
        new("query", "string", "Nội dung gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, _) = ShowroomCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var svc = scope.ServiceProvider.GetRequiredService<IShowroomService>();

            var queryText = ShowroomCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var customerName = ShowroomCopilotScopeHelper.GetArg(arguments, "customerName", "customer") ?? "Khách showroom";
            var phone = ShowroomCopilotScopeHelper.GetArg(arguments, "phone") ?? "0903000111";
            var modelHint = ShowroomCopilotScopeHelper.GetArg(arguments, "model") ?? queryText;

            var models = await svc.ModelsAsync(activeOnly: true);
            if (models.Count == 0) models = await svc.ModelsAsync();
            var model = ShowroomCopilotScopeHelper.MatchModel(modelHint, models)
                ?? throw new InvalidOperationException("Chưa có mẫu xe nào trong danh mục Showroom.");

            var lead = await db.Leads.FirstOrDefaultAsync(l => l.Phone == phone, ct);
            if (lead is null)
            {
                var leadId = await svc.CreateLeadAsync(new Lead
                {
                    Name = customerName,
                    Phone = phone,
                    Source = LeadSource.WalkIn,
                    ModelId = model.Id,
                    SalesPerson = actor.FullName ?? "TVBH Copilot",
                    Note = "Tạo tự động khi đặt lịch lái thử từ ShowroomCopilot"
                });
                lead = await db.Leads.FirstAsync(l => l.Id == leadId, ct);
            }

            var demo = await db.DemoVehicles.AsNoTracking()
                .Where(d => d.ModelId == model.Id && d.Status == "Available")
                .FirstOrDefaultAsync(ct)
                ?? await db.DemoVehicles.AsNoTracking().Where(d => d.Status == "Available").FirstOrDefaultAsync(ct);

            var dateStr = ShowroomCopilotScopeHelper.GetArg(arguments, "date");
            var schedBase = DateTime.TryParse(dateStr, out var parsedDate)
                ? parsedDate.Date.AddHours(9).AddMinutes(30)
                : DateTime.Today.AddDays(1).AddHours(9).AddMinutes(30);

            // Avoid 15-minute slot collision on BookTestDriveAsync
            var sched = schedBase;
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var wStart = sched.AddMinutes(-15);
                var wEnd = sched.AddMinutes(15);
                var busy = await db.TestDrives.AnyAsync(t =>
                    t.Status == TestDriveStatus.Scheduled &&
                    t.ScheduledAt >= wStart && t.ScheduledAt <= wEnd &&
                    (demo != null ? t.DemoVehicleCode == demo.VehicleCode : t.ModelId == model.Id), ct);
                if (!busy) break;
                sched = sched.AddMinutes(30);
            }

            var tdId = await svc.BookTestDriveAsync(new TestDrive
            {
                LeadId = lead.Id,
                ModelId = model.Id,
                ScheduledAt = sched,
                DemoVehicleCode = demo?.VehicleCode,
                SalesPerson = actor.FullName ?? "TVBH Copilot",
                Note = $"Đặt lịch qua ShowroomCopilot ({actor.UserId})"
            });

            var entityCode = $"TD-{tdId:D4}";
            return new CopilotToolResult(
                Summary: $"Đã đặt lịch lái thử {entityCode} cho khách {customerName} ({phone}) — Xe {model.Name}" +
                         (demo is not null ? $" (Xe Demo {demo.PlateNo})" : "") +
                         $" lúc {sched:dd/MM/yyyy HH:mm}.",
                Table: new CopilotTableData("Lịch lái thử đã tạo", ["Mã lịch", "Khách hàng", "SĐT", "Mẫu xe", "Xe Demo", "Thời gian"],
                [[entityCode, customerName, phone, model.Name, demo?.PlateNo ?? "Sắp xếp tại SR", sched.ToString("dd/MM/yyyy HH:mm")]]),
                ExportLinks: [new CopilotExportLink("In PDF Lịch & Báo giá", "pdf", $"/api/v1/export/models/{model.Id}/quote.pdf")],
                EntityCode: entityCode);
        }
    }
}

public sealed class CreateQuotationDraftTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "create_quotation_draft";
    public string DisplayName => "Lập báo giá xe Showroom (Lăn bánh)";
    public string Description => "Tính giá lăn bánh 2026 và lưu báo giá ShowroomQuotation (qua Confirm Card trước khi ghi DB).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["TVBH", "QL Showroom", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "bao gia", "lap bao gia", "tao bao gia", "lan banh",
        "quotation", "create quotation", "tinh lan banh"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Tên khách hàng", true),
        new("phone", "string", "Số điện thoại", false),
        new("model", "string", "Mẫu xe báo giá", false),
        new("provinceCode", "string", "Mã tỉnh đăng ký (HN, HCM, HP...)", false),
        new("discountAmount", "number", "Chiết khấu VNĐ", false),
        new("query", "string", "Nội dung gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, _) = ShowroomCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var svc = scope.ServiceProvider.GetRequiredService<IShowroomService>();
            var entSvc = scope.ServiceProvider.GetRequiredService<IEnterpriseShowroomService>();

            var queryText = ShowroomCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var customerName = ShowroomCopilotScopeHelper.GetArg(arguments, "customerName", "customer") ?? "Khách Showroom";
            var phone = ShowroomCopilotScopeHelper.GetArg(arguments, "phone") ?? "0912000222";
            var modelHint = ShowroomCopilotScopeHelper.GetArg(arguments, "model") ?? queryText;
            var prov = ShowroomCopilotScopeHelper.GetArg(arguments, "provinceCode") ?? "HN";

            var models = await svc.ModelsAsync(activeOnly: true);
            if (models.Count == 0) models = await svc.ModelsAsync();
            var model = ShowroomCopilotScopeHelper.MatchModel(modelHint, models)
                ?? throw new InvalidOperationException("Chưa có mẫu xe nào trong danh mục.");

            var lead = await db.Leads.FirstOrDefaultAsync(l => l.Phone == phone, ct);
            if (lead is null)
            {
                var leadId = await svc.CreateLeadAsync(new Lead
                {
                    Name = customerName,
                    Phone = phone,
                    ProvinceCode = prov,
                    Source = LeadSource.WalkIn,
                    ModelId = model.Id,
                    SalesPerson = actor.FullName ?? "TVBH Copilot"
                });
                lead = await db.Leads.FirstAsync(l => l.Id == leadId, ct);
            }

            var disc = ShowroomCopilotScopeHelper.GetDecimalArg(arguments, "discountAmount") ?? 0m;
            if (disc == 0m)
            {
                var trMatch = Regex.Match(queryText, @"(\d{1,4})\s*(?:tr|trieu|triệu)", RegexOptions.IgnoreCase);
                if (trMatch.Success && decimal.TryParse(trMatch.Groups[1].Value, out var tr))
                    disc = tr * 1_000_000m;
            }

            var q = await entSvc.CreateQuotationAsync(
                leadId: lead.Id,
                modelId: model.Id,
                discountAmount: disc,
                accessoriesAmount: 10_000_000m,
                provinceCode: prov,
                branchCode: "SR-HN-01",
                salesPerson: actor.FullName ?? "TVBH Copilot",
                note: $"Lập qua ShowroomCopilot ({actor.UserId})");

            return new CopilotToolResult(
                Summary: $"Đã lập báo giá {q.QuoteNo} cho {customerName} · Xe {model.Name} ({prov}) · Tổng lăn bánh {q.RollingEstimateTotal:N0} đ · Trạng thái duyệt: {q.ApprovalStatus} (Cấp {q.ApprovalTier}).",
                Table: new CopilotTableData("Báo giá Showroom vừa lập", ["Số báo giá", "Khách hàng", "Mẫu xe", "Niêm yết", "Lăn bánh", "Trạng thái"],
                [[q.QuoteNo, q.CustomerName, model.Name, $"{q.VehicleListPrice:N0} đ", $"{q.RollingEstimateTotal:N0} đ", q.ApprovalStatus]]),
                ExportLinks:
                [
                    new CopilotExportLink("In PDF Báo giá Xe", "pdf", $"/api/v1/export/models/{model.Id}/quote.pdf"),
                    new CopilotExportLink("Xuất Excel Showroom", "xlsx", "/api/v1/export/showroom.xlsx")
                ],
                EntityCode: q.QuoteNo);
        }
    }
}

public sealed class GetShowroomConversionKpiTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "get_showroom_conversion_kpi";
    public string DisplayName => "KPI Chuyển đổi Phễu Showroom";
    public string Description => "Thống kê tỷ lệ chuyển đổi 7 bước phễu Showroom, doanh thu gộp, chiết khấu và hiệu suất tư vấn bán hàng.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["QL Showroom", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "ty le chuyen doi", "chuyen doi", "conversion", "pheu showroom",
        "kpi showroom", "hieu suat showroom", "bao cao bi", "doanh thu showroom"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("salesPerson", "string", "Tên TVBH cần lọc", false),
        new("query", "string", "Yêu cầu gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, _) = ShowroomCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var svc = scope.ServiceProvider.GetRequiredService<IShowroomService>();
            var entSvc = scope.ServiceProvider.GetRequiredService<IEnterpriseShowroomService>();
            var spFilter = ShowroomCopilotScopeHelper.GetArg(arguments, "salesPerson");
            var report = await entSvc.GetEnterpriseBiReportAsync(null, null, spFilter);
            var f = report.BaseFunnel;

            var rows = f.Stages.Select(s => (IReadOnlyList<string>)
            [
                s.StageName,
                s.ReachedCount.ToString(),
                $"{s.ConversionFromPrevPct:0.#}%",
                $"{s.ConversionFromTopPct:0.#}%"
            ]).ToList();

            return new CopilotToolResult(
                Summary: $"KPI Showroom: Tổng {f.TotalLeads} Lead, Đã giao {f.DeliveredCount} xe (WinRate {f.WinRatePct:0.##}%), Doanh thu gộp {f.TotalGrossRevenue:N0} đ, Rò rỉ CK {f.DiscountLeakagePct:0.##}%, Giá trị tồn kho {report.TotalInventoryValue:N0} đ.",
                Table: new CopilotTableData("Phễu Chuyển đổi 7 Bước Showroom", ["Giai đoạn", "Số Lead đạt", "Từ bước trước", "Từ đầu phễu"], rows),
                ExportLinks:
                [
                    new CopilotExportLink("Xuất Excel BI Phễu", "xlsx", "/api/v1/export/conversion-bi.xlsx"),
                    new CopilotExportLink("In PDF BI Phễu", "pdf", "/api/v1/export/conversion-bi.pdf")
                ]);
        }
    }
}
