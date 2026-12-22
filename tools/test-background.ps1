# Roda os testes do projeto em segundo plano, sem abrir janela e sem tirar o foco do mouse.
#
# - Testes xUnit (dotnet test): processo de console, sem janela do Godot.
# - Smoke test do Godot: --headless (sem janela, sem render), so carrega a cena principal por alguns quadros.
#
# Uso (PowerShell, a partir da raiz do projeto):
#   powershell -ExecutionPolicy Bypass -File tools/test-background.ps1
# Saida: tools/test-background.log (ignorado pelo git).

param(
    [string]$GodotExe = $(if ($env:GODOT_EXE) { $env:GODOT_EXE } else { "D:\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" }),
    [int]$SmokeFrames = 120
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $root "tools/test-background.log"
Set-Location $root

$failed = $false

"== dotnet test  $(Get-Date -Format s)" | Out-File $log -Encoding utf8
& dotnet test tests/CityBuilder.Tests.csproj --nologo -v minimal *>> $log
if ($LASTEXITCODE -ne 0) { $failed = $true }

if (Test-Path $GodotExe) {
    "== godot --headless smoke  $(Get-Date -Format s)" | Out-File $log -Append -Encoding utf8
    & $GodotExe --headless --path $root --quit-after $SmokeFrames *>> $log
    if ($LASTEXITCODE -ne 0) { $failed = $true }
} else {
    "Godot nao encontrado em $GodotExe; smoke test pulado." | Out-File $log -Append -Encoding utf8
}

if ($failed) { Write-Output "FALHOU. Veja $log"; exit 1 }
Write-Output "OK. Veja $log"
exit 0
