using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class TradeInAppraisalTests : IClassFixture<ExportEndpointsTests.ShowroomAppFactory>
{
    private readonly HttpClient _client;

    public TradeInAppraisalTests(ExportEndpointsTests.ShowroomAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SummaryAndList_Seed8VietnameseUsedCars_WithFull160PointMatrix_AndFiltersWork()
    {
        var summaryRes = await _client.GetAsync("/api/v1/trade-in/summary");
        Assert.Equal(HttpStatusCode.OK, summaryRes.StatusCode);
        var summary = await summaryRes.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(summary.GetProperty("totalAppraisals").GetInt32() >= 8);
        Assert.True(summary.GetProperty("pendingApprovalCount").GetInt32() >= 1);
        Assert.True(summary.GetProperty("offsetAppliedCount").GetInt32() >= 2);
        Assert.True(summary.GetProperty("totalAcquisitionValueVnd").GetInt64() > 0);
        Assert.True(summary.GetProperty("qualifiedRatePct").GetDecimal() > 0m);
        Assert.Equal(160, summary.GetProperty("maxPossibleScore").GetInt32());

        var listPayload = await _client.GetFromJsonAsync<JsonElement>("/api/v1/trade-in/appraisals");
        var items = listPayload.GetProperty("items");
        Assert.True(items.GetArrayLength() >= 8);

        var modelNames = items.EnumerateArray().Select(x => x.GetProperty("modelName").GetString()!).ToList();
        Assert.Contains(modelNames, m => m.Contains("Honda CR-V", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("Toyota Corolla Cross", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("Mazda CX-5", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("Hyundai Tucson", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("Kia Seltos", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("Ford Ranger", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("Mitsubishi Xpander", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(modelNames, m => m.Contains("VinFast VF8", StringComparison.OrdinalIgnoreCase));

        // Verify detail endpoint returns 6 official categories summing to 160 max points and exact recommended price
        var firstId = items[0].GetProperty("id").GetInt64();
        var detail = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/trade-in/appraisals/{firstId}");
        var checklist = detail.GetProperty("checklistItems");
        Assert.Equal(6, checklist.GetArrayLength());

        var maxSum = checklist.EnumerateArray().Sum(c => c.GetProperty("maxPoints").GetInt32());
        var scoreSum = checklist.EnumerateArray().Sum(c => c.GetProperty("score").GetInt32());
        Assert.Equal(160, maxSum);
        Assert.Equal(detail.GetProperty("totalScore").GetInt32(), scoreSum);

        var market = detail.GetProperty("marketPriceVnd").GetInt64();
        var refurb = detail.GetProperty("refurbCostVnd").GetInt64();
        var margin = detail.GetProperty("targetMarginVnd").GetInt64();
        Assert.Equal(Math.Max(0L, market - refurb - margin), detail.GetProperty("recommendedOfferVnd").GetInt64());

        // Filter by grade & search query
        var gradeA = await _client.GetFromJsonAsync<JsonElement>("/api/v1/trade-in/appraisals?grade=A");
        Assert.True(gradeA.GetProperty("items").GetArrayLength() >= 2);
        foreach (var a in gradeA.GetProperty("items").EnumerateArray())
        {
            Assert.Equal("A", a.GetProperty("grade").GetString());
        }

        var vf8 = await _client.GetFromJsonAsync<JsonElement>("/api/v1/trade-in/appraisals?q=VF8");
        Assert.True(vf8.GetProperty("items").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task CreateAppraisal_Computes160PointGrade_AndCapsFloodOrFrameDamageToRejectWithWarning()
    {
        // 1. High-scoring clean car -> Grade A, PendingApproval
        var cleanRes = await _client.PostAsJsonAsync("/api/v1/trade-in/appraisals", new
        {
            plateNumber = "30K-991.02",
            modelName = "Honda Civic RS 2022",
            brand = "Honda",
            modelYear = 2022,
            mileageKm = 24_000,
            exteriorColor = "Đỏ Cá Tính",
            customerName = "Nguyễn Hoàng Phúc",
            customerPhone = "0909111222",
            marketPriceVnd = 740_000_000L,
            refurbCostVnd = 10_000_000L,
            targetMarginVnd = 40_000_000L,
            floodDamage = false,
            structuralFrameDamage = false,
            categories = new object[]
            {
                new { categoryCode = "ENGINE_TRANSMISSION", score = 33, findings = "Máy êm", estimatedRepairVnd = 0 },
                new { categoryCode = "CHASSIS_SAFETY", score = 34, findings = "Khung gầm nguyên zin", estimatedRepairVnd = 0 },
                new { categoryCode = "EXTERIOR_PAINT", score = 23, findings = "Sơn zin 95%", estimatedRepairVnd = 4_000_000 },
                new { categoryCode = "INTERIOR_ELECTRICAL", score = 23, findings = "Nội thất đẹp", estimatedRepairVnd = 2_000_000 },
                new { categoryCode = "TIRES_BRAKES_SUSPENSION", score = 18, findings = "Lốp còn 80%", estimatedRepairVnd = 4_000_000 },
                new { categoryCode = "LEGAL_HISTORY", score = 19, findings = "Full lịch sử hãng", estimatedRepairVnd = 0 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, cleanRes.StatusCode);
        var cleanBody = await cleanRes.Content.ReadFromJsonAsync<JsonElement>();
        var cleanAppraisal = cleanBody.GetProperty("appraisal");
        Assert.Equal(150, cleanAppraisal.GetProperty("totalScore").GetInt32());
        Assert.Equal("A", cleanAppraisal.GetProperty("grade").GetString());
        Assert.Equal("PendingApproval", cleanAppraisal.GetProperty("status").GetString());
        Assert.Equal(690_000_000L, cleanAppraisal.GetProperty("recommendedOfferVnd").GetInt64());
        Assert.True(cleanAppraisal.GetProperty("qualified135").GetBoolean());

        // 2. High-scoring car BUT FloodDamage = true -> MUST auto-cap Grade to Reject and emit warning!
        var floodRes = await _client.PostAsJsonAsync("/api/v1/trade-in/appraisals", new
        {
            plateNumber = "51K-777.09",
            modelName = "Toyota Camry 2.5Q 2021",
            brand = "Toyota",
            modelYear = 2021,
            mileageKm = 38_000,
            customerName = "Trần Minh Đức",
            customerPhone = "0911223344",
            marketPriceVnd = 950_000_000L,
            refurbCostVnd = 45_000_000L,
            targetMarginVnd = 55_000_000L,
            floodDamage = true,
            structuralFrameDamage = false,
            categories = new object[]
            {
                new { categoryCode = "ENGINE_TRANSMISSION", score = 32 },
                new { categoryCode = "CHASSIS_SAFETY", score = 31 },
                new { categoryCode = "EXTERIOR_PAINT", score = 23 },
                new { categoryCode = "INTERIOR_ELECTRICAL", score = 22 },
                new { categoryCode = "TIRES_BRAKES_SUSPENSION", score = 18 },
                new { categoryCode = "LEGAL_HISTORY", score = 19 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, floodRes.StatusCode);
        var floodBody = await floodRes.Content.ReadFromJsonAsync<JsonElement>();
        var floodAppraisal = floodBody.GetProperty("appraisal");
        Assert.Equal(145, floodAppraisal.GetProperty("totalScore").GetInt32());
        Assert.Equal("Reject", floodAppraisal.GetProperty("grade").GetString());
        Assert.Equal("Rejected", floodAppraisal.GetProperty("status").GetString());
        Assert.False(floodAppraisal.GetProperty("qualified135").GetBoolean());
        Assert.True(floodAppraisal.GetProperty("hasRedFlag").GetBoolean());
        Assert.Contains("NGẬP NƯỚC", floodBody.GetProperty("warning").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ApproveOfferCeilingGuard_ContractOffset_AndAuditDiff_WorkEndToEnd()
    {
        // Create a fresh appraisal to isolate workflow transitions cleanly
        var createRes = await _client.PostAsJsonAsync("/api/v1/trade-in/appraisals", new
        {
            plateNumber = "30L-123.45",
            modelName = "Hyundai Creta Cao cấp 2023",
            brand = "Hyundai",
            modelYear = 2023,
            mileageKm = 19_500,
            customerName = "Lê Thị Thu Trang",
            customerPhone = "0988776655",
            marketPriceVnd = 640_000_000L,
            refurbCostVnd = 10_000_000L,
            targetMarginVnd = 35_000_000L,
            categories = new object[]
            {
                new { categoryCode = "ENGINE_TRANSMISSION", score = 33 },
                new { categoryCode = "CHASSIS_SAFETY", score = 33 },
                new { categoryCode = "EXTERIOR_PAINT", score = 22 },
                new { categoryCode = "INTERIOR_ELECTRICAL", score = 22 },
                new { categoryCode = "TIRES_BRAKES_SUSPENSION", score = 18 },
                new { categoryCode = "LEGAL_HISTORY", score = 19 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = (await createRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("appraisal");
        var id = created.GetProperty("id").GetInt64();

        // 1. Ceiling Guard: Offer > MarketPriceVnd without executiveOverride -> HTTP 400 OFFER_EXCEEDS_MARKET_CEILING
        var overCeilingRes = await _client.PostAsJsonAsync($"/api/v1/trade-in/appraisals/{id}/approve-offer", new
        {
            approvedOfferVnd = 665_000_000L,
            executiveOverride = false,
            approver = "QL Xe cũ Nam"
        });
        Assert.Equal(HttpStatusCode.BadRequest, overCeilingRes.StatusCode);
        var overBody = await overCeilingRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("OFFER_EXCEEDS_MARKET_CEILING", overBody.GetProperty("code").GetString());

        // 2. Valid Manager Approval within ceiling -> Approved + Audit Diff
        var approveRes = await _client.PostAsJsonAsync($"/api/v1/trade-in/appraisals/{id}/approve-offer", new
        {
            approvedOfferVnd = 595_000_000L,
            approver = "QL Xe cũ Hoàng Nam",
            note = "Chốt thu mua đúng giá đề xuất 595 triệu"
        });
        Assert.Equal(HttpStatusCode.OK, approveRes.StatusCode);
        var approveBody = await approveRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Approved", approveBody.GetProperty("appraisal").GetProperty("status").GetString());
        Assert.Equal(595_000_000L, approveBody.GetProperty("appraisal").GetProperty("approvedOfferVnd").GetInt64());
        Assert.Equal("PendingApproval", approveBody.GetProperty("before").GetProperty("status").GetString());
        Assert.Equal("Approved", approveBody.GetProperty("after").GetProperty("status").GetString());

        // 3. Apply Contract Offset against HDX-2026-0888 -> computes RemainingCashDueVnd and transitions to OffsetApplied
        var offsetRes = await _client.PostAsJsonAsync($"/api/v1/trade-in/appraisals/{id}/offset-contract", new
        {
            contractCode = "HDX-2026-0888",
            newCarModelName = "Hyundai Santa Fe Prestige 2026",
            newCarPriceVnd = 1_265_000_000L,
            contractOffsetVnd = 595_000_000L,
            actor = "Kế toán trưởng Mai"
        });
        Assert.Equal(HttpStatusCode.OK, offsetRes.StatusCode);
        var offsetBody = await offsetRes.Content.ReadFromJsonAsync<JsonElement>();
        var offsetAppraisal = offsetBody.GetProperty("appraisal");
        Assert.Equal("OffsetApplied", offsetAppraisal.GetProperty("status").GetString());
        Assert.Equal("HDX-2026-0888", offsetAppraisal.GetProperty("linkedContractCode").GetString());
        Assert.Equal(595_000_000L, offsetAppraisal.GetProperty("contractOffsetVnd").GetInt64());
        Assert.Equal(670_000_000L, offsetAppraisal.GetProperty("remainingCashDueVnd").GetInt64());

        // 4. Audit Diff endpoint returns complete before/after trail (Create + Approve + Offset = 3 entries)
        var auditRes = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/trade-in/appraisals/{id}/audit");
        var entries = auditRes.GetProperty("entries");
        Assert.Equal(3, entries.GetArrayLength());
        Assert.Equal("Approved", entries[0].GetProperty("before").GetProperty("status").GetString());
        Assert.Equal("OffsetApplied", entries[0].GetProperty("after").GetProperty("status").GetString());
        Assert.Equal("HDX-2026-0888", entries[0].GetProperty("after").GetProperty("linkedContractCode").GetString());
    }

    [Fact]
    public async Task BatchApprove_ApprovesEligiblePendingAppraisals_AndSkipsRejectedOrAlreadyOffset()
    {
        // Create 2 eligible PendingApproval appraisals + 1 Rejected red-flag appraisal
        async Task<long> CreateCase(string plate, bool frameDamage)
        {
            var res = await _client.PostAsJsonAsync("/api/v1/trade-in/appraisals", new
            {
                plateNumber = plate,
                modelName = "Kia Seltos 1.4 Premium 2022",
                modelYear = 2022,
                marketPriceVnd = 600_000_000L,
                refurbCostVnd = 10_000_000L,
                targetMarginVnd = 35_000_000L,
                structuralFrameDamage = frameDamage,
                categories = new object[]
                {
                    new { categoryCode = "ENGINE_TRANSMISSION", score = 31 },
                    new { categoryCode = "CHASSIS_SAFETY", score = 31 },
                    new { categoryCode = "EXTERIOR_PAINT", score = 21 },
                    new { categoryCode = "INTERIOR_ELECTRICAL", score = 21 },
                    new { categoryCode = "TIRES_BRAKES_SUSPENSION", score = 17 },
                    new { categoryCode = "LEGAL_HISTORY", score = 18 }
                }
            });
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("appraisal").GetProperty("id").GetInt64();
        }

        var id1 = await CreateCase("30K-411.01", false);
        var id2 = await CreateCase("30K-411.02", false);
        var idBad = await CreateCase("30K-411.99", true);

        var batchRes = await _client.PostAsJsonAsync("/api/v1/trade-in/appraisals/batch-approve", new
        {
            ids = new[] { id1, id2, idBad },
            actor = "Giám đốc Xe cũ",
            note = "Duyệt hàng loạt đợt kiểm định sáng"
        });
        Assert.Equal(HttpStatusCode.OK, batchRes.StatusCode);
        var batchBody = await batchRes.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(2, batchBody.GetProperty("updatedCount").GetInt32());
        Assert.Equal(1, batchBody.GetProperty("skippedCount").GetInt32());
        Assert.Equal(1_110_000_000L, batchBody.GetProperty("totalApprovedVnd").GetInt64());
        Assert.Equal(2, batchBody.GetProperty("auditEntries").GetArrayLength());
    }
}
