using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniShowroom.Data;
using MiniShowroom.Endpoints;
using MiniShowroom.Models;
using MiniShowroom.Services;
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Auth;
using VinaCore.Core.Copilot;

PdfLayoutWriter.EnsureFontResolver();
JwtSecurityTokenHandler.DefaultMapInboundClaims = false;   // giữ claim gốc từ MiniSSO
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minishowroom");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minishowroom.db";
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (DbUtil.IsPostgres(conn)) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<IShowroomService, ShowroomService>();
builder.Services.AddScoped<IEnterpriseShowroomService, EnterpriseShowroomService>();
builder.Services.AddScoped<IShowroomExportService, ShowroomExportService>();
builder.Services.AddHostedService<MediaGarbageCollectorService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IVinaCopilotTool, CheckDemoAndStockCarsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateTestDriveDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateQuotationDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, GetShowroomConversionKpiTool>();
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = conn;
    opts.SystemCode = "MiniShowroom";
    // Các POST này chỉ tính và xuất tệp, không ghi dữ liệu.
    opts.ReadOnlyPostPaths = ["/api/v1/calculator/simulate", "/api/v1/vin-pnl/simulate-margin", "/api/v1/export/table.xlsx", "/api/v1/export/table.pdf"];
    opts.Persona = new VinaCopilotPersona(
        BotName: "ShowroomCopilot",
        SystemCode: "MiniShowroom",
        RoleTitle: "Trợ lý Showroom 3S · Lễ tân, TVBH & QL Showroom",
        WelcomeMessage: "Xin chào! Tôi là ShowroomCopilot (Gemini 3.5 Flash AI v1.2.0) của MiniShowroom. Tôi hỗ trợ trọn 7 bước Deal Desk: Tiếp khách & Lái thử → Báo giá & Trả góp → Giữ VIN 48h & Duyệt giảm giá → HĐMB & Thu cọc VietQR → Đổi VIN/Phụ kiện & PDI → Thanh toán đủ & Biển số → Giao xe & Tuổi kho VIN.",
        SuggestedPrompts:
        [
            "Kiểm tra xe lái thử và tồn showroom Tucson",
            "Đặt lịch lái thử Accent cho anh Hùng 0903123456 ngày mai",
            "Lập báo giá xe Santa Fe cho chị Lan 0912345678",
            "Xem tỷ lệ chuyển đổi showroom"
        ],
        SystemInstruction: "Bạn vận hành theo Luồng Showroom Deal Desk 7 bước (B1 Tiếp khách & Lái thử -> B2 Báo giá & So sánh trả góp -> B3 Giữ chỗ VIN 48h & Duyệt giảm giá -> B4 HĐMB & Thu cọc VietQR -> B5 Đổi VIN/Phụ kiện & PDI -> B6 Thanh toán đủ & Đăng ký biển số -> B7 Lễ giao xe & Tuổi kho VIN). Ưu tiên gọi tool thực tế; mọi thao tác ghi DB phải qua Thẻ Xác Nhận.");
    opts.ResolveActor = http =>
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            return VinaCopilotEndpoints.DefaultResolveActor(http, null);
        }
        // Đường copilot mở cho khách, nên chưa đăng nhập thì không được nhận vai nghiệp vụ nào.
        return new CopilotActorContext(
            UserId: "guest",
            Email: null,
            FullName: "Khách truy cập",
            Roles: ["Guest"],
            IpAddress: http.Connection.RemoteIpAddress?.ToString());
    };
});
builder.Services.AddHttpClient();   // gọi MiniInsurance/MiniNotify khi giao xe

// SSO chung: tin token MiniSSO (OIDC RS256).
var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY");
if (string.IsNullOrWhiteSpace(ssoAuthority))
{
    // Test/Development: cho phép chạy cục bộ; môi trường thật bắt buộc cấu hình.
    if (builder.Environment.IsProduction())
        throw new InvalidOperationException("Thiếu biến môi trường SSO_AUTHORITY (URL MiniSSO, ví dụ https://<minisso-host>).");
    ssoAuthority = "http://localhost:5099";
}
ssoAuthority = ssoAuthority.TrimEnd('/');
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? string.Empty;
if (string.IsNullOrEmpty(ssoClientSecret)) Log.Warning("SSO_CLIENT_SECRET chưa được cấu hình; legacy password flow sẽ không hoạt động.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
});
const string ApiKeyOkItem = "ApiKeyOrgValid";
static bool IsAnonymousAllowedPath(PathString p)
{
    if (!p.StartsWithSegments("/api")) return true;   // static/SPA fallback, /health, /healthz...
    return p.StartsWithSegments("/api/auth")
        || p.StartsWithSegments("/api/v1/auth")
        || p.StartsWithSegments("/api/v1/consent")
        || p.StartsWithSegments("/api/v1/copilot");
}
static bool IsRequestAllowed(AuthorizationHandlerContext ctx)
{
    var http = ctx.Resource switch
    {
        HttpContext h => h,
        Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext f => f.HttpContext,
        _ => null
    };
    if (ctx.User.Identity?.IsAuthenticated == true) return true;
    if (http is null) return false;
    if (IsAnonymousAllowedPath(http.Request.Path)) return true;
    return http.Items.TryGetValue(ApiKeyOkItem, out var ok) && ok is true;
}
var globalPolicy = new AuthorizationPolicyBuilder().RequireAssertion(IsRequestAllowed).Build();

builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = globalPolicy;
    o.DefaultPolicy = globalPolicy;
});
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(origin =>
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var u)) return false;
        // Không app nào gọi chéo sang đây kèm cookie: chỉ nhận đúng host của app; localhost cho máy phát triển.
        if (u.Host is "localhost" or "127.0.0.1") return !builder.Environment.IsProduction();
        return u.Scheme == "https" && u.Host == "minishowroom-b4f4.onrender.com";
    })
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddFleetObs();
builder.Services.AddControllers(o =>
{
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(globalPolicy));
});

var app = builder.Build();

var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

var isPostgres = DbUtil.IsPostgres(conn);
var seedState = "pending";
string? seedError = null;
if (isPostgres)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            seedState = "running";
            for (var attempt = 1; attempt <= 4; attempt++)
            {
                try
                {
                    await using var startupLock = await VinaCore.Core.Data.VinaSafeMigrator.LockStartupAsync(conn, "minishowroom");
                    using var scope = app.Services.CreateScope();
                    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
                    seedState = "ok";
                    seedError = null;
                    Log.Information("MiniShowroom Postgres seed completed on attempt {Attempt}", attempt);
                    break;
                }
                catch (Exception ex)
                {
                    var inner = ex.InnerException ?? ex;
                    seedState = $"error_attempt_{attempt}";
                    seedError = inner is Npgsql.PostgresException pg
                        ? $"PG {pg.SqlState} table={pg.TableName} col={pg.ColumnName} constraint={pg.ConstraintName}: {pg.MessageText}"
                        : $"{inner.GetType().Name}: {(inner.Message.Length > 180 ? inner.Message[..180] : inner.Message)}";
                    Log.Error(ex, "MiniShowroom Postgres seed failed (attempt {Attempt}/4)", attempt);
                    if (attempt < 4) await Task.Delay(TimeSpan.FromSeconds(attempt * 3));
                }
            }
        });
    });
}
else
{
    using var scope = app.Services.CreateScope();
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    seedState = "ok";
}

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minishowroom");
app.UseCors();
app.UseAuthentication();

// Xác thực X-Api-Key / cookie tenant -> gán Org; đánh dấu hợp lệ cho policy (phải chạy TRƯỚC UseAuthorization).
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/healthz")) { await next(); return; }
    var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
    if (!string.IsNullOrWhiteSpace(key))
    {
        using var lookup = app.Services.CreateScope();
        var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
        if (org != null)
        {
            ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
            // Khóa mặc định nằm trong mã nguồn nên không được coi là xác thực ở Production.
            if (!(app.Environment.IsProduction() && key == TenantContext.DefaultApiKey)) ctx.Items[ApiKeyOkItem] = true;
        }
    }
    await next();
});

app.UseAuthorization();
app.Use(MiniShowroom.Services.AccountGate.InvokeAsync);
app.Use(MiniShowroom.Services.SessionTenant.InvokeAsync);

// SSO chung: endpoint xác thực bằng token MiniSSO & OAuth2/PKCE.
app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "minishowroom",
    sub = u.FindFirst("sub")?.Value, name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value, tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

app.MapVinaSsoAuthEndpoints(o =>
{
    o.Authority = ssoAuthority;
    o.LegacyPasswordClientSecret = ssoClientSecret;
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/healthz", () => "ok");
app.MapGet("/health", () => "ok");
app.MapGet("/api/seed-status", () => Results.Ok(new { app = "minishowroom", provider = isPostgres ? "postgres" : "sqlite", seedState, seedError }));

// API tiếp nhận lead từ web/landing page (form khách để lại thông tin)
app.MapPost("/api/leads", async (LeadDto dto, IShowroomService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Phone))
        return Results.BadRequest(new { error = "Cần Name và Phone." });
    var models = await svc.ModelsAsync();
    var mid = models.FirstOrDefault(m => m.Code == dto.ModelCode)?.Id;
    var id = await svc.CreateLeadAsync(new Lead { Name = dto.Name.Trim(), Phone = dto.Phone.Trim(), Email = dto.Email, Source = LeadSource.Website, ModelId = mid, Note = dto.Note });
    var l = await svc.GetLeadAsync(id);
    return Results.Ok(new { id, code = l!.Code, stage = Ui.Stage(l.Stage).text });
});

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org
    {
        Name = dto.Name.Trim(), ApiKey = "shw_" + Guid.NewGuid().ToString("N"),
        TaxCode = dto.TaxCode?.Trim(), LegalName = dto.LegalName?.Trim(), Address = dto.Address?.Trim(),
        Network = dto.Network?.Trim(), LogoUrl = dto.LogoUrl?.Trim()
    };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, name = org.Name, apiKey = org.ApiKey });
});

// Import hàng loạt model xe thật. Dedupe theo Code.
app.MapPost("/api/import/models", async (List<ImportModelDto> rows, AppDbContext db) =>
{
    if (rows is null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu import." });
    int added = 0, skipped = 0;
    foreach (var r in rows)
    {
        if (string.IsNullOrWhiteSpace(r.ModelCode) || string.IsNullOrWhiteSpace(r.ModelName)) { skipped++; continue; }
        var code = r.ModelCode.Trim();
        if (await db.Models.AnyAsync(m => m.Code == code)) { skipped++; continue; }
        db.Models.Add(new VehicleModel
        {
            Code = code, Name = r.ModelName.Trim(), Segment = r.SegmentType,
            IsActive = r.FlagActive != "0", WarrantyMonths = 36
        });
        added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = rows.Count });
});

app.MapVinPnlEscrowEndpoints(conn);
app.MapTradeInAppraisalEndpoints(conn);
app.MapControllers();
app.UseVinaCorePlatform();
app.MapFallbackToFile("index.html");
app.Run();

record RegisterOrgDto(string Name, string? TaxCode = null, string? LegalName = null, string? Address = null, string? Network = null, string? LogoUrl = null);
record ImportModelDto(string? ModelCode, string? ModelName, string? SegmentType, string? FlagActive);
record LeadDto(string Name, string Phone, string? Email, string? ModelCode, string? Note);

public partial class Program { }
