$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$outDir = Join-Path $root "build"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$csFiles = Get-ChildItem -Path $src -Filter "*.cs" -Recurse | Select-Object -ExpandProperty FullName
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/unsafe+",
    "/win32manifest:$src\app.manifest",
    "/win32icon:$src\WeSnap.ico",
    "/out:$outDir\WeSnap.exe",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:$fw\System.Web.Extensions.dll",
    "/r:$fw\System.Runtime.WindowsRuntime.dll"
) + $csFiles

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}
Write-Output "Build succeeded: $outDir\WeSnap.exe ($((Get-Item "$outDir\WeSnap.exe").Length) bytes)"
