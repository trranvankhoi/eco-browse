#requires -Version 5.1
<#
.SYNOPSIS
    Đo RAM/CPU thật của EcoBrowse (và tuỳ chọn so sánh với Microsoft Edge)
    trên cùng một trang web, cùng số tab.

.DESCRIPTION
    Script khởi chạy EcoBrowse.exe với một profile tạm (ECOBROWSE_DATA),
    mở N tab bằng tham số --bench-tabs=N, đợi trang ổn định rồi đo:

      * Working Set của toàn bộ cây tiến trình (app + msedgewebview2 + GPU + renderer)
      * tổng CPU time tiêu thụ trong khoảng đo và % CPU quy đổi

    Không đo "private bytes" hay commit size — Working Set là thứ Task Manager
    hiển thị và là con số người dùng cảm nhận.

.PARAMETER Tabs
    Số tab mở sẵn. Mặc định 3. Lưu ý: EcoBrowse chỉ giữ tối đa MaxLiveViews
    (mặc định 5) view sống, các tab còn lại chỉ là URL + history.

.PARAMETER Url
    Trang dùng để đo. Nên là trang tĩnh, ít video (mặc định https://example.com).

.PARAMETER Seconds
    Thời gian đo CPU (giây). Mặc định 15.

.PARAMETER WarmupSeconds
    Thời gian chờ trang tải xong trước khi đo. Mặc định 8.

.PARAMETER MaxLiveViews
    Ghi đè MaxLiveViews trong profile tạm (1..8). 0 = dùng mặc định.

.PARAMETER Extensions
    Bật AreBrowserExtensionsEnabled trong profile tạm để đo chi phí bật
    tính năng extension (chưa cài extension nào). Muốn đo extension thật,
    dùng -DataDir trỏ tới profile thật đã cài extension.

.PARAMETER DataSaver
    Bật chế độ tắt ảnh (--blink-settings=imagesEnabled=false).

.PARAMETER CompareEdge
    Chạy thêm Microsoft Edge với cùng số tab và cùng URL (profile tạm riêng),
    đo bằng cách lọc tiến trình có --user-data-dir trỏ tới profile đó.

.PARAMETER DataDir
    Dùng profile có sẵn thay vì profile tạm. Script sẽ KHÔNG xoá profile này.

.PARAMETER Exe
    Đường dẫn EcoBrowse.exe. Mặc định tự tìm trong dist\ hoặc bin\Release.

.PARAMETER KeepOpen
    Không đóng EcoBrowse sau khi đo (để bạn xem tận mắt).

.EXAMPLE
    .\tools\bench.ps1

.EXAMPLE
    .\tools\bench.ps1 -Tabs 5 -Url "https://vi.wikipedia.org/wiki/Việt_Nam" -CompareEdge

.EXAMPLE
    .\tools\bench.ps1 -Tabs 3 -Extensions -DataSaver
#>
[CmdletBinding()]
param(
    [ValidateRange(1, 12)]
    [int]$Tabs = 3,

    [string]$Url = "https://example.com",

    [ValidateRange(1, 600)]
    [int]$Seconds = 15,

    [ValidateRange(0, 600)]
    [int]$WarmupSeconds = 8,

    [ValidateRange(0, 8)]
    [int]$MaxLiveViews = 0,

    [switch]$Extensions,
    [switch]$DataSaver,
    [switch]$CompareEdge,
    [string]$DataDir = "",
    [string]$Exe = "",
    [switch]$KeepOpen
)

$ErrorActionPreference = "Stop"

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Resolve-EcoBrowseExe {
    if (-not [string]::IsNullOrWhiteSpace($Exe)) {
        if (-not (Test-Path -LiteralPath $Exe)) { throw "Không thấy exe: $Exe" }
        return (Resolve-Path -LiteralPath $Exe).Path
    }

    $root = Split-Path -Parent $PSScriptRoot
    $candidates = @(
        (Join-Path $root "dist\EcoBrowse.exe"),
        (Join-Path $root "src\EcoBrowse.App\bin\Release\net8.0-windows\EcoBrowse.exe"),
        (Join-Path $root "src\EcoBrowse.App\bin\Release\net8.0-windows\win-x64\EcoBrowse.exe")
    )

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) { return (Resolve-Path -LiteralPath $candidate).Path }
    }

    throw "Không tìm thấy EcoBrowse.exe. Chạy '.\tools\build.ps1 -Publish' trước, hoặc truyền -Exe <đường dẫn>."
}

function Resolve-MsEdgeExe {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
        "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
        "$env:LocalAppData\Microsoft\Edge\Application\msedge.exe"
    )

    foreach ($candidate in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path -LiteralPath $candidate)) {
            return $candidate
        }
    }

    throw "Không tìm thấy msedge.exe. Bỏ -CompareEdge hoặc chỉ định Edge thủ công."
}

function Get-ProcessSnapshot {
    @(Get-CimInstance Win32_Process -Property ProcessId, ParentProcessId, CommandLine -ErrorAction SilentlyContinue)
}

function Get-TreeIds {
    param([int]$RootPid, $Snapshot)

    $children = @{}
    foreach ($process in $Snapshot) {
        $parent = [int]$process.ParentProcessId
        if (-not $children.ContainsKey($parent)) {
            $children[$parent] = New-Object System.Collections.Generic.List[int]
        }
        $children[$parent].Add([int]$process.ProcessId)
    }

    $seen = New-Object System.Collections.Generic.HashSet[int]
    $queue = New-Object System.Collections.Queue
    $queue.Enqueue($RootPid)

    while ($queue.Count -gt 0) {
        $id = [int]$queue.Dequeue()
        if (-not $seen.Add($id)) { continue }
        if ($children.ContainsKey($id)) {
            foreach ($child in $children[$id]) { $queue.Enqueue($child) }
        }
    }

    return @($seen)
}

function Measure-Ids {
    param([int[]]$Ids, [int]$Seconds)

    $Ids = @($Ids | Where-Object { $_ -gt 0 } | Sort-Object -Unique)

    $cpuBefore = 0.0
    foreach ($process in @(Get-Process -Id $Ids -ErrorAction SilentlyContinue)) {
        try { $cpuBefore += $process.TotalProcessorTime.TotalSeconds } catch { }
    }

    Start-Sleep -Seconds $Seconds

    $cpuAfter = 0.0
    $workingSet = 0.0
    $alive = @(Get-Process -Id $Ids -ErrorAction SilentlyContinue)

    foreach ($process in $alive) {
        try { $cpuAfter += $process.TotalProcessorTime.TotalSeconds } catch { }
        try { $workingSet += $process.WorkingSet64 } catch { }
    }

    $cpuSeconds = [math]::Max(0.0, $cpuAfter - $cpuBefore)
    $oneCore = 0.0
    if ($Seconds -gt 0) { $oneCore = $cpuSeconds / $Seconds * 100.0 }

    return [pscustomobject]@{
        WorkingSetMB = [math]::Round($workingSet / 1MB, 1)
        Processes    = $alive.Count
        CpuSeconds   = [math]::Round($cpuSeconds, 1)
        CpuOneCore   = [math]::Round($oneCore, 1)
    }
}

function Stop-Ids {
    param([int[]]$Ids)
    foreach ($id in @($Ids | Sort-Object -Descending)) {
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}

function Stop-Tree {
    param([int]$RootPid)
    $ids = Get-TreeIds -RootPid $RootPid -Snapshot (Get-ProcessSnapshot)
    Stop-Ids -Ids $ids
}

$multiple = [Environment]::ProcessorCount
$oldData = $env:ECOBROWSE_DATA
$ecoProcess = $null
$edgeProfile = $null
$benchData = $null
$isolated = $false

try {
    if ($Tabs -gt 5 -and $MaxLiveViews -eq 0) {
        Write-Host "Ghi chú: $Tabs tab nhưng mặc định chỉ giữ 5 WebView sống — các tab còn lại sẽ bị giải phóng." -ForegroundColor DarkYellow
    }

    $exePath = Resolve-EcoBrowseExe
    $isolated = [string]::IsNullOrWhiteSpace($DataDir)
    $benchData = if ($isolated) { Join-Path $env:TEMP "ecobrowse-bench-data" } else { $DataDir }

    if ($isolated -and (Test-Path -LiteralPath $benchData)) {
        Remove-Item -LiteralPath $benchData -Recurse -Force -ErrorAction SilentlyContinue
    }

    New-Item -ItemType Directory -Force -Path $benchData | Out-Null

    if ($isolated) {
        $settings = @{}
        if ($Extensions) { $settings["ExtensionsEnabled"] = $true }
        if ($DataSaver) { $settings["DataSaver"] = $true }
        if ($MaxLiveViews -gt 0) { $settings["MaxLiveViews"] = $MaxLiveViews }

        if ($settings.Count -gt 0) {
            $settings | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $benchData "ecobrowse.json") -Encoding UTF8
        }
    }

    $env:ECOBROWSE_DATA = $benchData

    Write-Step "EcoBrowse: mở $Tabs tab · $Url"
    $ecoArgs = @($Url)
    if ($Tabs -gt 1) { $ecoArgs += "--bench-tabs=$Tabs" }

    $ecoProcess = Start-Process -FilePath $exePath -ArgumentList $ecoArgs -PassThru

    Write-Host "    chờ $WarmupSeconds giây cho trang ổn định…"
    Start-Sleep -Seconds $WarmupSeconds

    $ecoIds = Get-TreeIds -RootPid $ecoProcess.Id -Snapshot (Get-ProcessSnapshot)
    Write-Host "    đo $Seconds giây ($($ecoIds.Count) tiến trình)…"
    $eco = Measure-Ids -Ids $ecoIds -Seconds $Seconds

    $rows = @(
        [pscustomobject]@{
            Scenario    = "EcoBrowse"
            Tabs        = $Tabs
            "RAM (MB)"  = $eco.WorkingSetMB
            Processes   = $eco.Processes
            "CPU giây"  = $eco.CpuSeconds
            "CPU 1 core %" = $eco.CpuOneCore
            "CPU toàn máy %" = [math]::Round($eco.CpuOneCore / $multiple, 1)
        }
    )

    if ($CompareEdge) {
        Write-Step "Microsoft Edge: mở $Tabs tab · $Url"
        $edgePath = Resolve-MsEdgeExe
        $edgeProfile = Join-Path $env:TEMP "ecobrowse-bench-edge"

        if (Test-Path -LiteralPath $edgeProfile) {
            Remove-Item -LiteralPath $edgeProfile -Recurse -Force -ErrorAction SilentlyContinue
        }

        $edgeArgs = @(
            "--user-data-dir=`"$edgeProfile`"",
            "--no-first-run",
            "--no-default-browser-check",
            "--disable-sync",
            "--disable-features=Translate",
            "--new-window"
        )

        for ($i = 0; $i -lt $Tabs; $i++) { $edgeArgs += $Url }

        $edgeProcess = Start-Process -FilePath $edgePath -ArgumentList $edgeArgs -PassThru

        Write-Host "    chờ $WarmupSeconds giây cho trang ổn định…"
        Start-Sleep -Seconds $WarmupSeconds

        # Prefer the process tree: renderer command lines often do not contain
        # --user-data-dir, so command-line filtering would only count the browser
        # process and make Edge look unrealistically small.
        $edgeIds = @()
        if ($edgeProcess -and -not $edgeProcess.HasExited) {
            $edgeIds = @(Get-TreeIds -RootPid $edgeProcess.Id -Snapshot (Get-ProcessSnapshot))
        }

        if ($edgeIds.Count -le 1) {
            $needle = $edgeProfile.ToLowerInvariant()
            $edgeIds = @(
                Get-ProcessSnapshot |
                    Where-Object { $_.CommandLine -and $_.CommandLine.ToLowerInvariant().Contains($needle) } |
                    ForEach-Object { [int]$_.ProcessId }
            )
        }

        if ($edgeIds.Count -eq 0) {
            Write-Host "    Không thấy tiến trình Edge của profile bench (Edge có thể đã gộp vào cửa sổ sẵn có)." -ForegroundColor DarkYellow
        }
        else {
            Write-Host "    đo $Seconds giây ($($edgeIds.Count) tiến trình)…"
            $edge = Measure-Ids -Ids $edgeIds -Seconds $Seconds

            $rows += [pscustomobject]@{
                Scenario    = "Edge"
                Tabs        = $Tabs
                "RAM (MB)"  = $edge.WorkingSetMB
                Processes   = $edge.Processes
                "CPU giây"  = $edge.CpuSeconds
                "CPU 1 core %" = $edge.CpuOneCore
                "CPU toàn máy %" = [math]::Round($edge.CpuOneCore / $multiple, 1)
            }
        }
    }

    Write-Step "Kết quả"
    $rows | Format-Table -AutoSize | Out-String -Width 200 | Write-Host

    $csv = Join-Path $env:TEMP "ecobrowse-bench.csv"
    $rows | Export-Csv -LiteralPath $csv -NoTypeInformation -Append -Encoding UTF8
    Write-Host "CSV: $csv" -ForegroundColor DarkGray

    Write-Host ""
    Write-Host "Lưu ý khi đọc số:" -ForegroundColor DarkGray
    Write-Host "  · Số phụ thuộc trang, GPU, driver, Windows build và thời tiết của Chromium." -ForegroundColor DarkGray
    Write-Host "  · EcoBrowse giữ tối đa $(if ($MaxLiveViews -gt 0) { $MaxLiveViews } else { 5 }) WebView sống: mở 10 tab vẫn chỉ ~5 renderer." -ForegroundColor DarkGray
    Write-Host "  · 'CPU 1 core %' = mức dùng của một nhân; 'toàn máy %' chia cho $multiple nhân." -ForegroundColor DarkGray
    Write-Host "  · WebView2 dùng chung runtime với Edge nên sàn RAM luôn cao hơn trình duyệt native." -ForegroundColor DarkGray
}
finally {
    $env:ECOBROWSE_DATA = $oldData

    if (-not $KeepOpen) {
        if ($ecoProcess) { Stop-Tree -RootPid $ecoProcess.Id }

        if ($edgeProfile) {
            $edgeIds = @()
            if ($edgeProcess -and -not $edgeProcess.HasExited) {
                $edgeIds = @(Get-TreeIds -RootPid $edgeProcess.Id -Snapshot (Get-ProcessSnapshot))
            }

            if ($edgeIds.Count -eq 0) {
                $needle = $edgeProfile.ToLowerInvariant()
                $edgeIds = @(
                    Get-ProcessSnapshot |
                        Where-Object { $_.CommandLine -and $_.CommandLine.ToLowerInvariant().Contains($needle) } |
                        ForEach-Object { [int]$_.ProcessId }
                )
            }

            Stop-Ids -Ids $edgeIds
        }

        Start-Sleep -Milliseconds 600

        if ($isolated -and $benchData -and (Test-Path -LiteralPath $benchData)) {
            Remove-Item -LiteralPath $benchData -Recurse -Force -ErrorAction SilentlyContinue
        }

        if ($edgeProfile -and (Test-Path -LiteralPath $edgeProfile)) {
            Remove-Item -LiteralPath $edgeProfile -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
