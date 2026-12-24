using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;
using MiniShowroom.Services;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class ProTierUpgradeTests : IClassFixture<ExportEndpointsTests.ShowroomAppFactory>
{
    private readonly HttpClient _client;

    public ProTierUpgradeTests(ExportEndpointsTests.ShowroomAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static (AppDbContext db, IShowroomService svc, SqliteConnection conn) NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        db.Database.EnsureCreated();
        return (db, new ShowroomService(db, new DummyHttpFactory()), conn);
    }

    private sealed class DummyHttpFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FailHandler());
        private sealed class FailHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
                => throw new HttpRequestException("stub: no network");
        }
    }

    private sealed class CaptureHttpFactory(List<string> bodies) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(bodies));
        private sealed class Handler(List<string> bodies) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
            {
                bodies.Add(await r.Content!.ReadAsStringAsync(c));
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"code\":\"BH-01\"}", System.Text.Encoding.UTF8, "application/json") };
            }
        }
    }

    [Fact]
    public async Task OutboxRetry_SendsRealPayload_AndNeverTwice()
    {
        var (db, svc, conn) = NewSvc();
        using (conn)
        {
            var org = TenantContext.DefaultOrgId;
            var lead = new Lead { OrgId = org, Code = "LD-R1", Name = "Khách A", Phone = "0900000001" };
            var model = new VehicleModel { OrgId = org, Code = "TUCSON", Name = "Tucson", ListPrice = 900m };
            var deal = new Deal { OrgId = org, Code = "DL-R1", Lead = lead, Model = model, BuyerName = "Khách A", BuyerPhone = "0900000001", Vin = "VIN-R1", Price = 900m };
            db.Deals.Add(deal);
            await db.SaveChangesAsync();
            var ok = new IntegrationOutbox { OrgId = org, EventNo = "EV-1", DealId = deal.Id, DealCode = deal.Code, TargetService = "MiniInsurance", Endpoint = "/api/ext/auto-policy", Status = "Failed" };
            var unknown = new IntegrationOutbox { OrgId = org, EventNo = "EV-2", DealId = deal.Id, DealCode = deal.Code, TargetService = "QinvoiceLite", Endpoint = "/x", Status = "Failed" };
            db.IntegrationOutboxes.AddRange(ok, unknown);
            await db.SaveChangesAsync();

            var bodies = new List<string>();
            var ent = new EnterpriseShowroomService(db, new TenantContext { OrgId = org }, svc, new CaptureHttpFactory(bodies));
            Assert.Equal("Sent", (await ent.RetryOutboxAsync(ok.Id))!.Status);
            Assert.Contains("VIN-R1", bodies.Single());
            Assert.Equal("BH-01", deal.InsurancePolicyCode);
            await ent.RetryOutboxAsync(ok.Id);
            Assert.Single(bodies);
            Assert.Equal("Failed", (await ent.RetryOutboxAsync(unknown.Id))!.Status);
            Assert.Single(bodies);
        }
    }

    // ───────────────────────── VN 2026 Tax & Loan Engine ─────────────────────────

    [Fact]
    public void TaxAndLoanService_Applies2026Lptb_PlateFee_And_VatExtractionCorrectly()
    {
        // Hà Nội 12% LPTB + 20tr biển số; Tucson 940tr (đã gồm VAT)
        var hn = TaxAndLoanService.CalculateRollingCost(940_000_000m, 0m, 0m, "HN", "Xăng", "C-SUV", 5, includePhysicalInsurance: false);
        Assert.Equal(TaxAndLoanService.ExtractVatFromInclusive(940_000_000m), hn.ExtractedVat);
        Assert.Equal(Math.Round(940_000_000m * 0.12m, 0), hn.RegistrationFee);
        Assert.Equal(20_000_000m, hn.PlateFee);
        // Không cộng trùng VAT: TotalRolling = 940tr + 112.8tr + 20tr + 0.34tr + 1.56tr + 0.4807tr
        Assert.True(hn.TotalRollingPayable < 1_080_000_000m);

        // TP.HCM 10% LPTB + 20tr biển số
        var hcm = TaxAndLoanService.CalculateRollingCost(940_000_000m, 0m, 0m, "HCM", "Xăng", "C-SUV", 5, includePhysicalInsurance: false);
        Assert.Equal(94_000_000m, hcm.RegistrationFee);
        Assert.Equal(20_000_000m, hcm.PlateFee);

        // Xe điện BEV IONIQ 5: 0% LPTB theo NĐ 51/2025/NĐ-CP tại Hà Nội
        var bev = TaxAndLoanService.CalculateRollingCost(1_450_000_000m, 0m, 0m, "HN", "Điện", "EV-SUV", 5, includePhysicalInsurance: false);
        Assert.True(bev.IsElectricBev);
        Assert.Equal(0m, bev.RegistrationFee);
        Assert.Equal(20_000_000m, bev.PlateFee);

        // Khu vực II (Hải Phòng 12%, biển 1tr) & Khu vực III (huyện 10%, biển 200k)
        var hp = TaxAndLoanService.CalculateRollingCost(500_000_000m, 0m, 0m, "HP", "Xăng");
        Assert.Equal(60_000_000m, hp.RegistrationFee);
        Assert.Equal(1_000_000m, hp.PlateFee);

        var zone3 = TaxAndLoanService.CalculateRollingCost(500_000_000m, 0m, 0m, "ZONE3_10", "Xăng");
        Assert.Equal(50_000_000m, zone3.RegistrationFee);
        Assert.Equal(200_000m, zone3.PlateFee);
    }

    [Fact]
    public void LoanSimulator_GeneratesCompleteAnnuityAndReducingSchedules()
    {
        var sim = TaxAndLoanService.SimulateLoan(new LoanSimulationRequest
        {
            ListPrice = 1_000_000_000m,
            Discount = 0m,
            ProvinceCode = "HCM",
            FuelType = "Xăng",
            DownPaymentMode = "percent",
            DownPaymentPercent = 20m,
            BankCode = "TCB",
            AnnualInterestRate = 8.4m,
            TermMonths = 60
        });

        Assert.Equal(200_000_000m, sim.DownPaymentAmount);
        Assert.Equal(800_000_000m, sim.LoanAmount);
        Assert.Equal(60, sim.ReducingSchedule.Count);
        Assert.Equal(60, sim.AnnuitySchedule.Count);
        Assert.Equal(0m, sim.ReducingSchedule[^1].ClosingBalance);
        Assert.Equal(0m, sim.AnnuitySchedule[^1].ClosingBalance);
        Assert.True(sim.FirstMonthReducingPayment > sim.LastMonthReducingPayment);
        Assert.True(sim.TotalInterestReducing < sim.TotalInterestAnnuity);
    }

    // ───────────────────────── 7-Stage Funnel State Machine & Handover Guard ─────────────────────────

    [Fact]
    public async Task FunnelStateMachine_EnforcesValidTransitions_ReasonOnLost_And_HandoverChecklistGuard()
    {
        var (db, svc, conn) = NewSvc();
        using (conn)
        {
            var mid = await svc.CreateModelAsync(new VehicleModel { Code = "TUC", Name = "Tucson", ListPrice = 940_000_000m, FuelType = "Xăng", CostPrice = 800_000_000m });
            var lid = await svc.CreateLeadAsync(new Lead { Name = "Khách Funnel", Phone = "0911223344", ModelId = mid });

            // Cannot jump directly from WalkIn -> HandoverCompleted
            var (jumpOk, jumpMsg, _) = await svc.TransitionFunnelAsync(lid, ShowroomFunnelStage.HandoverCompleted);
            Assert.False(jumpOk);
            Assert.Contains("Không thể chuyển phễu", jumpMsg);

            // Cannot mark Lost without reason
            var (lostNoReason, msgLost, _) = await svc.TransitionFunnelAsync(lid, ShowroomFunnelStage.Lost, "");
            Assert.False(lostNoReason);
            Assert.Contains("lý do", msgLost);

            // Book and complete Test Drive
            var tdId = await svc.BookTestDriveAsync(new TestDrive { LeadId = lid, ModelId = mid });
            await svc.SetTestDriveStatusAsync(tdId, TestDriveStatus.Done);

            // Create Deal with deposit > 0 and deposit it
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000m, DepositAmount = 50_000_000m });
            var (depOk, _) = await svc.DealActionAsync(did, DealStatus.Deposited);
            Assert.True(depOk);

            // Assign VIN
            await svc.AssignVehicleAsync(did, "KMH12345678901234", "ENG01", "CHS01", "Đen", "30A-999.99");

            // Attempt strict handover BEFORE PDI checklist -> BLOCKED
            var (prematureOk, prematureMsg, _) = await svc.CompleteHandoverAsync(did);
            Assert.False(prematureOk);
            Assert.Contains("PDI", prematureMsg);

            // Complete all 12 PDI items + clearances + e-invoice + customer sign-off
            var items = HandoverChecklist.CreateDefaultPdiItems();
            items.ForEach(i => i.Checked = true);
            var (saveOk, _, _, _) = await svc.SaveHandoverChecklistAsync(did, new HandoverChecklistUpdateReq
            {
                VinVerified = true,
                EngineNoVerified = true,
                ChassisNoVerified = true,
                PdiItems = items,
                PdiInspector = "KTV Minh",
                DepositCleared = true,
                BankDisbursementCleared = true,
                EinvoiceNo = "TT78-TEST-001",
                EinvoiceIssued = true,
                AccessoriesVerified = true,
                CustomerSignOffName = "Khách Funnel"
            });
            Assert.True(saveOk);

            // Now complete handover -> SUCCEEDS
            var (handoverOk, _, completedDeal) = await svc.CompleteHandoverAsync(did);
            Assert.True(handoverOk);
            Assert.Equal(DealStatus.Delivered, completedDeal!.Status);
            Assert.Equal(ShowroomFunnelStage.HandoverCompleted, completedDeal.FunnelStage);
        }
    }

    // ───────────────────────── HTTP CRUD, Pagination, Org Switcher, BI & Exports ─────────────────────────

    [Fact]
    public async Task Pagination_And_BackwardCompatibility_WorksForModelsLeadsDealsTestDrives()
    {
        // Backward compatible array responses without ?page=
        var modelsArr = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/models");
        var dealsArr = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/deals");
        var leadsArr = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/leads");
        var tdsArr = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/testdrives");
        Assert.NotNull(modelsArr);
        Assert.NotNull(dealsArr);
        Assert.NotNull(leadsArr);
        Assert.NotNull(tdsArr);

        // Paginated envelope when ?page= is passed (18 seeded leads -> pageSize=15 => page 1 has 15, page 2 has 3)
        var page1 = await _client.GetFromJsonAsync<JsonElement>("/api/v1/leads?page=1&pageSize=15");
        Assert.Equal(15, page1.GetProperty("items").GetArrayLength());
        Assert.True(page1.GetProperty("total").GetInt32() >= 18);
        Assert.Equal(1, page1.GetProperty("page").GetInt32());
        Assert.Equal(15, page1.GetProperty("pageSize").GetInt32());
        Assert.True(page1.GetProperty("totalPages").GetInt32() >= 2);
    }

    [Fact]
    public async Task FullCrud_WorksAcrossModelsLeadsTestDrivesAndDeals()
    {
        // Create & Update & Delete Model
        var mRes = await _client.PostAsJsonAsync("/api/v1/models", new { name = "Test Car Pro", code = "TCPRO", listPrice = 700_000_000m, fuelType = "Xăng" });
        mRes.EnsureSuccessStatusCode();
        var mId = (await mRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var mUpd = await _client.PutAsJsonAsync($"/api/v1/models/{mId}", new { name = "Test Car Pro Updated", code = "TCPRO", listPrice = 720_000_000m, fuelType = "Hybrid" });
        Assert.Equal(HttpStatusCode.OK, mUpd.StatusCode);

        // Create & Update Lead
        var lRes = await _client.PostAsJsonAsync("/api/v1/leads", new { name = "Lead CRUD", phone = "0999888777", modelId = mId, source = 0 });
        lRes.EnsureSuccessStatusCode();
        var lId = (await lRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var lUpd = await _client.PutAsJsonAsync($"/api/v1/leads/{lId}", new { name = "Lead CRUD Edit", phone = "0999888777", modelId = mId, source = 1, provinceCode = "HCM" });
        Assert.Equal(HttpStatusCode.OK, lUpd.StatusCode);

        // Create, Update, Delete TestDrive
        var tdRes = await _client.PostAsJsonAsync("/api/v1/testdrives", new { leadId = lId, modelId = mId, note = "Test" });
        tdRes.EnsureSuccessStatusCode();
        var tdId = (await tdRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var tdUpd = await _client.PutAsJsonAsync($"/api/v1/testdrives/{tdId}", new { modelId = mId, scheduledAt = DateTime.Now.AddDays(2), status = 1, driverLicenseNo = "GPLX-01" });
        Assert.Equal(HttpStatusCode.OK, tdUpd.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.DeleteAsync($"/api/v1/testdrives/{tdId}")).StatusCode);

        // Create, Update, Delete Deal
        var dRes = await _client.PostAsJsonAsync("/api/v1/deals", new { leadId = lId, modelId = mId, price = 720_000_000m, discount = 10_000_000m, depositAmount = 20_000_000m, provinceCode = "HN" });
        dRes.EnsureSuccessStatusCode();
        var dId = (await dRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var dUpd = await _client.PutAsJsonAsync($"/api/v1/deals/{dId}", new { price = 720_000_000m, discount = 20_000_000m, depositAmount = 30_000_000m, paymentMethod = 0 });
        Assert.Equal(HttpStatusCode.OK, dUpd.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.DeleteAsync($"/api/v1/deals/{dId}")).StatusCode);

        // Cleanup Lead and Model
        Assert.Equal(HttpStatusCode.OK, (await _client.DeleteAsync($"/api/v1/leads/{lId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.DeleteAsync($"/api/v1/models/{mId}")).StatusCode);
    }

    [Fact]
    public async Task ConversionFunnelExports_And_CalculatorExports_ReturnValidExcelAndPdf()
    {
        var biJson = await _client.GetAsync("/api/v1/reports/conversion-funnel");
        Assert.Equal(HttpStatusCode.OK, biJson.StatusCode);

        var biXlsx = await _client.GetAsync("/api/v1/export/conversion-funnel.xlsx");
        Assert.Equal(HttpStatusCode.OK, biXlsx.StatusCode);
        var xBytes = await biXlsx.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', xBytes[0]);
        Assert.Equal((byte)'K', xBytes[1]);
        using (var ms = new MemoryStream(xBytes))
        using (var wb = new XLWorkbook(ms))
        {
            Assert.True(wb.TryGetWorksheet("TongQuan_Funnel", out _));
            Assert.True(wb.TryGetWorksheet("NguonLead_ROI", out _));
        }

        var biPdf = await _client.GetAsync("/api/v1/export/conversion-funnel.pdf");
        Assert.Equal(HttpStatusCode.OK, biPdf.StatusCode);
        var pBytes = await biPdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pBytes, 0, 5));

        var calcPdf = await _client.GetAsync("/api/v1/export/calculator-quote.pdf?ListPrice=940000000&ProvinceCode=HN&TermMonths=60");
        Assert.Equal(HttpStatusCode.OK, calcPdf.StatusCode);
        var cpBytes = await calcPdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(cpBytes, 0, 5));
    }

    [Fact]
    public async Task LegacyStaticHtmlAndRazorAreRemoved_And_SpaAndFaviconWork()
    {
        var root = await _client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        var html = await root.Content.ReadAsStringAsync();
        Assert.Contains("<div id=\"root\">", html);
        Assert.DoesNotContain("idoc" + "Net", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("e" + "Core", html, StringComparison.OrdinalIgnoreCase);

        var fav = await _client.GetAsync("/favicon.ico");
        Assert.Equal(HttpStatusCode.OK, fav.StatusCode);

        // giao-xe.html deleted -> returns 404 NotFound (no legacy static HTML)
        var oldGiaoXe = await _client.GetAsync("/giao-xe.html");
        Assert.Equal(HttpStatusCode.NotFound, oldGiaoXe.StatusCode);

        // Legacy Razor routes (/Legacy, /Lead) now fall back to React SPA shell instead of Razor views
        var legacyRoute = await _client.GetStringAsync("/Legacy");
        Assert.Contains("<div id=\"root\">", legacyRoute);
    }

    [Fact]
    public async Task OrgSwitcher_RegistersSwitchesAndIsolatesTenantData()
    {
        var reg = await _client.PostAsJsonAsync("/api/orgs/register", new { name = "Showroom Sài Gòn 3S" });
        reg.EnsureSuccessStatusCode();
        var regBody = await reg.Content.ReadFromJsonAsync<JsonElement>();
        var newApiKey = regBody.GetProperty("apiKey").GetString()!;

        var sw = await _client.PostAsJsonAsync("/api/v1/orgs/switch", new { apiKey = newApiKey });
        Assert.Equal(HttpStatusCode.OK, sw.StatusCode);

        // Request with X-Api-Key of new org sees empty isolated tenant (0 seeded models)
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/models");
        req.Headers.Add("X-Api-Key", newApiKey);
        var modelsRes = await _client.SendAsync(req);
        modelsRes.EnsureSuccessStatusCode();
        var tenantModels = await modelsRes.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.Empty(tenantModels!);

        var reset = await _client.PostAsync("/api/v1/orgs/reset", null);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
    }

    [Fact]
    public async Task Orgs_NonAdmin_CannotSeeKeysNorSwitchById()
    {
        using var factory = new ShowroomPlatformWebFactory();
        using var staff = factory.CreateRoleClient("Lễ tân");
        var orgs = await staff.GetFromJsonAsync<JsonElement>("/api/v1/orgs");
        Assert.Equal(JsonValueKind.Null, orgs.GetProperty("currentApiKey").ValueKind);
        Assert.All(orgs.GetProperty("items").EnumerateArray(), o => Assert.Equal(JsonValueKind.Null, o.GetProperty("apiKey").ValueKind));
        var orgId = orgs.GetProperty("currentOrgId").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("/api/v1/orgs/switch", new { orgId })).StatusCode);
        using var admin = factory.CreateRoleClient("Admin");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/v1/orgs/switch", new { orgId })).StatusCode);
    }

    [Fact]
    public async Task HandoverApi_ReturnsPdiChecklistAndTt78XmlPreview()
    {
        var list = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/handovers");
        Assert.NotNull(list);
        Assert.NotEmpty(list!);
        var dealId = list![0].GetProperty("dealId").GetInt32();

        var detail = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/deals/{dealId}/handover");
        Assert.Equal(12, detail.GetProperty("pdiItems").GetArrayLength());
        var xml = detail.GetProperty("einvoiceXmlPreview").GetString()!;
        Assert.Contains("<HDon", xml);
        Assert.Contains("<TgTTTBChu>", xml);
    }
}
