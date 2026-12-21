// Servidor MCP local (stdio, JSON-RPC 2.0, uma mensagem JSON por linha) para o Godot-CityBuilder.
// Ferramentas: godot_version, godot_build, godot_test, godot_run_headless, godot_import.
// Configuração por variáveis de ambiente (opcionais):
//   GODOT_EXE          caminho do Godot de console (mono)
//   GODOT_PROJECT_DIR  raiz do projeto (pasta com project.godot)
// Sem essas variáveis, usa os caminhos padrão abaixo ou procura project.godot subindo a partir do diretório atual.

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

const string DefaultProjectDir = @"C:\Users\felip\Documents\Trabalho\Experimentos\Godot-CityBuilder";
const string DefaultGodotExe = @"D:\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe";
const string FallbackProtocolVersion = "2024-11-05";
const int DefaultFrames = 180;
const int MaxFrames = 100000;
const int VersionTimeoutMs = 30_000;
const int BuildTimeoutMs = 600_000;
const int TestTimeoutMs = 600_000;
const int RunTimeoutMs = 120_000;
const int ImportTimeoutMs = 300_000;

// stdout apenas para mensagens JSON-RPC; diagnósticos vão para stderr.
var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));

while (true)
{
    string? line;
    try
    {
        line = await stdin.ReadLineAsync();
    }
    catch (IOException)
    {
        break;
    }
    if (line is null) break; // cliente fechou o pipe
    if (string.IsNullOrWhiteSpace(line)) continue;

    JsonObject? response;
    try
    {
        response = await HandleMessageAsync(line);
    }
    catch (Exception ex)
    {
        // Nunca derrubar o servidor por causa de uma mensagem.
        Console.Error.WriteLine("[godot-mcp] erro: " + ex);
        response = Rpc.Error(null, -32603, "Erro interno: " + ex.Message);
    }

    if (response is not null)
        await stdout.WriteLineAsync(response.ToJsonString());
}

// ---------------------------------------------------------------------------
// JSON-RPC
// ---------------------------------------------------------------------------

static async Task<JsonObject?> HandleMessageAsync(string line)
{
    JsonNode? parsed;
    try
    {
        parsed = JsonNode.Parse(line);
    }
    catch (System.Text.Json.JsonException ex)
    {
        return Rpc.Error(null, -32700, "Parse error: " + ex.Message);
    }

    if (parsed is not JsonObject msg)
        return Rpc.Error(null, -32600, "Invalid Request: esperado objeto JSON.");

    // Respostas do cliente a requisições nossas (não usamos, mas ignoramos sem erro).
    bool hasId = msg.ContainsKey("id");
    string? method = msg["method"]?.GetValue<string>();
    if (method is null)
        return hasId && (msg.ContainsKey("result") || msg.ContainsKey("error"))
            ? null
            : Rpc.Error(msg["id"]?.DeepClone(), -32600, "Invalid Request: 'method' ausente.");

    // Notificações (sem id) nunca recebem resposta.
    if (!hasId)
        return null;

    var id = msg["id"]?.DeepClone();
    var p = msg["params"] as JsonObject;

    switch (method)
    {
        case "initialize":
        {
            var requested = p?["protocolVersion"]?.GetValue<string>();
            return Rpc.Result(id, new JsonObject
            {
                ["protocolVersion"] = string.IsNullOrEmpty(requested) ? FallbackProtocolVersion : requested,
                ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                ["serverInfo"] = new JsonObject { ["name"] = "godot-mcp", ["version"] = "1.0.0" },
                ["instructions"] = "Ferramentas para o projeto Godot-CityBuilder (Godot 4.8 mono, C#): versão do Godot, build, testes, execução headless e import.",
            });
        }

        case "ping":
            return Rpc.Result(id, new JsonObject());

        case "tools/list":
            return Rpc.Result(id, new JsonObject { ["tools"] = ToolList() });

        case "tools/call":
            return Rpc.Result(id, await CallToolAsync(p));

        default:
            return Rpc.Error(id, -32601, $"Method not found: {method}");
    }
}

// ---------------------------------------------------------------------------
// Ferramentas (definições)
// ---------------------------------------------------------------------------

static JsonArray ToolList()
{
    static JsonObject Tool(string name, string description, JsonObject properties) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["additionalProperties"] = false,
        },
    };



    return new JsonArray
    {
        Tool("godot_version",
            "Executa o Godot de console com --version e devolve a saída.",
            new JsonObject()),
        Tool("godot_build",
            "Executa 'dotnet build CityBuilder.sln --no-incremental' na raiz do projeto e devolve o resumo (sucesso, erros e avisos).",
            new JsonObject()),
        Tool("godot_test",
            "Executa 'dotnet test tests/CityBuilder.Tests.csproj' e devolve a contagem de aprovados e falhas (com a lista de testes que falharam).",
            new JsonObject()),
        Tool("godot_run_headless",
            "Executa o projeto em modo headless ('--headless --path <raiz> --quit-after <frames>') e devolve as linhas ERROR, WARNING e SCRIPT ERROR da saída. Timeout de 120 s.",
            new JsonObject
            {
                ["frames"] = new JsonObject
                {
                    ["type"] = "integer",
                    ["minimum"] = 1,
                    ["maximum"] = MaxFrames,
                    ["default"] = DefaultFrames,
                    ["description"] = "Quantidade de frames antes de encerrar (--quit-after). Padrão: 180.",
                },
            }),
        Tool("godot_import",
            "Executa 'Godot --headless --path <raiz> --import' para reimportar os recursos e devolve o resultado (código de saída, erros e avisos).",
            new JsonObject()),
    };
}

// ---------------------------------------------------------------------------
// tools/call
// ---------------------------------------------------------------------------

static async Task<JsonObject> CallToolAsync(JsonObject? p)
{
    var name = p?["name"]?.GetValue<string>();
    var args = p?["arguments"] as JsonObject ?? new JsonObject();

    try
    {
        var output = name switch
        {
            "godot_version" => await GodotVersionAsync(),
            "godot_build" => await GodotBuildAsync(),
            "godot_test" => await GodotTestAsync(),
            "godot_run_headless" => await GodotRunHeadlessAsync(args),
            "godot_import" => await GodotImportAsync(),
            _ => null,
        };

        if (output is null)
            throw new ToolException($"Ferramenta desconhecida: {name}");

        return ToolResult(output.Text, output.IsError);
    }
    catch (ToolException ex)
    {
        return ToolResult(ex.Message, isError: true);
    }
    catch (Exception ex)
    {
        return ToolResult("Erro ao executar a ferramenta: " + ex.Message, isError: true);
    }
}

static JsonObject ToolResult(string text, bool isError) => new()
{
    ["content"] = new JsonArray
    {
        new JsonObject { ["type"] = "text", ["text"] = text.Replace("\r\n", "\n") },
    },
    ["isError"] = isError,
};

// ---------------------------------------------------------------------------
// Ferramentas (implementação)
// ---------------------------------------------------------------------------

static async Task<ToolOutput> GodotVersionAsync()
{
    var exe = GodotExe();
    var r = await RunProcessAsync(exe, ["--version"], ProjectRoot(), VersionTimeoutMs);
    var text = Header($"godot --version", r) + "\n" + Trim(r.Output);
    return new ToolOutput(text, IsFailure(r));
}

static async Task<ToolOutput> GodotBuildAsync()
{
    var root = ProjectRoot();
    var r = await RunProcessAsync("dotnet", ["build", "CityBuilder.sln", "--no-incremental"], root, BuildTimeoutMs);
    var lines = Lines(r.Output).ToList();

    var errors = lines.Where(l => Regex.IsMatch(l, @":\s*error\s", RegexOptions.IgnoreCase)).Distinct().ToList();
    var warnings = lines.Where(l => Regex.IsMatch(l, @":\s*warning\s", RegexOptions.IgnoreCase)).Distinct().ToList();

    // Contagens do resumo do MSBuild ("0 Error(s)" / "0 Warning(s)") têm prioridade sobre a contagem de linhas.
    int errorCount = SummaryCount(lines, "Error") ?? errors.Count;
    int warningCount = SummaryCount(lines, "Warning") ?? warnings.Count;

    bool succeeded = !r.TimedOut && r.ExitCode == 0 && errorCount == 0;
    var sb = new StringBuilder();
    sb.AppendLine(r.TimedOut ? "Build: TIMEOUT" : succeeded ? "Build: SUCESSO" : "Build: FALHOU");
    sb.AppendLine(Header("dotnet build CityBuilder.sln --no-incremental", r));
    sb.AppendLine($"Erros: {errorCount} | Avisos: {warningCount}");

    if (errors.Count > 0)
    {
        sb.AppendLine();
        sb.AppendLine("Erros (únicos, até 50):");
        foreach (var e in errors.Take(50)) sb.AppendLine("  " + e);
    }
    if (warnings.Count > 0)
    {
        sb.AppendLine();
        sb.AppendLine($"Avisos (únicos: {warnings.Count}, até 20):");
        foreach (var w in warnings.Take(20)) sb.AppendLine("  " + w);
    }
    if (!succeeded && errors.Count == 0)
    {
        sb.AppendLine();
        sb.AppendLine("Últimas linhas da saída:");
        sb.AppendLine(Tail(lines, 30));
    }

    return new ToolOutput(sb.ToString().TrimEnd(), !succeeded);
}

static async Task<ToolOutput> GodotTestAsync()
{
    var root = ProjectRoot();
    var r = await RunProcessAsync("dotnet", ["test", "tests/CityBuilder.Tests.csproj"], root, TestTimeoutMs);
    var lines = Lines(r.Output).ToList();

    // Resumo do VSTest: "Passed!  - Failed:     0, Passed:    12, Skipped:     0, Total:    12, Duration: ..."
    // ou "Failed!  - Failed: 1, ...". A última ocorrência vale (uma por projeto de teste).
    var summaryRx = new Regex(@"(Passed|Failed)!\s+-\s+Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*(\d+),\s*Total:\s*(\d+)");
    Match? last = null;
    foreach (var l in lines)
    {
        var m = summaryRx.Match(l);
        if (m.Success) last = m;
    }

    var failedTests = lines
        .Where(l => Regex.IsMatch(l, @"^\s*Failed\s+\S+"))
        .Distinct()
        .ToList();

    var sb = new StringBuilder();
    if (r.TimedOut)
    {
        sb.AppendLine("Testes: TIMEOUT (processo encerrado).");
    }
    else if (last is not null)
    {
        int failed = int.Parse(last.Groups[2].Value);
        int passed = int.Parse(last.Groups[3].Value);
        int skipped = int.Parse(last.Groups[4].Value);
        int total = int.Parse(last.Groups[5].Value);
        sb.AppendLine($"Aprovados: {passed} | Falhas: {failed} | Ignorados: {skipped} | Total: {total}");
    }
    else
    {
        sb.AppendLine("Não foi possível obter a contagem de testes (provável falha de build).");
    }

    sb.AppendLine(Header("dotnet test tests/CityBuilder.Tests.csproj", r));

    if (failedTests.Count > 0)
    {
        sb.AppendLine();
        sb.AppendLine("Testes com falha:");
        foreach (var t in failedTests.Take(50)) sb.AppendLine("  " + t.Trim());
    }

    bool failure = r.TimedOut || r.ExitCode != 0 || last is null || int.Parse(last.Groups[2].Value) > 0;
    if (last is null || r.TimedOut)
    {
        sb.AppendLine();
        sb.AppendLine("Últimas linhas da saída:");
        sb.AppendLine(Tail(lines, 30));
    }

    return new ToolOutput(sb.ToString().TrimEnd(), failure);
}

static async Task<ToolOutput> GodotRunHeadlessAsync(JsonObject args)
{
    int frames = DefaultFrames;
    var framesNode = args["frames"];
    if (framesNode is not null)
    {
        if (framesNode is not JsonValue v || !v.TryGetValue<int>(out frames) || frames < 1 || frames > MaxFrames)
            throw new ToolException($"Parâmetro 'frames' inválido: informe um inteiro entre 1 e {MaxFrames}.");
    }

    var root = ProjectRoot();
    var exe = GodotExe();
    var r = await RunProcessAsync(exe,
        ["--headless", "--path", root, "--quit-after", frames.ToString()],
        root, RunTimeoutMs);

    var lines = Lines(r.Output).ToList();
    var flagged = FlagLines(lines);
    int errorCount = lines.Count(l => l.Contains("ERROR"));

    var sb = new StringBuilder();
    sb.AppendLine(r.TimedOut
        ? $"Execução headless (frames={frames}): TIMEOUT após {RunTimeoutMs / 1000} s"
        : $"Execução headless (frames={frames}): código de saída {r.ExitCode}");
    sb.AppendLine($"Linhas de saída: {lines.Count} | ERROR/SCRIPT ERROR: {errorCount} | WARNING: {lines.Count(l => l.Contains("WARNING"))}");

    if (flagged.Count == 0)
    {
        sb.AppendLine("Nenhuma linha ERROR, WARNING ou SCRIPT ERROR na saída.");
    }
    else
    {
        sb.AppendLine();
        sb.AppendLine("ERROR / WARNING / SCRIPT ERROR:");
        foreach (var l in flagged.Take(200)) sb.AppendLine(l);
        if (flagged.Count > 200) sb.AppendLine($"... (+{flagged.Count - 200} linhas omitidas)");
    }

    bool failure = r.TimedOut || r.ExitCode != 0 || errorCount > 0;
    return new ToolOutput(sb.ToString().TrimEnd(), failure);
}

static async Task<ToolOutput> GodotImportAsync()
{
    var root = ProjectRoot();
    var exe = GodotExe();
    var r = await RunProcessAsync(exe, ["--headless", "--path", root, "--import"], root, ImportTimeoutMs);

    var lines = Lines(r.Output).ToList();
    var flagged = FlagLines(lines);
    int errorCount = lines.Count(l => l.Contains("ERROR"));

    var sb = new StringBuilder();
    sb.AppendLine(r.TimedOut
        ? $"Import: TIMEOUT após {ImportTimeoutMs / 1000} s"
        : $"Import: código de saída {r.ExitCode} ({(errorCount == 0 && r.ExitCode == 0 ? "SUCESSO" : "COM ERROS")})");
    sb.AppendLine($"Linhas de saída: {lines.Count} | ERROR/SCRIPT ERROR: {errorCount} | WARNING: {lines.Count(l => l.Contains("WARNING"))}");

    if (flagged.Count > 0)
    {
        sb.AppendLine();
        sb.AppendLine("ERROR / WARNING / SCRIPT ERROR:");
        foreach (var l in flagged.Take(200)) sb.AppendLine(l);
        if (flagged.Count > 200) sb.AppendLine($"... (+{flagged.Count - 200} linhas omitidas)");
    }
    else
    {
        sb.AppendLine("Nenhuma linha ERROR, WARNING ou SCRIPT ERROR na saída.");
    }

    if (lines.Count > 0)
    {
        sb.AppendLine();
        sb.AppendLine("Últimas linhas da saída:");
        sb.AppendLine(Tail(lines, 15));
    }

    bool failure = r.TimedOut || r.ExitCode != 0 || errorCount > 0;
    return new ToolOutput(sb.ToString().TrimEnd(), failure);
}

// ---------------------------------------------------------------------------
// Helpers
// ---------------------------------------------------------------------------

static string ProjectRoot()
{
    var env = Environment.GetEnvironmentVariable("GODOT_PROJECT_DIR");
    if (!string.IsNullOrWhiteSpace(env))
    {
        var given = Path.GetFullPath(env.Trim());
        if (!Directory.Exists(given))
            throw new ToolException($"GODOT_PROJECT_DIR aponta para uma pasta inexistente: {given}");
        return given;
    }

    // Procura project.godot subindo a partir do diretório de execução e do diretório do assembly.
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "project.godot")))
                return dir.FullName;
            dir = dir.Parent;
        }
    }

    if (!Directory.Exists(DefaultProjectDir))
        throw new ToolException($"Raiz do projeto não encontrada: {DefaultProjectDir} (defina GODOT_PROJECT_DIR).");
    return DefaultProjectDir;
}

static string GodotExe()
{
    var env = Environment.GetEnvironmentVariable("GODOT_EXE");
    var path = string.IsNullOrWhiteSpace(env) ? DefaultGodotExe : env.Trim().Trim('"');
    if (!File.Exists(path))
        throw new ToolException($"Executável do Godot não encontrado: {path} (defina GODOT_EXE com o Godot de console).");
    return path;
}

// Executa um processo sem depender do stdin do servidor MCP. Stdout e stderr são combinados na ordem de chegada.
static async Task<ProcResult> RunProcessAsync(string fileName, string[] args, string workDir, int timeoutMs)
{
    var psi = new ProcessStartInfo(fileName)
    {
        WorkingDirectory = workDir,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };
    foreach (var a in args) psi.ArgumentList.Add(a);
    // Saída em inglês facilita a leitura do resumo do dotnet test.
    psi.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
    psi.Environment["DOTNET_NOLOGO"] = "1";

    using var proc = new Process { StartInfo = psi };
    var output = new StringBuilder();
    var sync = new object();
    void Append(string? data)
    {
        if (data is null) return;
        lock (sync) output.AppendLine(data);
    }
    proc.OutputDataReceived += (_, e) => Append(e.Data);
    proc.ErrorDataReceived += (_, e) => Append(e.Data);

    try
    {
        if (!proc.Start())
            throw new ToolException($"Não foi possível iniciar o processo: {fileName}");
    }
    catch (System.ComponentModel.Win32Exception ex)
    {
        throw new ToolException($"Não foi possível iniciar {fileName}: {ex.Message}");
    }

    proc.StandardInput.Close();
    proc.BeginOutputReadLine();
    proc.BeginErrorReadLine();

    bool timedOut = false;
    using var cts = new CancellationTokenSource(timeoutMs);
    try
    {
        await proc.WaitForExitAsync(cts.Token);
    }
    catch (OperationCanceledException)
    {
        timedOut = true;
        try { proc.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        using var killCts = new CancellationTokenSource(10_000);
        try { await proc.WaitForExitAsync(killCts.Token); } catch (OperationCanceledException) { }
    }

    string text;
    lock (sync) text = output.ToString();
    int exitCode = timedOut ? -1 : proc.ExitCode;
    return new ProcResult(exitCode, text, timedOut);
}

static bool IsFailure(ProcResult r) => r.TimedOut || r.ExitCode != 0;

static string Header(string command, ProcResult r)
{
    var status = r.TimedOut ? "TIMEOUT" : $"código de saída {r.ExitCode}";
    return $"Comando: {command} | {status}";
}

static IEnumerable<string> Lines(string s) =>
    s.Replace("\r\n", "\n").Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.TrimEnd());

static string Trim(string s) => s.Trim();

static string Tail(IList<string> lines, int count)
{
    var skip = Math.Max(0, lines.Count - count);
    return string.Join("\n", lines.Skip(skip));
}

// Linhas com ERROR / WARNING, mais a linha "   at: ..." que o Godot imprime logo depois de um erro de script.
static List<string> FlagLines(IList<string> lines)
{
    var result = new List<string>();
    for (int i = 0; i < lines.Count; i++)
    {
        var l = lines[i];
        if (!(l.Contains("ERROR") || l.Contains("WARNING"))) continue;
        result.Add(l);
        if (i + 1 < lines.Count && lines[i + 1].TrimStart().StartsWith("at:"))
            result.Add(lines[i + 1]);
    }
    return result;
}

// Lê "N Error(s)" / "N Warning(s)" do resumo do MSBuild (última ocorrência).
static int? SummaryCount(IEnumerable<string> lines, string kind)
{
    var rx = new Regex(@"^\s*(\d+)\s+" + kind + @"\(s\)", RegexOptions.IgnoreCase);
    int? found = null;
    foreach (var l in lines)
    {
        var m = rx.Match(l);
        if (m.Success) found = int.Parse(m.Groups[1].Value);
    }
    return found;
}

// ---------------------------------------------------------------------------
// Tipos (declarados por último: top-level statements precisam vir antes de tipos)
// ---------------------------------------------------------------------------

static class Rpc
{
    public static JsonObject Result(JsonNode? id, JsonNode result) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["result"] = result,
    };

    public static JsonObject Error(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
    };
}

sealed record ToolOutput(string Text, bool IsError);

sealed class ToolException(string message) : Exception(message);

sealed record ProcResult(int ExitCode, string Output, bool TimedOut);
