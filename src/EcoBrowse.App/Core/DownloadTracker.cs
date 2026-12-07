using Microsoft.Web.WebView2.Core;

namespace EcoBrowse.Core;

public sealed class DownloadItem
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string FileName { get; set; } = "";
    public string FullPath { get; set; } = "";
    public string Uri { get; init; } = "";
    public long Received { get; set; }
    public long Total { get; set; }
    public int Percent => Total > 0 ? (int)Math.Clamp(Received * 100 / Total, 0, 100) : 0;
    public CoreWebView2DownloadState State { get; set; } = CoreWebView2DownloadState.InProgress;
    public string StateText => State switch
    {
        CoreWebView2DownloadState.InProgress => "Đang tải",
        CoreWebView2DownloadState.Interrupted => "Bị gián đoạn",
        CoreWebView2DownloadState.Completed => "Hoàn tất",
        _ => "Không rõ"
    };
    public string SizeText => Total > 0
        ? $"{Received / 1024.0 / 1024.0:0.0}/{Total / 1024.0 / 1024.0:0.0} MB"
        : $"{Received / 1024.0 / 1024.0:0.0} MB";

    internal CoreWebView2DownloadOperation? Operation { get; set; }
}

/// <summary>Tracks WebView2 downloads and exposes them to the downloads window.</summary>
public sealed class DownloadTracker
{
    private readonly List<DownloadItem> _items = new();
    private readonly object _gate = new();

    public event Action? Changed;

    public IReadOnlyList<DownloadItem> Items
    {
        get
        {
            lock (_gate) return _items.ToList();
        }
    }

    public DownloadItem Track(CoreWebView2DownloadOperation operation)
    {
        var item = new DownloadItem
        {
            FileName = Path.GetFileName(operation.ResultFilePath),
            FullPath = operation.ResultFilePath,
            Uri = operation.Uri,
            Total = (long)(operation.TotalBytesToReceive ?? 0UL),
            Received = operation.BytesReceived,
            Operation = operation
        };

        if (string.IsNullOrWhiteSpace(item.FileName))
            item.FileName = "download";

        lock (_gate) _items.Insert(0, item);

        operation.BytesReceivedChanged += (_, _) =>
        {
            item.Received = operation.BytesReceived;
            item.Total = (long)(operation.TotalBytesToReceive ?? 0UL);
            Changed?.Invoke();
        };

        operation.StateChanged += (_, _) =>
        {
            item.State = operation.State;
            item.FullPath = operation.ResultFilePath;
            Changed?.Invoke();
        };

        Changed?.Invoke();
        return item;
    }

    public void Cancel(DownloadItem item)
    {
        try
        {
            item.Operation?.Cancel();
        }
        catch (Exception ex)
        {
            Log.Warn("Cancel download: " + ex.Message);
        }
    }

    public void OpenFolder(DownloadItem item)
    {
        try
        {
            var folder = Path.GetDirectoryName(item.FullPath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = folder,
                    UseShellExecute = true
                });
        }
        catch (Exception ex)
        {
            Log.Warn("Open download folder: " + ex.Message);
        }
    }

    public void OpenFile(DownloadItem item)
    {
        try
        {
            if (File.Exists(item.FullPath))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = item.FullPath,
                    UseShellExecute = true
                });
        }
        catch (Exception ex)
        {
            Log.Warn("Open download file: " + ex.Message);
        }
    }
}
