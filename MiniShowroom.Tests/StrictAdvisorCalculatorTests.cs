using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniShowroom.Controllers;
using MiniShowroom.Data;
using MiniShowroom.Models;
using MiniShowroom.Services;
using Xunit;

namespace MiniShowroom.Tests;

// Direct actual controller + native engine on synthetic in-memory SQLite, no Program/SSO/network.
public sealed class StrictAdvisorCalculatorTests : IDisposable
{
    private readonly SqliteConnection conn = new("DataSource=:memory:");
    private readonly AppDbContext db;
    private readonly ApiV1Controller controller;
    private readonly int activeId, inactiveId, foreignId;
    private readonly int rows;
    private static readonly Guid Org = Guid.Parse("77777777-7777-4777-8777-777777777777");
    private static readonly Guid Foreign = Guid.Parse("88888888-8888-4888-8888-888888888888");
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    public StrictAdvisorCalculatorTests()
    {
        conn.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId=Org };
        db = new(options,tenant);db.Database.EnsureCreated();
        var active=Model("SYN-A",true);var inactive=Model("SYN-I",false);db.AddRange(active,inactive);db.SaveChanges();
        activeId=active.Id;inactiveId=inactive.Id;db.ChangeTracker.Clear();
        using(var other=new AppDbContext(options,new TenantContext{OrgId=Foreign}))
        {
            var m=Model("SYN-F",true);other.Add(m);other.SaveChanges();foreignId=m.Id;
        }
        rows=db.Models.IgnoreQueryFilters().AsNoTracking().Count();
        controller=new ApiV1Controller(new ShowroomService(db,null!),null!,tenant,db)
        { ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext()} };
        using var cmd=conn.CreateCommand();cmd.CommandText="PRAGMA query_only=ON;";cmd.ExecuteNonQuery();
    }
    private static VehicleModel Model(string code,bool active)=>new()
    {
        Code=code,Name="SYN MODEL",IsActive=active,ListPrice=1_000_000m,TaxBasePrice=975_000m,
        CostPrice=661_234_567m,FuelType="Hybrid",Segment="SUV",Seats=5
    };
    private StrictCalculatorInputs Input()=>new()
    {
        Mode="model",ModelId=activeId,ListPrice=1_000_000m,Discount=10_000m,AccessoriesAmount=1_000m,
        ProvinceCode="HN",FuelType="Hybrid",Segment="SUV",Seats=5,IsCorporate=false,IncludePhysicalInsurance=false,
        DownPaymentMode="percent",DownPaymentPercent=20m,DownPaymentAmount=0m,BankCode="CUSTOM",AnnualInterestRate=7.9m,TermMonths=12
    };
    private async Task<IActionResult> Call(LoanSimulationRequest req,bool strict=true)
    {
        var result=await controller.SimulateLoan(req,strict);
        using var cmd=conn.CreateCommand();cmd.CommandText="PRAGMA query_only;";Assert.Equal(1L,Convert.ToInt64(cmd.ExecuteScalar()));
        Assert.Empty(db.ChangeTracker.Entries());Assert.Equal(rows,await db.Models.IgnoreQueryFilters().AsNoTracking().CountAsync());
        return result;
    }
    private static JsonElement Payload(IActionResult result)=>JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value,Web);
    private static void Denied(IActionResult result)=>Assert.IsType<BadRequestObjectResult>(result);
    // SQLite decimal scale can serialize 975000.0 vs 975000. Compare numeric value exactly,
    // preserving every JSON kind, property name/order, array order and nonnumeric value.
    private static void AssertExactJson(JsonElement expected, JsonElement actual)
    {
        Assert.Equal(expected.ValueKind,actual.ValueKind);
        switch(expected.ValueKind)
        {
            case JsonValueKind.Object:
                var ep=expected.EnumerateObject().ToArray();var ap=actual.EnumerateObject().ToArray();
                Assert.Equal(ep.Select(p=>p.Name).ToArray(),ap.Select(p=>p.Name).ToArray());
                for(var i=0;i<ep.Length;i++)AssertExactJson(ep[i].Value,ap[i].Value);break;
            case JsonValueKind.Array:
                var ea=expected.EnumerateArray().ToArray();var aa=actual.EnumerateArray().ToArray();
                Assert.Equal(ea.Length,aa.Length);for(var i=0;i<ea.Length;i++)AssertExactJson(ea[i],aa[i]);break;
            case JsonValueKind.Number: Assert.Equal(expected.GetDecimal(),actual.GetDecimal());break;
            default: Assert.Equal(expected.GetRawText(),actual.GetRawText());break;
        }
    }
    [Fact]
    public async Task ExactActiveTenantModelReturnsCanonicalEchoWithoutCostOrOrgAndNativeEngine()
    {
        var input=Input();var actual=Payload(await Call(new LoanSimulationRequest{StrictInputs=input}));
        var echo=actual.GetProperty("input");var r=actual.GetProperty("result");
        Assert.Equal(activeId,echo.GetProperty("modelId").GetInt32());Assert.Equal("model",echo.GetProperty("mode").GetString());
        Assert.Equal("Hybrid",echo.GetProperty("fuelType").GetString());Assert.Equal("SUV",echo.GetProperty("segment").GetString());Assert.Equal(5,echo.GetProperty("seats").GetInt32());
        Assert.Equal(7.9m,echo.GetProperty("annualInterestRate").GetDecimal());Assert.Equal(12,r.GetProperty("termMonths").GetInt32());
        Assert.Equal(12,r.GetProperty("reducingSchedule").GetArrayLength());Assert.Equal(12,r.GetProperty("annuitySchedule").GetArrayLength());
        var expected=TaxAndLoanService.SimulateLoan(new LoanSimulationRequest{
            ModelId=activeId,ListPrice=1_000_000m,Discount=10_000m,AccessoriesAmount=1_000m,ProvinceCode="HN",FuelType="Hybrid",Segment="SUV",Seats=5,
            IsCorporate=false,IncludePhysicalInsurance=false,DownPaymentMode="percent",DownPaymentPercent=20m,DownPaymentAmount=0m,BankCode="CUSTOM",AnnualInterestRate=7.9m,TermMonths=12
        },Model("SYN",true));
        AssertExactJson(JsonSerializer.SerializeToElement(expected,Web),r);
        Assert.DoesNotContain("costPrice",actual.GetRawText());Assert.DoesNotContain("orgId",actual.GetRawText());Assert.DoesNotContain("661234567",actual.GetRawText());Assert.Equal("private, no-store",controller.Response.Headers.CacheControl.ToString());
    }
    [Fact]
    public async Task ExplicitCustomModeUsesNestedInputsOnlyAndNoModelFallback()
    {
        var input=Input();input.Mode="custom";input.ModelId=null;input.FuelType="Xăng";input.Segment="Passenger";input.Seats=4;input.DownPaymentMode="vnd";input.DownPaymentPercent=0;input.DownPaymentAmount=100_000m;
        var actual=Payload(await Call(new LoanSimulationRequest{ListPrice=9,ProvinceCode="OTHER",StrictInputs=input}));
        var echo=actual.GetProperty("input");Assert.Equal("custom",echo.GetProperty("mode").GetString());Assert.Equal(JsonValueKind.Null,echo.GetProperty("modelId").ValueKind);Assert.Equal(1_000_000m,echo.GetProperty("listPrice").GetDecimal());Assert.Equal(100_000m,actual.GetProperty("result").GetProperty("downPaymentAmount").GetDecimal());
    }
    [Fact]
    public async Task StrictMissingEnvelopeDoesNotUseLegacyDefaults()
        =>Denied(await Call(new LoanSimulationRequest{ListPrice=1_000_000m}));
    [Theory]
    [InlineData("mode")] [InlineData("modelId")] [InlineData("listPrice")] [InlineData("discount")] [InlineData("accessories")] [InlineData("province")] [InlineData("fuel")] [InlineData("segment")] [InlineData("seats")] [InlineData("owner")] [InlineData("insurance")] [InlineData("downMode")] [InlineData("downPercent")] [InlineData("downAmount")] [InlineData("bank")] [InlineData("rate")] [InlineData("term")]
    public async Task RequiredNullableStrictFieldsCannotFallBack(string field)
    {
        var i=Input();
        switch(field){case "mode":i.Mode=null;break;case "modelId":i.ModelId=null;break;case "listPrice":i.ListPrice=null;break;case "discount":i.Discount=null;break;case "accessories":i.AccessoriesAmount=null;break;case "province":i.ProvinceCode=null;break;case "fuel":i.FuelType=null;break;case "segment":i.Segment=null;break;case "seats":i.Seats=null;break;case "owner":i.IsCorporate=null;break;case "insurance":i.IncludePhysicalInsurance=null;break;case "downMode":i.DownPaymentMode=null;break;case "downPercent":i.DownPaymentPercent=null;break;case "downAmount":i.DownPaymentAmount=null;break;case "bank":i.BankCode=null;break;case "rate":i.AnnualInterestRate=null;break;case "term":i.TermMonths=null;break;}
        Denied(await Call(new LoanSimulationRequest{StrictInputs=i}));
    }
    [Theory]
    [InlineData("inactive")] [InlineData("foreign")] [InlineData("missing")] [InlineData("wrong-fuel")] [InlineData("wrong-segment")] [InlineData("wrong-seats")] [InlineData("unknown-province")] [InlineData("unknown-bank")] [InlineData("high-rate")] [InlineData("bad-term")] [InlineData("negative-discount")] [InlineData("over-discount")] [InlineData("fractional-vnd")] [InlineData("negative-accessories")] [InlineData("down-over100")] [InlineData("contradictory-down")] [InlineData("unknown-mode")] [InlineData("custom-with-model")] [InlineData("unknown-custom-fuel")] [InlineData("unknown-custom-segment")]
    public async Task UnknownOrContradictoryInputsCannotFallbackOrClamp(string field)
    {
        var i=Input();
        switch(field){case "inactive":i.ModelId=inactiveId;break;case "foreign":i.ModelId=foreignId;break;case "missing":i.ModelId=int.MaxValue;break;case "wrong-fuel":i.FuelType="Dầu";break;case "wrong-segment":i.Segment="Pickup";break;case "wrong-seats":i.Seats=6;break;case "unknown-province":i.ProvinceCode="OTHER";break;case "unknown-bank":i.BankCode="OTHER";break;case "high-rate":i.AnnualInterestRate=36;break;case "bad-term":i.TermMonths=13;break;case "negative-discount":i.Discount=-1;break;case "over-discount":i.Discount=1_000_001;break;case "fractional-vnd":i.ListPrice=1.5m;break;case "negative-accessories":i.AccessoriesAmount=-1;break;case "down-over100":i.DownPaymentPercent=101;break;case "contradictory-down":i.DownPaymentAmount=99;break;case "unknown-mode":i.Mode="OTHER";break;case "custom-with-model":i.Mode="custom";break;case "unknown-custom-fuel":i.Mode="custom";i.ModelId=null;i.FuelType="OTHER";i.Segment="Passenger";break;case "unknown-custom-segment":i.Mode="custom";i.ModelId=null;i.FuelType="Xăng";i.Segment="OTHER";break;}
        Denied(await Call(new LoanSimulationRequest{StrictInputs=i}));
    }
    [Fact]
    public async Task LegacyCallerStillReturnsOriginalNativeShapeWithActualDefaultInitializers()
    {
        var legacy=new LoanSimulationRequest{ListPrice=1_000_000m};
        Assert.Equal("HN",legacy.ProvinceCode);Assert.Equal("TCB",legacy.BankCode);Assert.Equal(5,legacy.Seats);Assert.Equal(60,legacy.TermMonths);
        var r=Payload(await Call(legacy,false));Assert.False(r.TryGetProperty("input",out _));Assert.True(r.TryGetProperty("rolling",out _));Assert.Equal("TCB",r.GetProperty("bankCode").GetString());Assert.Equal(60,r.GetProperty("termMonths").GetInt32());
    }
    public void Dispose(){db.Dispose();conn.Dispose();}
}
