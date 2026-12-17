using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class DomainWorkflowE2ETests : IClassFixture<ShowroomPlatformWebFactory>
{
    private readonly ShowroomPlatformWebFactory _factory;

    public DomainWorkflowE2ETests(ShowroomPlatformWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task WalkInReception_TestDriveSchedule_Feedback_QuoteConvert_Media_And_Export_EndToEnd()
    {
        // 0. Unauthenticated guest must receive 401 on protected mutating/API routes
        using var guest = _factory.CreateClient();
        var guestLeadResp = await guest.PostAsJsonAsync("/api/v1/leads", new
        {
            name = "Guest Probe",
            phone = "0900000000"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, guestLeadResp.StatusCode);

        var guestUploadResp = await guest.PostAsJsonAsync("/api/v1/media/upload", new
        {
            ownerType = "lead",
            ownerId = "1",
            fileName = "pixel.png",
            dataUrl = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="
        });
        Assert.Equal(HttpStatusCode.Unauthorized, guestUploadResp.StatusCode);

        // Authenticated TVBH / Admin client
        using var client = _factory.CreateRoleClient("Admin", "TVBH", "QL Showroom");

        var models = await client.GetFromJsonAsync<List<JsonElement>>("/api/v1/models");
        Assert.NotNull(models);
        Assert.NotEmpty(models);
        var modelId = models[0].GetProperty("id").GetInt32();

        // 1. Walk-in Reception (create lead from showroom walk-in)
        var uniquePhone = $"09{Random.Shared.Next(10000000, 99999999)}";
        var createLeadResp = await client.PostAsJsonAsync("/api/v1/leads", new
        {
            name = "Nguyễn Văn An (Walk-in E2E)",
            phone = uniquePhone,
            email = "an.walkin@minishowroom.vn",
            provinceCode = "HN",
            source = 0,
            modelId,
            salesPerson = "TVBH E2E",
            note = "Khách đến trực tiếp showroom xem xe"
        });
        Assert.Equal(HttpStatusCode.OK, createLeadResp.StatusCode);
        var leadId = (await createLeadResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.True(leadId > 0);

        // 2. Test Drive Schedule
        var scheduledAt = DateTime.UtcNow.AddDays(6).AddHours(4);
        var bookTdResp = await client.PostAsJsonAsync("/api/v1/testdrives", new
        {
            leadId,
            modelId,
            scheduledAt,
            driverLicenseNo = "B2-790123456",
            salesPerson = "TVBH E2E",
            note = "Lịch lái thử tuyến đại lộ"
        });
        Assert.Equal(HttpStatusCode.OK, bookTdResp.StatusCode);
        var tdId = (await bookTdResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.True(tdId > 0);

        // 3. Complete Test Drive with Feedback Score & ODO readings
        var updateTdResp = await client.PutAsJsonAsync($"/api/v1/testdrives/{tdId}", new
        {
            modelId,
            scheduledAt,
            status = 1,
            driverLicenseNo = "B2-790123456",
            salesPerson = "TVBH E2E",
            odoStart = 1250,
            odoEnd = 1272,
            feedbackScore = 5,
            note = "Khách đánh giá 5/5 sao, muốn lập báo giá ngay"
        });
        Assert.Equal(HttpStatusCode.OK, updateTdResp.StatusCode);

        var leadDetail = await client.GetFromJsonAsync<JsonElement>($"/api/v1/leads/{leadId}");
        var tds = leadDetail.GetProperty("testDrives").EnumerateArray().ToList();
        Assert.Contains(tds, t => t.GetProperty("id").GetInt32() == tdId
            && t.GetProperty("status").GetInt32() == 1
            && t.GetProperty("feedbackScore").GetInt32() == 5);

        // 4. Create Quotation -> Send -> Convert to Deal
        var quoteResp = await client.PostAsJsonAsync("/api/v1/quotations", new
        {
            leadId,
            modelId,
            discountAmount = 5_000_000m,
            accessoriesAmount = 12_000_000m,
            provinceCode = "HN",
            salesPerson = "TVBH E2E",
            note = "Báo giá sau lái thử E2E"
        });
        Assert.Equal(HttpStatusCode.OK, quoteResp.StatusCode);
        var quoteJson = await quoteResp.Content.ReadFromJsonAsync<JsonElement>();
        var quoteId = quoteJson.GetProperty("id").GetInt32();
        var approvalStatus = quoteJson.GetProperty("approvalStatus").GetString();
        if (approvalStatus != "AutoApproved" && approvalStatus != "Approved")
        {
            var approveResp = await client.PostAsJsonAsync($"/api/v1/quotations/{quoteId}/approve", new { approver = "QL Showroom E2E" });
            Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        }

        var sendResp = await client.PostAsync($"/api/v1/quotations/{quoteId}/send", null);
        Assert.Equal(HttpStatusCode.OK, sendResp.StatusCode);

        var convertResp = await client.PostAsync($"/api/v1/quotations/{quoteId}/convert-to-deal", null);
        Assert.Equal(HttpStatusCode.OK, convertResp.StatusCode);
        var convertJson = await convertResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(convertJson.GetProperty("ok").GetBoolean());
        var dealId = convertJson.GetProperty("dealId").GetInt32();
        Assert.True(dealId > 0);

        // 5. Media Upload & Public Asset Read
        const string pngDataUrl = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";
        var uploadResp = await client.PostAsJsonAsync("/api/v1/media/upload", new
        {
            ownerType = "deal",
            ownerId = dealId.ToString(),
            fileName = "handover-e2e.png",
            dataUrl = pngDataUrl
        });
        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
        var mediaUrl = (await uploadResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString();
        Assert.False(string.IsNullOrWhiteSpace(mediaUrl));

        var fetchMediaResp = await guest.GetAsync(mediaUrl);
        Assert.Equal(HttpStatusCode.OK, fetchMediaResp.StatusCode);
        Assert.Equal("image/png", fetchMediaResp.Content.Headers.ContentType?.MediaType);
        var mediaBytes = await fetchMediaResp.Content.ReadAsByteArrayAsync();
        Assert.True(mediaBytes.Length > 10);

        // 6. Export Deal Proposal PDF & Showroom Excel Workbook
        var pdfResp = await client.GetAsync($"/api/v1/export/deals/{dealId}/proposal.pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        var xlsxResp = await client.GetAsync("/api/v1/export/showroom.xlsx");
        Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);
        using var ms = new MemoryStream(xlsxBytes);
        using var wb = new XLWorkbook(ms);
        Assert.True(wb.TryGetWorksheet("HopDong_Deals", out _));
    }
}
