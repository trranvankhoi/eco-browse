namespace EcoBrowse.Core.AdBlock;

/// <summary>
/// Lọc phần tử quảng cáo theo CSS selector (cosmetic filtering). Danh sách mặc định
/// chứa các selector phổ biến; người dùng có thể thêm/sửa trong settings.
/// Chỉ inject khi trang đã tải xong và không liên quan đến việc chặn request HTTP.
/// </summary>
public sealed class CosmeticAdBlock
{
    private readonly HashSet<string> _selectors = new(StringComparer.OrdinalIgnoreCase);
    private volatile bool _enabled = false;

    public CosmeticAdBlock(IEnumerable<string>? defaultSelectors = null)
    {
        if (defaultSelectors is not null)
            foreach (var s in defaultSelectors)
                AddSelector(s);
    }

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    public int Count => _selectors.Count;

    public void AddSelector(string selector)
    {
        var s = selector.Trim();
        if (s.Length > 0 && !s.StartsWith("#") && !s.StartsWith("//"))
            _selectors.Add(s);
    }

    public void RemoveSelector(string selector) => _selectors.Remove(selector.Trim());

    public void Clear() => _selectors.Clear();

    public IEnumerable<string> Selectors => _selectors;

    /// <summary>JavaScript tiêm vào trang để ẩn các phần tử khớp selector.</summary>
    public string HideScript()
    {
        if (!_enabled || _selectors.Count == 0) return "";
        var list = string.Join(",", _selectors.Select(EscapeCssForJs));
        return @"
(function(){
  var s=document.createElement('style');
  s.id='ecobrowse-cosmetic-adblock';
  s.textContent='" + list + @"{display:none!important;visibility:hidden!important;}';
  var old=document.getElementById('ecobrowse-cosmetic-adblock');
  if(old) old.remove();
  document.documentElement.appendChild(s);
})();";
    }

    /// <summary>Escape chuỗi CSS selector để nhúng an toàn vào nháy đơn JavaScript.</summary>
    private static string EscapeCssForJs(string s)
    {
        var s2 = s.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\n", "\\n").Replace("\r", "\\r");
        return "'" + s2 + "'";
    }

    /// <summary>Xoá style cosmetic đã inject (khi tắt tính năng).</summary>
    public static string ShowScript() =>
        "var s=document.getElementById('ecobrowse-cosmetic-adblock');if(s)s.remove();";

}
