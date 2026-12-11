# usb-diff.ps1 - watch which PnP devices disappear/appear (e.g. when pressing the USB switch button)
param([int]$Seconds = 180, [string]$Log = "$PSScriptRoot\usb-diff.log")

function Get-Snap {
    $h = @{}
    Get-CimInstance Win32_PnPEntity -Property PNPDeviceID, Name, PNPClass |
        ForEach-Object { $h[$_.PNPDeviceID] = "{0} [{1}]" -f $_.Name, $_.PNPClass }
    $h
}
"=== start $(Get-Date -Format s) ===" | Out-File $Log -Encoding utf8
$prev = Get-Snap
$end = (Get-Date).AddSeconds($Seconds)
$sawRemove = $false; $sawReturn = $false
while ((Get-Date) -lt $end) {
    Start-Sleep -Milliseconds 700
    $cur = Get-Snap
    foreach ($k in $prev.Keys) { if (-not $cur.ContainsKey($k)) { "$(Get-Date -Format HH:mm:ss) REMOVED  $k  $($prev[$k])" | Out-File $Log -Append -Encoding utf8; $sawRemove = $true } }
    foreach ($k in $cur.Keys)  { if (-not $prev.ContainsKey($k)) { "$(Get-Date -Format HH:mm:ss) ADDED    $k  $($cur[$k])"  | Out-File $Log -Append -Encoding utf8; if ($sawRemove) { $sawReturn = $true } } }
    $prev = $cur
    if ($sawReturn) { Start-Sleep -Seconds 5; $sawReturn = $false; $sawRemove = $false; "--- cykl zakonczony ---" | Out-File $Log -Append -Encoding utf8; break }
}
"=== koniec $(Get-Date -Format s) ===" | Out-File $Log -Append -Encoding utf8
Get-Content $Log
