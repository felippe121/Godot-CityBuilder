@echo off
rem Compila a solucao e abre o jogo direto (sem o editor).
rem Para usar outro Godot, defina a variavel GODOT_EXE antes de rodar.
setlocal
if "%GODOT_EXE%"=="" set "GODOT_EXE=D:\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe"

cd /d "%~dp0"

echo Compilando o jogo...
dotnet build CityBuilder.sln --nologo -v q -clp:ErrorsOnly
if errorlevel 1 (
    echo.
    echo Falha na compilacao. Veja os erros acima.
    pause
    exit /b 1
)

if not exist "%GODOT_EXE%" (
    echo.
    echo Godot nao encontrado em: %GODOT_EXE%
    echo Defina a variavel GODOT_EXE com o caminho do executavel.
    pause
    exit /b 1
)

echo Abrindo o jogo...
start "" "%GODOT_EXE%" --path .
endlocal
