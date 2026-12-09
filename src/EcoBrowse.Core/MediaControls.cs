namespace EcoBrowse.Core;

/// <summary>
/// Điều khiển phát nội dung (nhạc/video) trên trang hiện tại qua JavaScript.
/// Chỉ hoạt động khi người dùng bật MediaControls trong settings.
/// </summary>
public static class MediaControls
{
    /// <summary>Lấy trạng thái phát (true nếu có phần tử audio/video đang play).</summary>
    public static string StatusScript =>
        "(function(){" +
        "var m=document.querySelectorAll('audio,video');" +
        "var playing=false;var muted=true;" +
        "m.forEach(function(e){if(!e.paused)playing=true;if(!e.muted)muted=false;});" +
        "return JSON.stringify({playing:playing,muted:muted,count:m.length});" +
        "})();";

    /// <summary>Bật/tắt phát tất cả audio/video trên trang.</summary>
    public static string TogglePlayScript =>
        "(function(){" +
        "document.querySelectorAll('audio,video').forEach(function(e){" +
        "if(e.paused)e.play();else e.pause();});" +
        "})();";

    /// <summary>Bật/tắt âm thanh toàn trang.</summary>
    public static string ToggleMuteScript =>
        "(function(){" +
        "document.querySelectorAll('audio,video').forEach(function(e){e.muted=!e.muted;});" +
        "})();";

    /// <summary>Dừng tất cả phát lại.</summary>
    public static string StopScript =>
        "(function(){" +
        "document.querySelectorAll('audio,video').forEach(function(e){e.pause();e.currentTime=0;});" +
        "})();";
}
