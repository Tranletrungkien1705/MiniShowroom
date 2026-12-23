using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniShowroom.Data;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class ShowroomPlatformWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"minishowroom_plat_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = ShowroomRoleAuthHandler.SchemeName;
                options.DefaultChallengeScheme = ShowroomRoleAuthHandler.SchemeName;
                options.DefaultScheme = ShowroomRoleAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, ShowroomRoleAuthHandler>(ShowroomRoleAuthHandler.SchemeName, _ => { });
        });
    }

    public HttpClient CreateRoleClient(params string[] roles)
    {
        var client = CreateClient();
        if (roles.Length > 0)
        {
            client.DefaultRequestHeaders.Add(ShowroomRoleAuthHandler.HeaderName, string.Join(",", roles));
        }
        return client;
    }

    public new void Dispose()
    {
        base.Dispose();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { }
        }
    }
}

public sealed class ShowroomRoleAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ShowroomRoleTest";
    public const string HeaderName = "X-Test-Roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var rawRoles) || string.IsNullOrWhiteSpace(rawRoles))
            return Task.FromResult(AuthenticateResult.NoResult());

        var roles = rawRoles.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var claims = new List<Claim>
        {
            new("sub", $"sr-{string.Join("-", roles)}"),
            new("name", "Showroom Operator"),
            new("email", "operator@minishowroom.vn")
        };
        foreach (var r in roles) claims.Add(new Claim("role", r));

        var identity = new ClaimsIdentity(claims, SchemeName, "name", "role");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

public sealed class PlatformCopilotAndConsentTests : IClassFixture<ShowroomPlatformWebFactory>
{
    private readonly ShowroomPlatformWebFactory _factory;

    public PlatformCopilotAndConsentTests(ShowroomPlatformWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ConsentEndpoints_EnforceTier1_AndPersist()
    {
        using var client = _factory.CreateRoleClient("Lễ tân");

        var policyResp = await client.GetAsync("/api/v1/consent/policy");
        Assert.Equal(HttpStatusCode.OK, policyResp.StatusCode);

        var badResp = await client.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            email = "operator@minishowroom.vn",
            fullName = "Lê Lễ Tân",
            consentProfileAndLogin = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

        var okResp = await client.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            email = "operator@minishowroom.vn",
            fullName = "Lê Lễ Tân",
            role = "Lễ tân",
            systemCode = "MiniShowroom",
            consentProfileAndLogin = true,
            consentPreferencesAndAiHistory = true
        });
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        Assert.Contains("2026.1", await okResp.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ShowroomCopilot_EnforcesRbac_AndConfirmBeforeWriteTestDriveAndQuotation()
    {
        using var receptionClient = _factory.CreateRoleClient("Lễ tân");
        using var tvbhClient = _factory.CreateRoleClient("TVBH");
        using var mgrClient = _factory.CreateRoleClient("QL Showroom");

        // 1. Meta & Check demo/stock cars
        var metaResp = await tvbhClient.GetAsync("/api/v1/copilot/meta");
        Assert.Equal(HttpStatusCode.OK, metaResp.StatusCode);
        var meta = await metaResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ShowroomCopilot", meta.GetProperty("persona").GetProperty("botName").GetString());

        var stockResp = await receptionClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Kiểm tra xe lái thử và tồn showroom Tucson" });
        Assert.Equal(HttpStatusCode.OK, stockResp.StatusCode);
        var stockJson = await stockResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("check_demo_and_stock_cars", stockJson.GetProperty("toolExecuted").GetString());

        // 2. RBAC blocks Lễ tân from quotation & conversion KPI, blocks TVBH from conversion KPI, allows QL Showroom
        var deniedRecQuote = await receptionClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Lập báo giá xe Santa Fe cho chị Lan 0912345678" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedRecQuote.StatusCode);

        var deniedTvbhKpi = await tvbhClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Xem tỷ lệ chuyển đổi showroom" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedTvbhKpi.StatusCode);

        var mgrKpi = await mgrClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Xem tỷ lệ chuyển đổi showroom" });
        Assert.Equal(HttpStatusCode.OK, mgrKpi.StatusCode);
        var mgrJson = await mgrKpi.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("get_showroom_conversion_kpi", mgrJson.GetProperty("toolExecuted").GetString());

        // 3. Confirm-Before-Write Test Drive
        int tdBefore;
        using (var scope = _factory.Services.CreateScope())
        {
            tdBefore = await scope.ServiceProvider.GetRequiredService<AppDbContext>().TestDrives.IgnoreQueryFilters().CountAsync();
        }

        var draftTd = await receptionClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Đặt lịch lái thử Accent cho anh Hùng 0903123456 ngày mai" });
        Assert.Equal(HttpStatusCode.OK, draftTd.StatusCode);
        var draftTdJson = await draftTd.Content.ReadFromJsonAsync<JsonElement>();
        var tdActionId = draftTdJson.GetProperty("pendingAction").GetProperty("actionId").GetString()!;

        using (var scope = _factory.Services.CreateScope())
        {
            Assert.Equal(tdBefore, await scope.ServiceProvider.GetRequiredService<AppDbContext>().TestDrives.IgnoreQueryFilters().CountAsync());
        }

        var confTd = await receptionClient.PostAsync($"/api/v1/copilot/confirm/{tdActionId}", null);
        Assert.Equal(HttpStatusCode.OK, confTd.StatusCode);
        var confTdJson = await confTd.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("create_test_drive_draft", confTdJson.GetProperty("toolExecuted").GetString());

        using (var scope = _factory.Services.CreateScope())
        {
            Assert.Equal(tdBefore + 1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().TestDrives.IgnoreQueryFilters().CountAsync());
        }
    }

    [Fact]
    public async Task Copilot_KhachChuaDangNhap_KhongDocKhongGhiDuocGi()
    {
        using var guest = _factory.CreateRoleClient();
        using var staff = _factory.CreateRoleClient("TVBH");
        var meta = await guest.GetFromJsonAsync<JsonElement>("/api/v1/copilot/meta");
        Assert.False(meta.GetProperty("authenticated").GetBoolean());
        Assert.Empty(meta.GetProperty("allowedTools").EnumerateArray());
        foreach (var message in new[] { "Kiểm tra xe lái thử và tồn showroom Tucson", "Xem tỷ lệ chuyển đổi showroom", "Đặt lịch lái thử Accent cho anh Hùng 0903123456 ngày mai" })
        {
            var resp = await guest.PostAsJsonAsync("/api/v1/copilot/chat", new { message, role = "Admin" });
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            foreach (var field in new[] { "toolExecuted", "table", "pendingAction", "entityCode" })
                Assert.True(!body.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null, $"{message}: {field}");
        }
        foreach (var path in new[] { "apis", "history", "audit" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync($"/api/v1/copilot/{path}")).StatusCode);

        // Khách không xác nhận hay hủy hộ được thẻ của người đúng vai; người đó vẫn dùng bình thường.
        var draft = await staff.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Đặt lịch lái thử Accent cho anh Hùng 0903123456 ngày mai" });
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var id = (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingAction").GetProperty("actionId").GetString();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"/api/v1/copilot/confirm/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"/api/v1/copilot/cancel/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/v1/copilot/cancel/{id}", null)).StatusCode);
    }
}
