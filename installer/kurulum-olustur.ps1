# ================================================================================
#  Kurulum dosyasini olusturur (repo kokunden calistirilir):
#    installer\Output\Chatbot-Kurulum-<surum>.exe
#  Kullanim:
#    powershell -ExecutionPolicy Bypass -File installer\kurulum-olustur.ps1
# ================================================================================
param(
    [string]$Iscc = ""
)
$ErrorActionPreference = "Stop"

if (-not $Iscc) {
    $aday = @("$env:USERPROFILE\Desktop\Inno Setup 7\ISCC.exe") +
        (Get-ChildItem "C:\Program Files*\Inno Setup*\ISCC.exe" -ErrorAction SilentlyContinue | ForEach-Object FullName)
    $Iscc = $aday | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $Iscc) { throw "ISCC.exe bulunamadi. -Iscc ile yolunu verin." }
}

Write-Host "== Chatbot yayinlaniyor" -ForegroundColor Cyan
if (Test-Path publish\Chatbot) { Remove-Item publish\Chatbot -Recurse -Force }
dotnet publish src/Chatbot.WinForms -c Release -r win-x64 --self-contained false -o publish/Chatbot
if ($LASTEXITCODE -ne 0) { throw "dotnet publish basarisiz" }

Write-Host "== Kurulum derleniyor" -ForegroundColor Cyan
& $Iscc "installer\Chatbot.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup derlemesi basarisiz" }

Get-ChildItem installer\Output\*.exe | ForEach-Object { "{0}  {1:N1} MB" -f $_.Name, ($_.Length / 1MB) }
