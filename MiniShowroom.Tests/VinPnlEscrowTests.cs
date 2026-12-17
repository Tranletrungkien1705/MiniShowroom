using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class VinPnlEscrowTests : IClassFixture<ExportEndpointsTests.ShowroomAppFactory>
{
    private readonly HttpClient _client;

    public VinPnlEscrowTests(ExportEndpointsTests.ShowroomAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SummaryAndUnits_SeedAtLeast10Vins_ComputeExactWaterfall_AndFilterCorrectly()
    {
        var summaryRes = await _client.GetAsync("/api/v1/vin-pnl/summary");
        Assert.Equal(HttpStatusCode.OK, summaryRes.StatusCode);
        var summary = await summaryRes.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(summary.GetProperty("totalUnits").GetInt32() >= 10);
        Assert.True(summary.GetProperty("negativeMarginCount").GetInt32() >= 2);
        Assert.True(summary.GetProperty("floorplanOverdueCount").GetInt32() >= 3);
        Assert.True(summary.GetProperty("totalFloorplanInterestVnd").GetInt64() > 0);
        Assert.True(summary.GetProperty("escrowTotalCount").GetInt32() >= 8);
        Assert.True(summary.GetProperty("totalEscrowDisbursedVnd").GetInt64() > 0);

        var unitsPayload = await _client.GetFromJsonAsync<JsonElement>("/api/v1/vin-pnl/units");
        var units = unitsPayload.GetProperty("items");
        Assert.True(units.GetArrayLength() >= 10);

        var vins = new List<string>();
        foreach (var u in units.EnumerateArray())
        {
            var vin = u.GetProperty("vin").GetString()!;
            vins.Add(vin);

            var selling = u.GetProperty("sellingPriceVnd").GetInt64();
            var cif = u.GetProperty("cifCostVnd").GetInt64();
            var freight = u.GetProperty("freightPdiVnd").GetInt64();
            var fpInt = u.GetProperty("floorplanInterestVnd").GetInt64();
            var freeAcc = u.GetProperty("freeAccessoriesVnd").GetInt64();
            var promo = u.GetProperty("promoDiscountVnd").GetInt64();
            var comm = u.GetProperty("salesCommissionVnd").GetInt64();
            var oem = u.GetProperty("oemRebateVnd").GetInt64();
            var fi = u.GetProperty("fiInsuranceKickbackVnd").GetInt64();

            var expectedGross = selling - cif - freight;
            var expectedNet = expectedGross - promo - freeAcc - fpInt - comm + oem + fi;
            Assert.Equal(expectedGross, u.GetProperty("grossMarginVnd").GetInt64());
            Assert.Equal(expectedNet, u.GetProperty("netUnitProfitVnd").GetInt64());
            Assert.Equal(expectedNet < 0, u.GetProperty("negativeMarginWarning").GetBoolean());

            var days = u.GetProperty("floorplanDaysInStock").GetInt32();
            var grace = u.GetProperty("floorplanGraceDays").GetInt32();
            Assert.Equal(days > grace, u.GetProperty("floorplanOverdueAlert").GetBoolean());
        }

        Assert.Contains(vins, v => v.StartsWith("RLH", StringComparison.Ordinal));
        Assert.Contains(vins, v => v.StartsWith("KMH", StringComparison.Ordinal));
        Assert.Contains(vins, v => v.StartsWith("MHF", StringComparison.Ordinal));

        // Filter onlyRisk=true returns only NegativeMarginWarning || FloorplanOverdueAlert
        var riskPayload = await _client.GetFromJsonAsync<JsonElement>("/api/v1/vin-pnl/units?onlyRisk=true");
        var riskItems = riskPayload.GetProperty("items");
        Assert.True(riskItems.GetArrayLength() >= 3);
        foreach (var u in riskItems.EnumerateArray())
        {
            Assert.True(
                u.GetProperty("negativeMarginWarning").GetBoolean()
                || u.GetProperty("floorplanOverdueAlert").GetBoolean());
        }

        // Filter by model code & search query
        var modelPayload = await _client.GetFromJsonAsync<JsonElement>("/api/v1/vin-pnl/units?model=TUC-20S&q=KMH");
        Assert.Equal(1, modelPayload.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task SimulateMargin_EnforcesNegativeMarginFloorGuard_AndReturnsWaterfall()
    {
        // Pick healthy Tucson VIN (KMHJC81DBRU204811)
        var safeRes = await _client.PostAsJsonAsync("/api/v1/vin-pnl/simulate-margin", new
        {
            vin = "KMHJC81DBRU204811",
            proposedDiscountVnd = 10_000_000L,
            proposedFreeAccessoriesVnd = 5_000_000L,
            extraFloorplanDays = 0
        });
        Assert.Equal(HttpStatusCode.OK, safeRes.StatusCode);
        var safeBody = await safeRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(safeBody.GetProperty("blockedByMarginFloor").GetBoolean());
        Assert.False(safeBody.GetProperty("negativeMarginWarning").GetBoolean());
        Assert.True(safeBody.GetProperty("simulated").GetProperty("netUnitProfitVnd").GetInt64() > 20_000_000L);
        Assert.True(safeBody.GetProperty("waterfallSteps").GetArrayLength() >= 10);

        // Now simulate heavy discount + free accessories + extra floorplan days -> must block!
        var blockedRes = await _client.PostAsJsonAsync("/api/v1/vin-pnl/simulate-margin", new
        {
            vin = "KMHJC81DBRU204811",
            proposedDiscountVnd = 75_000_000L,
            proposedFreeAccessoriesVnd = 25_000_000L,
            extraFloorplanDays = 30
        });
        Assert.Equal(HttpStatusCode.OK, blockedRes.StatusCode);
        var blockedBody = await blockedRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(blockedBody.GetProperty("blockedByMarginFloor").GetBoolean());
        Assert.True(blockedBody.GetProperty("negativeMarginWarning").GetBoolean());
        Assert.True(blockedBody.GetProperty("simulated").GetProperty("netUnitProfitVnd").GetInt64() < 0);
        Assert.True(blockedBody.GetProperty("deltaProfitVnd").GetInt64() < 0);
        Assert.Contains("CHẶN BÁN LỖ", blockedBody.GetProperty("approvalLevelRequired").GetString()!);
    }

    [Fact]
    public async Task EscrowWorkflow_AdvancesAllSteps_RecordsAuditDiff_AndSupportsBatchDisburse()
    {
        var listRes = await _client.GetFromJsonAsync<JsonElement>("/api/v1/vin-pnl/escrow");
        var deals = listRes.GetProperty("items");
        Assert.True(deals.GetArrayLength() >= 8);

        var bankNames = deals.EnumerateArray().Select(d => d.GetProperty("bankName").GetString()!).ToHashSet();
        Assert.Contains("Techcombank", bankNames);
        Assert.Contains("VPBank", bankNames);
        Assert.Contains("VIB", bankNames);
        Assert.Contains("TPBank", bankNames);

        // Pick a PendingDocs deal and advance all 3 transitions: PendingDocs -> CavetSubmitted -> BankApproved -> Disbursed
        var pendingDeal = deals.EnumerateArray().First(d => d.GetProperty("escrowDisbursementStatus").GetString() == "PendingDocs");
        var dealId = pendingDeal.GetProperty("id").GetInt64();

        var step1Res = await _client.PostAsJsonAsync($"/api/v1/vin-pnl/escrow/{dealId}/advance-disbursement", new
        {
            actor = "Kế toán F&I Hà",
            note = "Đã nộp giấy hẹn cà vẹt bản gốc cho ngân hàng"
        });
        Assert.Equal(HttpStatusCode.OK, step1Res.StatusCode);
        var step1 = await step1Res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("PendingDocs", step1.GetProperty("before").GetProperty("escrowDisbursementStatus").GetString());
        Assert.Equal("CavetSubmitted", step1.GetProperty("after").GetProperty("escrowDisbursementStatus").GetString());
        Assert.Equal("CavetSubmitted", step1.GetProperty("deal").GetProperty("escrowDisbursementStatus").GetString());

        var step2Res = await _client.PostAsJsonAsync($"/api/v1/vin-pnl/escrow/{dealId}/advance-disbursement", new { insuranceLinked = true });
        Assert.Equal(HttpStatusCode.OK, step2Res.StatusCode);
        var step2 = await step2Res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("BankApproved", step2.GetProperty("deal").GetProperty("escrowDisbursementStatus").GetString());
        Assert.True(step2.GetProperty("deal").GetProperty("insuranceLinked").GetBoolean());

        var step3Res = await _client.PostAsJsonAsync($"/api/v1/vin-pnl/escrow/{dealId}/advance-disbursement", new { });
        Assert.Equal(HttpStatusCode.OK, step3Res.StatusCode);
        var step3 = await step3Res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Disbursed", step3.GetProperty("deal").GetProperty("escrowDisbursementStatus").GetString());
        Assert.False(step3.GetProperty("deal").GetProperty("canAdvance").GetBoolean());

        // Advancing again after Disbursed returns 400 BadRequest
        var step4Res = await _client.PostAsJsonAsync($"/api/v1/vin-pnl/escrow/{dealId}/advance-disbursement", new { });
        Assert.Equal(HttpStatusCode.BadRequest, step4Res.StatusCode);

        // Verify audit trail has all 3 recorded before/after diffs + baseline
        var auditRes = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/vin-pnl/escrow/{dealId}/audit");
        var entries = auditRes.GetProperty("entries");
        Assert.True(entries.GetArrayLength() >= 4);
        Assert.Equal("BankApproved", entries[0].GetProperty("before").GetProperty("escrowDisbursementStatus").GetString());
        Assert.Equal("Disbursed", entries[0].GetProperty("after").GetProperty("escrowDisbursementStatus").GetString());

        // Batch disburse remaining non-disbursed deals (pick 2)
        var freshList = await _client.GetFromJsonAsync<JsonElement>("/api/v1/vin-pnl/escrow");
        var batchTargets = freshList.GetProperty("items")
            .EnumerateArray()
            .Where(d => d.GetProperty("escrowDisbursementStatus").GetString() != "Disbursed")
            .Take(2)
            .Select(d => d.GetProperty("id").GetInt64())
            .ToList();
        Assert.Equal(2, batchTargets.Count);

        var batchRes = await _client.PostAsJsonAsync("/api/v1/vin-pnl/escrow/batch-disburse", new
        {
            ids = batchTargets,
            actor = "Giám đốc Tài chính",
            note = "Đối soát giải ngân đợt chiều"
        });
        Assert.Equal(HttpStatusCode.OK, batchRes.StatusCode);
        var batchBody = await batchRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, batchBody.GetProperty("updatedCount").GetInt32());
        Assert.True(batchBody.GetProperty("totalDisbursedVnd").GetInt64() > 0);
        Assert.Equal(2, batchBody.GetProperty("auditEntries").GetArrayLength());
    }
}
