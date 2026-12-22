# Roda os testes do projeto em segundo plano, sem tomar o foco do mouse.
#
# 1. Testes xUnit (dotnet test): processo de console, sem janela.
# 2. Smoke test do Godot: --headless, só carrega o projeto por alguns quadros.
# 3. Suíte visual (opcional, -SkipVisual para pular): abre o Godot com janela MINIMIZADA
#    (não ganha foco), roda os cenários com seed fixa, salva PNGs em tools/visual-out/
#    e confere pixels (contorno da obra, paleta) e estado (membros dentro da oca).
#
# Uso (PowerShell, a partir da raiz do projeto):
#   powershell -ExecutionPolicy Bypass -File tools/test-background.ps1
# Saida: tools/test-background.log (ignorado pelo git) e tools/visual-out/ (ignorado pelo git).

param(
    [string]$GodotExe = $(if ($env:GODOT_EXE) { $env:GODOT_EXE } else { "D:\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" }),
    [int]$SmokeFrames = 120,
    [switch]$SkipVisual
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $root "tools/test-background.log"
$visualDir = Join-Path $root "tools/visual-out"
Set-Location $root

$failed = $false

"== dotnet test  $(Get-Date -Format s)" | Out-File $log -Encoding utf8
& dotnet test tests/CityBuilder.Tests.csproj --nologo -v minimal *>> $log
if ($LASTEXITCODE -ne 0) { $failed = $true }

if (Test-Path $GodotExe) {
    "== godot --headless smoke  $(Get-Date -Format s)" | Out-File $log -Append -Encoding utf8
    & $GodotExe --headless --path $root --quit-after $SmokeFrames *>> $log
    if ($LASTEXITCODE -ne 0) { $failed = $true }

    if (-not $SkipVisual) {
        "== suite visual (janela minimizada)  $(Get-Date -Format s)" | Out-File $log -Append -Encoding utf8
        & $GodotExe --path $root --windowed --minimized -- "--visual-suite=$visualDir" *>> $log
        if ($LASTEXITCODE -ne 0) { $failed = $true }
    }
} else {
    "Godot nao encontrado em $GodotExe; smoke e suite visual pulados." | Out-File $log -Append -Encoding utf8
}

if ($failed) { Write-Output "FALHOU. Veja $log"; exit 1 }
Write-Output "OK. Veja $log"
exit 0
