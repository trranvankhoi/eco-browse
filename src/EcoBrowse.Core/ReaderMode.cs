namespace EcoBrowse.Core;

/// <summary>
/// Chế độ đọc sạch (reader mode): inject một tập tin CSS thu gọn các phần phụ
/// (quảng cáo, menu bên cạnh, footer...) và nhấn mạnh nội dung chính của bài viết.
/// Chỉ áp dụng khi người dùng bật thủ công trên trang đang xem.
/// </summary>
public static class ReaderMode
{
    /// <summary>CSS tiêm vào trang để ẩn phần phụ và tối giản hóa bài viết.</summary>
    public static string Css => @"
/* EcoBrowse Reader Mode */
html, body { overflow: hidden !important; }
#ecobrowse-reader-overlay {
  position: fixed !important; inset: 0 !important; z-index: 2147483647 !important;
  background: #ffffff !important; color: #202124 !important; font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif !important;
  padding: 48px 72px !important; line-height: 1.7 !important; font-size: 17px !important;
}
#ecobrowse-reader-overlay * { box-sizing: border-box !important; }
#ecobrowse-reader-close {
  position: fixed !important; top: 16px !important; right: 24px !important; z-index: 2147483648 !important;
  background: #f1f3f4 !important; border: 1px solid #ccc !important; border-radius: 20px !important;
  width: 36px !important; height: 36px !important; cursor: pointer !important; font-size: 20px !important;
  line-height: 1 !important; text-align: center !important; padding: 0 !important;
}
#ecobrowse-reader-content {
  max-width: 760px !important; margin: 0 auto !important;
}
#ecobrowse-reader-content h1, #ecobrowse-reader-content h2, #ecobrowse-reader-content h3 {
  color: #202124 !important; line-height: 1.3 !important; margin: 24px 0 12px !important;
}
#ecobrowse-reader-content p { margin: 16px 0 !important; }
#ecobrowse-reader-content a { color: #1a73e8 !important; text-decoration: underline !important; }
#ecobrowse-reader-content img { max-width: 100% !important; height: auto !important; display: block !important; margin: 16px auto !important; }
#ecobrowse-reader-content aside, #ecobrowse-reader-content nav, #ecobrowse-reader-content header,
#ecobrowse-reader-content footer, #ecobrowse-reader-content .ad, #ecobrowse-reader-content [class*=""ad-""], #ecobrowse-reader-content [id*=""ad-""] {
  display: none !important;
}
";

    /// <summary>Tiêm overlay reader vào trang hiện tại qua JavaScript.</summary>
    public static string EnterScript =>
        "(function(){" +
        "if(document.getElementById('ecobrowse-reader-overlay'))return;" +
        "var s=document.createElement('style');s.textContent=" + JsonEscape(Css) + ";document.documentElement.appendChild(s);" +
        "var o=document.createElement('div');o.id='ecobrowse-reader-overlay';" +
        "var b=document.createElement('button');b.id='ecobrowse-reader-close';b.title='Đóng chế độ đọc (Esc)';b.textContent='✕';" +
        "b.onclick=function(){var x=document.getElementById('ecobrowse-reader-overlay');if(x)x.remove();};" +
        "o.appendChild(b);" +
        "var c=document.createElement('div');c.id='ecobrowse-reader-content';" +
        "var h=document.createElement('h1');h.textContent=document.title||'Bài viết';c.appendChild(h);" +
        "var m=document.querySelector('main,article,[role=\"main\"]')||document.body;" +
        "var cl=[];m.querySelectorAll('h1,h2,h3,h4,h5,h6,p,img,figure,blockquote,pre,ul,ol').forEach(function(el){" +
        "var t=el.tagName.toLowerCase();if(t==='script'||t==='style'||t==='noscript'||t==='iframe')return;" +
        "var cn=(el.className||'').toLowerCase();var id=(el.id||'').toLowerCase();" +
        "var bad=['ad','banner','sidebar','nav','menu','footer','header','cookie','popup','modal'];" +
        "if(bad.some(function(k){return cn.indexOf(k)>=0;}))return;" +
        "if(bad.some(function(k){return id.indexOf(k)>=0;}))return;" +
        "if(t==='img'&&(el.width<120||el.height<120))return;" +
        "cl.push(el.cloneNode(true));});cl.forEach(function(node){c.appendChild(node);});" +
        "o.appendChild(c);document.documentElement.appendChild(o);" +
        "document.addEventListener('keydown',function(e){if(e.key==='Escape'){o.remove();}},{once:true});" +
        "})();";

    /// <summary>Đóng overlay reader mode.</summary>
    public static string ExitScript => "document.getElementById('ecobrowse-reader-overlay')?.remove();";

    private static string JsonEscape(string s) =>
        "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
}
