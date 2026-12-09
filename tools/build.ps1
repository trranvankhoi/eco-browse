#requires -Version 5.1
<#
.SYNOPSIS
    Build + test EcoBrowse. Thêm -Publish để tạo bản chạy được (dist\EcoBrowse.exe).

.EXAMPLE
    .\tools\build.ps1

.EXAMPLE
    .\tools\build.ps1 -Publish

.EXAMPLE
    .\tools\build.ps1 -Publish -SelfContained
#>
[CmdletBinding()]
param(
    [switch]$Publish,
    [switch]$SelfContained,
    [switch]$SkipTests,
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Output = "dist"
)

$ErrorActionPreference = "Stop"

# Keep the small framework-dependent build in dist\ and put the self-contained
# one in dist\portable\ so the two never overwrite each other.
if ($SelfContained -and -not $PSBoundParameters.ContainsKey("Output")) {
    $Output = Join-Path "dist" "portable"
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    throw "Không tìm thấy 'dotnet' trong PATH. Cài .NET 8 SDK: https://dot.net/download"
}

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

try {
    Write-Host "==> dotnet $(& $dotnet.Source --version) ($Runtime / $Configuration)" -ForegroundColor Cyan

    if (-not $SkipTests) {
        Write-Host "==> Chạy test logic (EcoBrowse.Core)" -ForegroundColor Cyan
        & $dotnet.Source run --project src/EcoBrowse.Core.Tests -c $Configuration
        if ($LASTEXITCODE -ne 0) { throw "Test thất bại (exit $LASTEXITCODE)." }
    }

    if ($Publish) {
        Write-Host "==> Publish ra $Output\" -ForegroundColor Cyan

        $publishArgs = @(
            "publish", "src/EcoBrowse.App/EcoBrowse.App.csproj",
            "-c", $Configuration,
            "-r", $Runtime,
            "-p:PublishSingleFile=true",
            "-o", $Output
        )

        if (-not $SelfContained) {
            $publishArgs += "--self-contained=false"
        }
        else {
            # Keep native deps (WebView2Loader) inside the single exe. Without
            # this the runtime writes extra DLLs next to the executable.
            $publishArgs += "-p:IncludeNativeLibrariesForSelfExtract=true"
            $publishArgs += "-p:EnableCompressionInSingleFile=true"
        }

        & $dotnet.Source @publishArgs
        if ($LASTEXITCODE -ne 0) { throw "Publish thất bại (exit $LASTEXITCODE)." }

        $exe = Join-Path $root (Join-Path $Output "EcoBrowse.exe")
        if (Test-Path -LiteralPath $exe) {
            $size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 2)
            Write-Host "==> Xong: $exe ($size MB)" -ForegroundColor Green

            if ($CodeSign) {
                if (-not $CodeSignCertificate) {
                    throw "-CodeSign yêu cầu -CodeSignCertificate (ví dụ: 'CN=EcoBrowse')."
                }
                $signArgs = @("-Exe", $exe, "-Cert", $CodeSignCertificate, "-TimeStamp", $CodeSignTimeStamp)
                Write-Host "==> Bắt đầu ký số…" -ForegroundColor Cyan
                & "$PSScriptRoot/sign.ps1" @signArgs
                if ($LASTEXITCODE -ne 0) { throw "Ký số thất bại (exit $LASTEXITCODE)." }
            }
        }
    }
    else {
        Write-Host "==> Build EcoBrowse.App" -ForegroundColor Cyan
        & $dotnet.Source build src/EcoBrowse.App/EcoBrowse.App.csproj -c $Configuration
        if ($LASTEXITCODE -ne 0) { throw "Build thất bại (exit $LASTEXITCODE)." }
        Write-Host "==> Xong. Dùng -Publish để tạo dist\EcoBrowse.exe" -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
