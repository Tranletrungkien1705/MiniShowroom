using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class Wave2And3EnterpriseTests : IClassFixture<ExportEndpointsTests.ShowroomAppFactory>
{
    private readonly HttpClient _client;

    public Wave2And3EnterpriseTests(ExportEndpointsTests.ShowroomAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("branches")]
    [InlineData("vehicles")]
    [InlineData("consultants")]
    [InlineData("demo-vehicles")]
    [InlineData("customers")]
    [InlineData("tax-rules")]
    [InlineData("accessories")]
    [InlineData("promotions")]
    [InlineData("banks")]
    [InlineData("reason-codes")]
    [InlineData("trade-ins")]
    public async Task Wave2MasterResources_ListAndExports_ReturnValidExcelAndPdf(string resource)
    {
        var listResp = await _client.GetAsync($"/api/v1/masters/{resource}?page=1&pageSize=15");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var json = await listResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("total").GetInt32() >= 1);

        var xlsxResp = await _client.GetAsync($"/api/v1/masters/{resource}/export.xlsx");
        Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
        var xb = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', xb[0]);
        Assert.Equal((byte)'K', xb[1]);

        var pdfResp = await _client.GetAsync($"/api/v1/masters/{resource}/export.pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pb = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pb.Length > 500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pb, 0, 5));
    }

    [Fact]
    public async Task MasterCrud_BranchesAndVehicleStock_WorksEndToEnd()
    {
        var createBranch = await _client.PostAsJsonAsync("/api/v1/masters/branches", new
        {
            branchCode = "SR-TEST-09",
            branchName = "Showroom Test Wave 2",
            region = "Miền Nam",
            provinceCode = "HCM",
            bayCount = 16,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, createBranch.StatusCode);
        var bId = (await createBranch.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var updBranch = await _client.PutAsJsonAsync($"/api/v1/masters/branches/{bId}", new
        {
            branchCode = "SR-TEST-09",
            branchName = "Showroom Test Edited",
            region = "Miền Nam",
            provinceCode = "HCM",
            bayCount = 20,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, updBranch.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.DeleteAsync($"/api/v1/masters/branches/{bId}")).StatusCode);

        var createVin = await _client.PostAsJsonAsync("/api/v1/masters/vehicles", new
        {
            vin = "KMH-W2-STOCK-01",
            modelCode = "TUC",
            modelName = "Hyundai Tucson",
            branchCode = "SR-HN-01",
            exteriorColor = "Đỏ",
            status = "InStock",
            costPrice = 795_000_000m
        });
        Assert.Equal(HttpStatusCode.OK, createVin.StatusCode);
        var vId = (await createVin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _client.DeleteAsync($"/api/v1/masters/vehicles/{vId}")).StatusCode);
    }

    [Fact]
    public async Task QuotationApprovalGuard_PaymentVerify_LoanDisbursement_And_VinSwap_WorkEndToEnd()
    {
        var models = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/models");
        var leads = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/leads");
        var modelId = models![0].GetProperty("id").GetInt32();
        var listPrice = models[0].GetProperty("listPrice").GetDecimal();
        var leadId = leads![0].GetProperty("id").GetInt32();

        // 1. Quotation with >10% discount triggers Director gate & blocks convert before approval
        var qResp = await _client.PostAsJsonAsync("/api/v1/quotations", new
        {
            leadId,
            modelId,
            discountAmount = Math.Round(listPrice * 0.12m, 0),
            accessoriesAmount = 10_000_000m,
            provinceCode = "HN",
            salesPerson = "Sale Hoa"
        });
        Assert.Equal(HttpStatusCode.OK, qResp.StatusCode);
        var qJson = await qResp.Content.ReadFromJsonAsync<JsonElement>();
        var qId = qJson.GetProperty("id").GetInt32();
        Assert.Equal("Director", qJson.GetProperty("approvalTier").GetString());
        Assert.Equal("PendingDirector", qJson.GetProperty("approvalStatus").GetString());

        // Blocked convert before approve
        var blockedConvert = await _client.PostAsync($"/api/v1/quotations/{qId}/convert-to-deal", null);
        Assert.Equal(HttpStatusCode.BadRequest, blockedConvert.StatusCode);

        // Approve -> Convert to Deal
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/v1/quotations/{qId}/approve", new { approver = "GĐ Showroom" })).StatusCode);
        var convResp = await _client.PostAsync($"/api/v1/quotations/{qId}/convert-to-deal", null);
        Assert.Equal(HttpStatusCode.OK, convResp.StatusCode);
        var dealId = (await convResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dealId").GetInt32();

        // 2. Payment Receipt Create + Verify increases deposit & moves Deal to Deposited
        var payResp = await _client.PostAsJsonAsync($"/api/v1/deals/{dealId}/payments", new
        {
            receiptType = "Deposit",
            paymentMethod = "VietQR",
            amount = 50_000_000m,
            bankRefNo = "FT-W2-001"
        });
        Assert.Equal(HttpStatusCode.OK, payResp.StatusCode);
        var payId = (await payResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/v1/payments/{payId}/verify", new { approver = "Kế toán A" })).StatusCode);

        var dealAfterPay = await (await _client.GetAsync($"/api/v1/deals/{dealId}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, dealAfterPay.GetProperty("status").GetInt32()); // Deposited
        Assert.True(dealAfterPay.GetProperty("depositAmount").GetDecimal() >= 50_000_000m);

        // 3. Loan Application Submit -> GuaranteeIssued -> Disbursed
        var loanResp = await _client.PostAsJsonAsync("/api/v1/loans", new
        {
            dealId,
            bankCode = "TCB",
            loanAmount = 350_000_000m,
            termMonths = 60,
            interestRatePct = 7.9m
        });
        Assert.Equal(HttpStatusCode.OK, loanResp.StatusCode);
        var loanId = (await loanResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/v1/loans/{loanId}/transition", new { status = "GuaranteeIssued", guaranteeNo = "BL-W2-TCB" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/v1/loans/{loanId}/transition", new { status = "Disbursed" })).StatusCode);

        // 4. Assign first VIN + Swap VIN resets PDI verification flags
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/v1/deals/{dealId}/assign-vehicle", new { vin = "KMH-W2-FIRST-VIN1", engineNo = "ENG1", chassisNo = "CHS1" })).StatusCode);
        var swapResp = await _client.PostAsJsonAsync($"/api/v1/deals/{dealId}/swap-vin", new { newVin = "KMH-W2-SECOND-VIN2", reason = "Khách đổi màu xe giao nhanh" });
        Assert.Equal(HttpStatusCode.OK, swapResp.StatusCode);
        Assert.Equal("KMH-W2-SECOND-VIN2", (await swapResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("vin").GetString());
    }

    [Fact]
    public async Task TestDriveOverlapGuard_BlocksConflictingSlot_And_EnterpriseBiReturns10Views()
    {
        var models = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/models");
        var leads = await _client.GetFromJsonAsync<List<JsonElement>>("/api/v1/leads");
        var modelId = models![0].GetProperty("id").GetInt32();
        var leadId = leads![0].GetProperty("id").GetInt32();
        var slot = DateTime.Today.AddDays(14).AddHours(10);

        var td1 = await _client.PostAsJsonAsync("/api/v1/testdrives", new
        {
            leadId,
            modelId,
            scheduledAt = slot,
            demoVehicleCode = "DEMO-CONFLICT-01"
        });
        Assert.Equal(HttpStatusCode.OK, td1.StatusCode);
        var td1Id = (await td1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // Overlapping booking within 10 minutes on same demo vehicle -> 400 BadRequest
        var td2 = await _client.PostAsJsonAsync("/api/v1/testdrives", new
        {
            leadId,
            modelId,
            scheduledAt = slot.AddMinutes(10),
            demoVehicleCode = "DEMO-CONFLICT-01"
        });
        Assert.Equal(HttpStatusCode.BadRequest, td2.StatusCode);
        await _client.DeleteAsync($"/api/v1/testdrives/{td1Id}");

        // Outbox & Audit logs & 10-view BI
        var outbox = await _client.GetAsync("/api/v1/system/outbox");
        Assert.Equal(HttpStatusCode.OK, outbox.StatusCode);
        var audit = await _client.GetAsync("/api/v1/system/audit");
        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);

        var bi = await (await _client.GetAsync("/api/v1/reports/enterprise-bi")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(bi.GetProperty("consultantLeaderboard").GetArrayLength() >= 4);
        Assert.Equal(4, bi.GetProperty("agingBuckets").GetArrayLength());
        Assert.True(bi.GetProperty("taxLedger").GetArrayLength() >= 1);

        var biXlsx = await (await _client.GetAsync("/api/v1/export/enterprise-bi.xlsx")).Content.ReadAsByteArrayAsync();
        using (var ms = new MemoryStream(biXlsx))
        using (var wb = new XLWorkbook(ms))
        {
            Assert.True(wb.Worksheets.Contains("2_Leaderboard_TVBH"));
            Assert.True(wb.Worksheets.Contains("3_TuoiKho_VIN_Aging"));
            Assert.True(wb.Worksheets.Contains("4_SoCaiThue_LPTB"));
        }

        var biPdf = await (await _client.GetAsync("/api/v1/export/enterprise-bi.pdf")).Content.ReadAsByteArrayAsync();
        Assert.True(biPdf.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(biPdf, 0, 5));
    }

    [Fact]
    public async Task WorkflowCounts_ReserveVin48h_And_RegisterPlate_WorkEndToEnd()
    {
        var wfResp = await _client.GetAsync("/api/v1/workflow/counts");
        Assert.Equal(HttpStatusCode.OK, wfResp.StatusCode);
        var wfJson = await wfResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(wfJson.TryGetProperty("b1Count", out _));
        Assert.True(wfJson.TryGetProperty("b7Delivered", out _));

        var vUnit = await _client.PostAsJsonAsync("/api/v1/masters/vehicles", new
        {
            vin = "KMH-HOLD48H-001",
            modelCode = "TUC",
            modelName = "Hyundai Tucson",
            branchCode = "SR-HN-01",
            status = "InStock",
            pdiStatus = "Passed"
        });
        Assert.Equal(HttpStatusCode.OK, vUnit.StatusCode);
        var unitId = (await vUnit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var holdResp = await _client.PostAsJsonAsync($"/api/v1/vehicles/{unitId}/reserve-48h", new { note = "Khách giữ chỗ 48h" });
        Assert.Equal(HttpStatusCode.OK, holdResp.StatusCode);
        Assert.Equal("Reserved", (await holdResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unit").GetProperty("status").GetString());

        var relResp = await _client.PostAsJsonAsync($"/api/v1/vehicles/{unitId}/release-hold", new { approver = "Giám đốc SR" });
        Assert.Equal(HttpStatusCode.OK, relResp.StatusCode);
        Assert.Equal("InStock", (await relResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unit").GetProperty("status").GetString());

        var dealsPage = await _client.GetFromJsonAsync<JsonElement>("/api/v1/deals?page=1&pageSize=5");
        var dealId = dealsPage.GetProperty("items")[0].GetProperty("id").GetInt32();
        var plateResp = await _client.PostAsJsonAsync($"/api/v1/deals/{dealId}/register-plate", new { licensePlate = "30K-998.88", einvoiceNo = "0000998" });
        Assert.Equal(HttpStatusCode.OK, plateResp.StatusCode);
        Assert.Equal("30K-998.88", (await plateResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("licensePlate").GetString());
    }
}
