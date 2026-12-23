using Microsoft.EntityFrameworkCore;
using MiniShowroom.Models;

namespace MiniShowroom.Data;

public class AppDbContext : DbContext
{
    private readonly Guid _orgId;
    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : base(options) => _orgId = tenant.OrgId;

    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<VehicleModel> Models => Set<VehicleModel>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<MediaBundle> MediaBundles => Set<MediaBundle>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<TestDrive> TestDrives => Set<TestDrive>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<HandoverChecklist> HandoverChecklists => Set<HandoverChecklist>();

    // Wave 2-3 Master Data
    public DbSet<ShowroomBranch> ShowroomBranches => Set<ShowroomBranch>();
    public DbSet<VehicleUnit> VehicleUnits => Set<VehicleUnit>();
    public DbSet<SalesConsultant> SalesConsultants => Set<SalesConsultant>();
    public DbSet<DemoVehicle> DemoVehicles => Set<DemoVehicle>();
    public DbSet<CustomerMaster> CustomerMasters => Set<CustomerMaster>();
    public DbSet<RegistrationFeeRule> RegistrationFeeRules => Set<RegistrationFeeRule>();
    public DbSet<AccessoryPackage> AccessoryPackages => Set<AccessoryPackage>();
    public DbSet<PromotionCampaign> PromotionCampaigns => Set<PromotionCampaign>();
    public DbSet<BankPartner> BankPartners => Set<BankPartner>();
    public DbSet<ReasonCode> ReasonCodes => Set<ReasonCode>();
    public DbSet<TradeInAppraisal> TradeInAppraisals => Set<TradeInAppraisal>();

    // Wave 2-3 Transactions & Governance
    public DbSet<ShowroomQuotation> ShowroomQuotations => Set<ShowroomQuotation>();
    public DbSet<PaymentReceipt> PaymentReceipts => Set<PaymentReceipt>();
    public DbSet<LoanApplication> LoanApplications => Set<LoanApplication>();
    public DbSet<DealVinHistory> DealVinHistories => Set<DealVinHistory>();
    public DbSet<IntegrationOutbox> IntegrationOutboxes => Set<IntegrationOutbox>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        if (Database.IsNpgsql()) b.HasDefaultSchema("minishowroom");
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<MediaAsset>().HasKey(x => x.Id);
        b.Entity<MediaBundle>(e => { e.HasIndex(x => new { x.OrgId, x.ScopeKey }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<VehicleModel>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.Property(x => x.ListPrice).HasPrecision(18, 2);
            e.Property(x => x.TaxBasePrice).HasPrecision(18, 2);
            e.Property(x => x.CostPrice).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<Lead>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.HasOne(x => x.Model).WithMany().HasForeignKey(x => x.ModelId);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<TestDrive>(e =>
        {
            e.HasOne(x => x.Lead).WithMany(x => x.TestDrives).HasForeignKey(x => x.LeadId);
            e.HasOne(x => x.Model).WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<Deal>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            foreach (var p in new[] { nameof(Deal.Price), nameof(Deal.Discount), nameof(Deal.DepositAmount),
                nameof(Deal.TaxBasePrice), nameof(Deal.VatAmount), nameof(Deal.RegistrationFee), nameof(Deal.PlateFee),
                nameof(Deal.InsuranceAmount), nameof(Deal.AccessoriesAmount), nameof(Deal.LoanAmount),
                nameof(Deal.ForfeitFee), nameof(Deal.RefundAmount) })
                e.Property(p).HasPrecision(18, 2);
            e.Property(x => x.AnnualInterestRate).HasPrecision(5, 2);
            e.Ignore(x => x.FinalPrice); e.Ignore(x => x.Remaining); e.Ignore(x => x.TotalPayable);
            e.HasOne(x => x.Lead).WithMany(x => x.Deals).HasForeignKey(x => x.LeadId);
            e.HasOne(x => x.Model).WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<HandoverChecklist>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.DealId }).IsUnique();
            e.HasOne(x => x.Deal).WithOne(d => d.HandoverChecklist).HasForeignKey<HandoverChecklist>(x => x.DealId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<ShowroomBranch>(e => { e.HasIndex(x => new { x.OrgId, x.BranchCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<VehicleUnit>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Vin }).IsUnique();
            e.Property(x => x.CostPrice).HasPrecision(18, 2);
            e.Property(x => x.DealerInvoicePrice).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<SalesConsultant>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.StaffCode }).IsUnique();
            e.Property(x => x.MaxDiscountLimitPct).HasPrecision(5, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<DemoVehicle>(e => { e.HasIndex(x => new { x.OrgId, x.VehicleCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<CustomerMaster>(e => { e.HasIndex(x => new { x.OrgId, x.CustomerCode }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<RegistrationFeeRule>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.ProvinceCode }).IsUnique();
            e.Property(x => x.PassengerLptbPct).HasPrecision(5, 2);
            e.Property(x => x.PickupLptbPct).HasPrecision(5, 2);
            e.Property(x => x.EvLptbPct).HasPrecision(5, 2);
            e.Property(x => x.PlateFeeVnd).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<AccessoryPackage>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.PackageCode }).IsUnique();
            e.Property(x => x.CostPrice).HasPrecision(18, 2);
            e.Property(x => x.RetailPrice).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<PromotionCampaign>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.PromoCode }).IsUnique();
            e.Property(x => x.DiscountValue).HasPrecision(18, 2);
            e.Property(x => x.TotalBudget).HasPrecision(18, 2);
            e.Property(x => x.RedeemedAmount).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<BankPartner>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.BankCode }).IsUnique();
            e.Property(x => x.PreferentialRatePct).HasPrecision(5, 2);
            e.Property(x => x.MaxLtvPct).HasPrecision(5, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<ReasonCode>(e => { e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<TradeInAppraisal>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.AppraisalNo }).IsUnique();
            e.Property(x => x.OfferedPrice).HasPrecision(18, 2);
            e.Property(x => x.ApprovedPrice).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<ShowroomQuotation>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.QuoteNo }).IsUnique();
            foreach (var p in new[] { nameof(ShowroomQuotation.VehicleListPrice), nameof(ShowroomQuotation.DiscountAmount),
                nameof(ShowroomQuotation.AccessoriesAmount), nameof(ShowroomQuotation.RollingEstimateTotal) })
                e.Property(p).HasPrecision(18, 2);
            e.Property(x => x.DiscountPct).HasPrecision(6, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<PaymentReceipt>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.ReceiptNo }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<LoanApplication>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.LoanNo }).IsUnique();
            e.Property(x => x.LoanAmount).HasPrecision(18, 2);
            e.Property(x => x.GuaranteeAmount).HasPrecision(18, 2);
            e.Property(x => x.LtvPct).HasPrecision(5, 2);
            e.Property(x => x.InterestRatePct).HasPrecision(5, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<DealVinHistory>(e => e.HasQueryFilter(x => x.OrgId == _orgId));
        b.Entity<IntegrationOutbox>(e => { e.HasIndex(x => new { x.OrgId, x.EventNo }).IsUnique(); e.HasQueryFilter(x => x.OrgId == _orgId); });
        b.Entity<AuditLog>(e => e.HasQueryFilter(x => x.OrgId == _orgId));
    }

    public override int SaveChanges() { StampOrg(); return base.SaveChanges(); }
    public override Task<int> SaveChangesAsync(CancellationToken ct = default) { StampOrg(); return base.SaveChangesAsync(ct); }
    private void StampOrg()
    {
        foreach (var e in ChangeTracker.Entries<IOrgOwned>())
            if (e.State == EntityState.Added) e.Entity.OrgId = _orgId;   // không nhận mã tổ chức từ thân yêu cầu
            else if (e.State == EntityState.Modified && e.Property(x => x.OrgId).IsModified) e.Entity.OrgId = e.Property(x => x.OrgId).OriginalValue;
    }
}
