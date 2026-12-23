namespace MiniShowroom.Services;

/// <summary>Số chứng từ kế tiếp theo số lớn nhất đã cấp, để xóa bớt dòng không làm trùng mã.</summary>
internal static class DocNo
{
    // shortcut: hai người tạo cùng tích tắc có thể trùng số và một người phải bấm lại; đổi sang bảng đếm khi có nhiều người lập phiếu cùng lúc.
    public static string Next(IEnumerable<string> existing, string prefix, int digits)
    {
        var max = existing.Select(c => int.TryParse(c.AsSpan(prefix.Length), out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return prefix + (max + 1).ToString().PadLeft(digits, '0');
    }
}
