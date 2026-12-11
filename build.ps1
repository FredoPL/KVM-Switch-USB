# Builds KvmSwitch.exe with the C# compiler that ships with .NET Framework 4.x (no SDK needed).
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /codepage:65001 /optimize+ `
    /out:"$PSScriptRoot\KvmSwitch.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll `
    "$PSScriptRoot\src\KvmSwitch.cs"
if ($LASTEXITCODE -eq 0) { Write-Host "OK: $PSScriptRoot\KvmSwitch.exe" } else { exit $LASTEXITCODE }
