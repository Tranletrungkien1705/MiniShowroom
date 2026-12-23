using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Data;
using MiniShowroom.Models;
using MiniShowroom.Services;
using Xunit;

namespace MiniShowroom.Tests;

/// <summary>
/// Test nghiệp vụ showroom trên SQLite in-memory: phễu bán hàng (forward-only), state machine thương vụ,
/// guard giao xe cần VIN, và các bước tự tiến giai đoạn lead.
/// </summary>
public class ShowroomServiceTests
{
    // Mỗi test 1 SQLite in-memory riêng (giữ connection mở để DB tồn tại suốt test).
    private static (AppDbContext db, IShowroomService svc, SqliteConnection conn) NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(opt, tenant);
        db.Database.EnsureCreated();
        return (db, new ShowroomService(db, new StubHttpFactory()), conn);
    }

    // Factory trả HttpClient fail ngay lập tức — tích hợp fleet khi giao xe là best-effort, test không chạm mạng.
    private sealed class StubHttpFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FailHandler());
        private sealed class FailHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
                => throw new HttpRequestException("stub: no network in tests");
        }
    }

    private static async Task<(int leadId, int modelId)> SeedLeadModel(AppDbContext db, IShowroomService svc)
    {
        var mid = await svc.CreateModelAsync(new VehicleModel { Name = "Tucson", Code = "TUC", ListPrice = 940_000_000 });
        var lid = await svc.CreateLeadAsync(new Lead { Name = "Khách A", Phone = "0900000000", ModelId = mid });
        return (lid, mid);
    }

    [Fact]
    public async Task OrgId_FromClient_IsIgnoredOnCreateAndUpdate()
    {
        var (db, _, conn) = NewSvc();
        using (conn)
        {
            var foreign = Guid.Parse("11111111-2222-3333-4444-555555555555");
            var row = new CustomerMaster { OrgId = foreign, CustomerCode = "ORG-TEST", FullName = "Khách thử" };
            db.Add(row);
            await db.SaveChangesAsync();
            Assert.Equal(TenantContext.DefaultOrgId, row.OrgId);
            row.OrgId = foreign;
            row.FullName = "Khách sửa";
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var saved = await db.Set<CustomerMaster>().SingleAsync(x => x.CustomerCode == "ORG-TEST");
            Assert.Equal((TenantContext.DefaultOrgId, "Khách sửa"), (saved.OrgId, saved.FullName));
        }
    }

    [Fact]
    public async Task CreateLead_StartsAtNew_WithGeneratedCode()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var id = await svc.CreateLeadAsync(new Lead { Name = "A", Phone = "090" });
            var l = await svc.GetLeadAsync(id);
            Assert.NotNull(l);
            Assert.Equal(LeadStage.New, l!.Stage);
            Assert.StartsWith("LD", l.Code);
        }
    }

    [Fact]
    public async Task BookTestDrive_BumpsLeadToTestDriven()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            await svc.BookTestDriveAsync(new TestDrive { LeadId = lid, ModelId = mid });
            var l = await svc.GetLeadAsync(lid);
            Assert.Equal(LeadStage.TestDriven, l!.Stage);
        }
    }

    [Fact]
    public async Task CreateDeal_BumpsLeadToQuoted()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            var l = await svc.GetLeadAsync(lid);
            Assert.Equal(LeadStage.Quoted, l!.Stage);
        }
    }

    [Fact]
    public async Task Bump_IsForwardOnly_DoesNotRegress()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            await svc.AdvanceAsync(lid, LeadStage.Deposited);         // đẩy lên Deposited
            await svc.BookTestDriveAsync(new TestDrive { LeadId = lid, ModelId = mid }); // Bump(TestDriven) < Deposited
            var l = await svc.GetLeadAsync(lid);
            Assert.Equal(LeadStage.Deposited, l!.Stage);              // KHÔNG lùi về TestDriven
        }
    }

    [Fact]
    public async Task DealFlow_Quoted_To_Deposited_BumpsLead()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            var (ok, _) = await svc.DealActionAsync(did, DealStatus.Deposited);
            Assert.True(ok);
            Assert.Equal(LeadStage.Deposited, (await svc.GetLeadAsync(lid))!.Stage);
        }
    }

    [Fact]
    public async Task DealFlow_CannotDeliver_FromQuoted()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            var (ok, msg) = await svc.DealActionAsync(did, DealStatus.Delivered);  // bỏ qua bước cọc
            Assert.False(ok);
            Assert.Contains("không hợp lệ", msg);
        }
    }

    [Fact]
    public async Task Deliver_Blocked_WithoutVin()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            await svc.DealActionAsync(did, DealStatus.Deposited);
            var (ok, msg) = await svc.DealActionAsync(did, DealStatus.Delivered);   // chưa gán VIN
            Assert.False(ok);
            Assert.Contains("VIN", msg);
        }
    }

    [Fact]
    public async Task Deliver_Succeeds_AfterVinAssigned_AndSetsLeadDelivered()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            await svc.DealActionAsync(did, DealStatus.Deposited);
            var (aok, _) = await svc.AssignVehicleAsync(did, "VINX123", "E1", "C1", "Đen", "30A-1");
            Assert.True(aok);
            var (ok, _) = await svc.DealActionAsync(did, DealStatus.Delivered);
            Assert.True(ok);
            var d = await svc.GetDealAsync(did);
            Assert.Equal(DealStatus.Delivered, d!.Status);
            Assert.NotNull(d.DeliveredAt);
            Assert.Equal(LeadStage.Delivered, (await svc.GetLeadAsync(lid))!.Stage);
        }
    }

    [Fact]
    public async Task AssignVehicle_RequiresVin()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            var (ok, msg) = await svc.AssignVehicleAsync(did, "", null, null, null, null);
            Assert.False(ok);
            Assert.Contains("VIN", msg);
        }
    }

    [Fact]
    public async Task TotalPayable_And_Remaining_ComputedCorrectly()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal
            {
                LeadId = lid, ModelId = mid, Price = 900_000_000, Discount = 10_000_000, DepositAmount = 50_000_000,
                VatAmount = 90_000_000, RegistrationFee = 90_000_000, PlateFee = 20_000_000, InsuranceAmount = 12_000_000, AccessoriesAmount = 8_000_000
            });
            var d = await svc.GetDealAsync(did);
            // Giá xe đã gồm VAT (IsPriceVatInclusive = true) => không cộng chồng VAT lên FinalPrice!
            // final = 900 - 10 = 890; total = 890 + 90 + 20 + 12 + 8 = 1020 (triệu)
            Assert.Equal(890_000_000, d!.FinalPrice);
            Assert.Equal(1_020_000_000, d.TotalPayable);
            Assert.Equal(970_000_000, d.Remaining);   // 1020 - 50 cọc (tiền mặt, không vay)

            // Khi giá chưa gồm VAT (IsPriceVatInclusive = false) => cộng VAT lên FinalPrice
            var didExcl = await svc.CreateDealAsync(new Deal
            {
                LeadId = lid, ModelId = mid, Price = 900_000_000, Discount = 10_000_000, DepositAmount = 50_000_000,
                IsPriceVatInclusive = false, VatAmount = 89_000_000, RegistrationFee = 90_000_000, PlateFee = 20_000_000, InsuranceAmount = 12_000_000, AccessoriesAmount = 8_000_000
            });
            var dExcl = await svc.GetDealAsync(didExcl);
            Assert.Equal(1_109_000_000, dExcl!.TotalPayable);
        }
    }

    [Fact]
    public async Task Deal_Cancel_FromQuotedOrDeposited()
    {
        var (db, svc, conn) = NewSvc(); using (conn)
        {
            var (lid, mid) = await SeedLeadModel(db, svc);
            var did = await svc.CreateDealAsync(new Deal { LeadId = lid, ModelId = mid, Price = 940_000_000 });
            var (ok, _) = await svc.DealActionAsync(did, DealStatus.Cancelled);
            Assert.True(ok);
            Assert.Equal(DealStatus.Cancelled, (await svc.GetDealAsync(did))!.Status);
        }
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndBackfillsRichData()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using (conn)
        {
            var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
            var db = new AppDbContext(opt, new TenantContext { OrgId = TenantContext.DefaultOrgId });
            await Seeder.SeedAsync(db);
            await Seeder.SeedAsync(db);
            Assert.Equal(12, await db.Models.CountAsync());
            Assert.Equal(18, await db.Leads.CountAsync());
            Assert.Equal(12, await db.TestDrives.CountAsync());
            Assert.Equal(12, await db.Deals.CountAsync());
        }
    }
}
