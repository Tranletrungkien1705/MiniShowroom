using MiniShowroom.Models;

namespace MiniShowroom.Services;

public static class Ui
{
    public static (string text, string css) Stage(LeadStage s) => s switch
    {
        LeadStage.New => ("Mới", "secondary"),
        LeadStage.Contacted => ("Đã liên hệ", "info"),
        LeadStage.TestDriven => ("Đã lái thử", "primary"),
        LeadStage.Quoted => ("Đã báo giá", "primary"),
        LeadStage.Deposited => ("Đã đặt cọc", "warning"),
        LeadStage.Delivered => ("Đã giao xe", "success"),
        LeadStage.Lost => ("Mất khách", "danger"),
        _ => (s.ToString(), "secondary")
    };

    public static (string text, string css) Funnel(ShowroomFunnelStage s) => s switch
    {
        ShowroomFunnelStage.WalkIn => ("Tiếp nhận (Walk-in)", "secondary"),
        ShowroomFunnelStage.TestDriveScheduled => ("Đã hẹn lái thử", "info"),
        ShowroomFunnelStage.TestDriveDone => ("Đã lái thử", "primary"),
        ShowroomFunnelStage.Quoted => ("Đã báo giá", "primary"),
        ShowroomFunnelStage.DepositPaid => ("Đã đặt cọc", "warning"),
        ShowroomFunnelStage.BankLoanApproval => ("Duyệt vay NH", "info"),
        ShowroomFunnelStage.HandoverCompleted => ("Hoàn tất giao xe", "success"),
        ShowroomFunnelStage.Lost => ("Mất khách", "danger"),
        ShowroomFunnelStage.Cancelled => ("Hủy hợp đồng", "dark"),
        _ => (s.ToString(), "secondary")
    };

    public static string Source(LeadSource s) => s switch
    {
        LeadSource.WalkIn => "Đến showroom",
        LeadSource.Hotline => "Hotline",
        LeadSource.Facebook => "Facebook",
        LeadSource.Website => "Website",
        LeadSource.Referral => "Giới thiệu",
        _ => s.ToString()
    };

    public static (string text, string css) Deal(DealStatus s) => s switch
    {
        DealStatus.Quoted => ("Báo giá", "info"),
        DealStatus.Deposited => ("Đã cọc", "warning"),
        DealStatus.Delivered => ("Đã giao", "success"),
        DealStatus.Cancelled => ("Đã hủy", "dark"),
        _ => (s.ToString(), "secondary")
    };

    public static (string text, string css) TD(TestDriveStatus s) => s switch
    {
        TestDriveStatus.Scheduled => ("Đã hẹn", "info"),
        TestDriveStatus.Done => ("Hoàn thành", "success"),
        TestDriveStatus.NoShow => ("Không đến", "warning"),
        TestDriveStatus.Cancelled => ("Đã hủy", "dark"),
        _ => (s.ToString(), "secondary")
    };

    public static ShowroomFunnelStage MapLeadStageToFunnel(LeadStage s) => s switch
    {
        LeadStage.New or LeadStage.Contacted => ShowroomFunnelStage.WalkIn,
        LeadStage.TestDriven => ShowroomFunnelStage.TestDriveDone,
        LeadStage.Quoted => ShowroomFunnelStage.Quoted,
        LeadStage.Deposited => ShowroomFunnelStage.DepositPaid,
        LeadStage.Delivered => ShowroomFunnelStage.HandoverCompleted,
        LeadStage.Lost => ShowroomFunnelStage.Lost,
        _ => ShowroomFunnelStage.WalkIn
    };

    public static LeadStage MapFunnelToLeadStage(ShowroomFunnelStage f) => f switch
    {
        ShowroomFunnelStage.WalkIn => LeadStage.New,
        ShowroomFunnelStage.TestDriveScheduled => LeadStage.Contacted,
        ShowroomFunnelStage.TestDriveDone => LeadStage.TestDriven,
        ShowroomFunnelStage.Quoted => LeadStage.Quoted,
        ShowroomFunnelStage.DepositPaid or ShowroomFunnelStage.BankLoanApproval => LeadStage.Deposited,
        ShowroomFunnelStage.HandoverCompleted => LeadStage.Delivered,
        ShowroomFunnelStage.Lost or ShowroomFunnelStage.Cancelled => LeadStage.Lost,
        _ => LeadStage.New
    };
}
