# Builds BraviaRemote.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# Usage:  powershell -ExecutionPolicy Bypass -File build.ps1 [-Out path\to\BraviaRemote.exe]
param([string]$Out = "$PSScriptRoot\BraviaRemote.exe")
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Push-Location $PSScriptRoot
try {
    & "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:sony.ico "/out:$Out" `
        /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
        "/r:$fw\System.Runtime.dll" "/r:$fw\System.Threading.Tasks.dll" `
        BraviaRemote.cs Tv.cs TvStream.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
    "Built $Out"
} finally { Pop-Location }
