#requires -Version 5.1
<#
.SYNOPSIS
    Ký số file EcoBrowse.exe bằng signtool.exe (Windows, cần chứng chỉ code signing).

.EXAMPLE
    .\tools\sign.ps1 -Exe dist\portable\EcoBrowse.exe -Cert "CN=EcoBrowse"

.EXAMPLE
    .\tools\sign.ps1 -Exe dist\portable\EcoBrowse.exe -Cert "CN=EcoBrowse" -TimeStamp "http://timestamp.digicert.com"

.NOTES
    Yêu cầu signtool.exe (Windows SDK / Visual Studio) có trong PATH.
    Nếu không có chứng chỉ, hãy bỏ qua bước này — bản portable vẫn chạy bình thường,
    chỉ có thể bị SmartScreen cảnh báo trên lần đầu chạy.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [string]$Exe,

    [Parameter(Mandatory=$true)]
    [string]$Cert,

    [string]$TimeStamp = "http://timestamp.digicert.com",

    [string]$Description = "EcoBrowse — trình duyệt nhẹ, riêng tư",

    [string]$Url = "https://github.com/trranvankhoi/eco-browse"
)

$ErrorActionPreference = "Stop"

$signtool = Get-Command signtool -ErrorAction SilentlyContinue
if (-not $signtool) {
    throw "Không tìm thấy 'signtool.exe' trong PATH. Cài Windows SDK hoặc Visual Studio."
}

if (-not (Test-Path -LiteralPath $Exe)) {
    throw "Không tìm thấy file: $Exe"
}

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    Write-Host "==> Ký số: $Exe" -ForegroundColor Cyan
    Write-Host "    Chứng chỉ: $Cert" -ForegroundColor Gray
    Write-Host "    Timestamp: $TimeStamp" -ForegroundColor Gray

    $args = @(
        "sign",
        "/a",                                   # Tự chọn chứng chỉ phù hợp từ store
        "/n", $Cert,                            # Tên chủ thể chứng chỉ
        "/tr", $TimeStamp,                      # Máy chủ dấu thời gian
        "/td", "SHA256",                        # Hash algoritm cho timestamp
        "/fd", "SHA256",                        # File digest algorithm
        "/d", $Description,                     # Mô tả
        "/du", $Url,                            # URL thông tin publisher
        $Exe
    )

    & $signtool.Source @args
    if ($LASTEXITCODE -ne 0) { throw "Ký số thất bại (exit $LASTEXITCODE)." }

    # Xác minh chữ ký sau khi ký.
    Write-Host "==> Xác minh chữ ký…" -ForegroundColor Cyan
    & $signtool.Source verify /pa $Exe
    if ($LASTEXITCODE -ne 0) { throw "Xác minh chữ ký thất bại (exit $LASTEXITCODE)." }

    Write-Host "==> Đã ký và xác minh thành công: $Exe" -ForegroundColor Green
}
finally {
    Pop-Location
}
