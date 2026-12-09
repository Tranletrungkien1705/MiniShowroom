using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace MiniShowroom.Tests;

public sealed class ExportEndpointsTests : IClassFixture<ExportEndpointsTests.ShowroomAppFactory>
{
    private readonly HttpClient _client;

    public ExportEndpointsTests(ShowroomAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    public sealed class ShowroomAppFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"minishowroom_test_{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
            builder.ConfigureTestServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            });
        }

        private sealed class TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
        {
            public const string SchemeName = "ShowroomTestAuth";

            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                var claims = new[]
                {
                    new Claim("sub", "showroom-test-admin"),
                    new Claim("name", "Showroom Test Admin"),
                    new Claim("email", "admin@minishowroom.vn"),
                    new Claim("role", "Admin"),
                    new Claim("role", "QL Showroom")
                };
                var identity = new ClaimsIdentity(claims, SchemeName, "name", "role");
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
            }
        }

        public new void Dispose()
        {
            base.Dispose();
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                try { File.Delete(_dbPath); } catch { /* best-effort temp cleanup */ }
            }
        }
    }

    private sealed record IdItem(int Id);

    [Fact]
    public async Task ExportShowroomExcel_ReturnsValidXlsxWithFourSheets()
    {
        var res = await _client.GetAsync("/api/v1/export/showroom.xlsx");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            res.Content.Headers.ContentType?.MediaType);

        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
        Assert.Equal(0x03, bytes[2]);
        Assert.Equal(0x04, bytes[3]);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);

        string[] expectedSheets =
        [
            "BangGiaXe_Models",
            "KhachHang_Leads",
            "LichLaiThu_TestDrives",
            "HopDong_Deals"
        ];
        foreach (var sheetName in expectedSheets)
        {
            Assert.True(wb.TryGetWorksheet(sheetName, out var ws), $"Missing sheet: {sheetName}");
            Assert.Equal(1, ws.SheetView.SplitRow);
            Assert.True((ws.LastRowUsed()?.RowNumber() ?? 0) >= 2, $"Expected data rows in sheet: {sheetName}");
        }
    }

    [Fact]
    public async Task ExportModelQuotePdf_ReturnsValidPdf_ForSeededModel()
    {
        var models = await _client.GetFromJsonAsync<List<IdItem>>("/api/v1/models");
        Assert.NotNull(models);
        Assert.NotEmpty(models!);

        var res = await _client.GetAsync($"/api/v1/export/models/{models[0].Id}/quote.pdf");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/pdf", res.Content.Headers.ContentType?.MediaType);

        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ExportModelQuotePdf_Returns404_WhenModelNotFound()
    {
        var res = await _client.GetAsync("/api/v1/export/models/999999/quote.pdf");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task ExportDealProposalPdf_ReturnsValidPdf_ForSeededDeal()
    {
        var deals = await _client.GetFromJsonAsync<List<IdItem>>("/api/v1/deals");
        Assert.NotNull(deals);
        Assert.NotEmpty(deals!);

        var res = await _client.GetAsync($"/api/v1/export/deals/{deals[0].Id}/proposal.pdf");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/pdf", res.Content.Headers.ContentType?.MediaType);

        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ExportDealProposalPdf_Returns404_WhenDealNotFound()
    {
        var res = await _client.GetAsync("/api/v1/export/deals/999999/proposal.pdf");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task ExportShowroomPdf_ReturnsValidPdf()
    {
        var res = await _client.GetAsync("/api/v1/export/showroom.pdf");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/pdf", res.Content.Headers.ContentType?.MediaType);

        var bytes = await res.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 100);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }
}
