using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniShowroom.Data;
using MiniShowroom.Models;
using MiniShowroom.Services;
using Xunit;

namespace MiniShowroom.Tests;

/// <summary>Tiền cọc, xe trong kho và hồ sơ vay không được thay đổi sai bước.</summary>
public class DealGuardTests
{
    private static async Task<(AppDbContext db, ShowroomService svc, EnterpriseShowroomService ent, int lead, int model, SqliteConnection conn)> New()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options, tenant);
        await db.Database.EnsureCreatedAsync();
        var svc = new ShowroomService(db, null!);
        var model = await svc.CreateModelAsync(new VehicleModel { Name = "Xe thử", ListPrice = 900_000_000m });
        var lead = await svc.CreateLeadAsync(new Lead { Name = "Khách thử", Phone = "0900000000" });
        return (db, svc, new EnterpriseShowroomService(db, tenant, svc, null!), lead, model, conn);
    }

    private static Deal NewDeal(int lead, int model, decimal deposit = 0) =>
        new() { LeadId = lead, ModelId = model, Price = 900_000_000m, DepositAmount = deposit };

    [Fact]
    public async Task Codes_DoNotRepeat_AfterDelete()
    {
        var (db, svc, _, lead, model, conn) = await New();
        using (conn)
        {
            var a = await svc.CreateDealAsync(NewDeal(lead, model));
            var b = await svc.CreateDealAsync(NewDeal(lead, model));
            Assert.True((await svc.DeleteDealAsync(a)).ok);
            var c = await svc.CreateDealAsync(NewDeal(lead, model));
            Assert.NotEqual((await db.Deals.FindAsync(b))!.Code, (await db.Deals.FindAsync(c))!.Code);
        }
    }

    [Fact]
    public async Task DepositReceipt_ReplacesExpectedDeposit_AndIsNotCountedTwice()
    {
        var (db, svc, ent, lead, model, conn) = await New();
        using (conn)
        {
            var id = await svc.CreateDealAsync(NewDeal(lead, model, 50_000_000m));
            var p = await ent.CreatePaymentAsync(id, "Deposit", "Tiền mặt", 50_000_000m, null, null);
            await ent.VerifyPaymentAsync(p.Id, "KT");
            await ent.VerifyPaymentAsync(p.Id, "KT");
            Assert.Equal(50_000_000m, (await db.Deals.FindAsync(id))!.DepositAmount);
            Assert.False((await svc.DeleteDealAsync(id)).ok);
        }
    }

    [Fact]
    public async Task CancelledDeal_ReleasesVin_AndTakesNoMoreMoney()
    {
        var (db, svc, ent, lead, model, conn) = await New();
        using (conn)
        {
            db.VehicleUnits.Add(new VehicleUnit { OrgId = TenantContext.DefaultOrgId, Vin = "VIN1", ModelId = model, Status = "InStock" });
            await db.SaveChangesAsync();
            var id = await svc.CreateDealAsync(NewDeal(lead, model, 20_000_000m));
            var other = await svc.CreateDealAsync(NewDeal(lead, model, 20_000_000m));
            var unit = await db.VehicleUnits.SingleAsync();
            Assert.True((await ent.ReserveVehicle48hAsync(unit.Id, id, null, null)).ok);
            Assert.False((await ent.ReserveVehicle48hAsync(unit.Id, other, null, null)).ok);
            Assert.False((await svc.AssignVehicleAsync(other, "VIN1", null, null, null, null)).ok);
            var p = await ent.CreatePaymentAsync(id, "Deposit", "Tiền mặt", 20_000_000m, null, null);
            await svc.DealActionAsync(id, DealStatus.Cancelled);
            Assert.Equal("InStock", (await db.VehicleUnits.SingleAsync()).Status);
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.VerifyPaymentAsync(p.Id, null));
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.CreateLoanAsync(id, "TCB", 100_000_000m, 60, null, null));
            Assert.False((await svc.UpdateDealAsync(id, NewDeal(lead, model))).ok);
            unit.Status = "Delivered"; await db.SaveChangesAsync();
            Assert.False((await ent.ReleaseVehicleHoldAsync(unit.Id, null)).ok);
        }
    }

    [Fact]
    public async Task Loan_CannotSkipOrGoBack_AndQuoteIsApprovedOnce()
    {
        var (_, svc, ent, lead, model, conn) = await New();
        using (conn)
        {
            var id = await svc.CreateDealAsync(NewDeal(lead, model));
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.CreateLoanAsync(id, "TCB", 9_000_000_000m, 60, null, null));
            var loan = await ent.CreateLoanAsync(id, "TCB", 500_000_000m, 60, 0m, null);
            Assert.Equal(0m, loan.InterestRatePct);
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.TransitionLoanAsync(loan.Id, "Disbursed", null, null, null));
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.TransitionLoanAsync(loan.Id, null!, null, null, null));
            await ent.TransitionLoanAsync(loan.Id, "GuaranteeIssued", null, null, null);
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.TransitionLoanAsync(loan.Id, "Submitted", null, null, null));

            var q = await ent.CreateQuotationAsync(lead, model, 72_000_000m, 0m, null, null, null, null);
            await ent.ApproveQuotationAsync(q.Id, "QL");
            await Assert.ThrowsAsync<InvalidOperationException>(() => ent.ApproveQuotationAsync(q.Id, "QL"));
        }
    }
}

/// <summary>Bảng SQL thô phải tách theo showroom, và máy chủ tự kiểm PDI chứ không tin cờ trong yêu cầu.</summary>
public sealed class ShowroomTenantApiTests(ExportEndpointsTests.ShowroomAppFactory factory) : IClassFixture<ExportEndpointsTests.ShowroomAppFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<HttpResponseMessage> As(string? apiKey, HttpMethod method, string url, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (apiKey != null) req.Headers.Add("X-Api-Key", apiKey);
        if (body != null) req.Content = JsonContent.Create(body);
        return await _client.SendAsync(req);
    }

    [Theory]
    [InlineData("https://minishowroom-b4f4.onrender.com", true)]
    [InlineData("https://ke-la.onrender.com", false)]
    [InlineData("http://minishowroom-b4f4.onrender.com", false)]
    public async Task Cors_ChiNhanHostCuaApp(string origin, bool allowed)
    {
        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/healthz");
        req.Headers.Add("Origin", origin);
        using var res = await client.SendAsync(req);
        Assert.Equal(allowed, res.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task RawSqlTables_AndMediaBundles_StayInsideOneShowroom()
    {
        var reg = await (await _client.PostAsJsonAsync("/api/orgs/register", new { name = "Showroom khác" })).Content.ReadFromJsonAsync<JsonElement>();
        var key = reg.GetProperty("apiKey").GetString()!;

        async Task<JsonElement> Get(string? k, string url) => await (await As(k, HttpMethod.Get, url)).Content.ReadFromJsonAsync<JsonElement>();
        var mine = (await Get(null, "/api/v1/trade-in/appraisals")).GetProperty("items");
        Assert.True(mine.GetArrayLength() > 0);
        var id = mine[0].GetProperty("id").GetInt64();
        Assert.Equal(0, (await Get(key, "/api/v1/trade-in/appraisals")).GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await As(key, HttpMethod.Post, $"/api/v1/trade-in/appraisals/{id}/approve-offer", new { approvedOfferVnd = 1 })).StatusCode);
        Assert.Equal(0, (await Get(key, "/api/v1/vin-pnl/escrow")).GetProperty("items").GetArrayLength());

        var bundle = new { scopeKey = "handover:1", bundle = new { images = "/api/v1/media/x" } };
        Assert.Equal(HttpStatusCode.OK, (await As(null, HttpMethod.Put, "/api/v1/media-bundles", bundle)).StatusCode);
        Assert.Equal("/api/v1/media/x", (await Get(null, "/api/v1/media-bundles")).GetProperty("handover:1").GetProperty("images").GetString());
        Assert.False((await Get(key, "/api/v1/media-bundles")).TryGetProperty("handover:1", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await As(null, HttpMethod.Put, "/api/v1/media-bundles", new { scopeKey = "x", bundle = "sai" })).StatusCode);
    }

    [Fact]
    public async Task Delivery_AlwaysNeedsChecklist_EvenWhenClientTurnsGuardOff()
    {
        var deals = await _client.GetFromJsonAsync<JsonElement>("/api/v1/deals?status=1");
        var list = deals.ValueKind == JsonValueKind.Array ? deals : deals.GetProperty("items");
        foreach (var d in list.EnumerateArray())
        {
            var id = d.GetProperty("id").GetInt32();
            var check = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/deals/{id}");
            if (string.IsNullOrEmpty(check.GetProperty("vin").GetString())) continue;
            await _client.PostAsJsonAsync($"/api/v1/deals/{id}/action", new { to = 2, enforceChecklistGuard = false });
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var deal = await db.Deals.Include(x => x.HandoverChecklist).SingleAsync(x => x.Id == id);
            Assert.True(deal.Status != DealStatus.Delivered || deal.HandoverChecklist is { } hc && hc.GetBlockingReasons(deal).Count == 0);
        }
    }
}
