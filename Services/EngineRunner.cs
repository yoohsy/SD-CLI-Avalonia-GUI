using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SdCliAvaloniaAmd;

public sealed record GenerationRequest(
    string ModelPath,
    string FinalPrompt,
    string NegativePrompt,
    double Width,
    double Height,
    double Steps,
    double Cfg,
    double Seed,
    bool UseLora,
    string LoraPath,
    double LoraWeight,
    string InitImagePath,
    double InitImageStrength,
    string VaePath,
    string OutputPath,
    string MaskPath = "",
    IReadOnlyList<string>? ExtraArgs = null);

public sealed record VideoGenerationRequest(
    string DiffusionModelPath,
    string TextEncoderPath,
    string VaePath,
    string InitImagePath,
    string EndImagePath,
    string ClipVisionPath,
    string FinalPrompt,
    string NegativePrompt,
    double Width,
    double Height,
    double Steps,
    double Cfg,
    double Seed,
    int Frames,
    int Fps,
    string OutputPath,
    string PreviewPath,
    IReadOnlyList<string>? ExtraArgs = null);

public sealed record EngineResult(bool Success, string OutputPath, int ExitCode, string Message, bool OutOfMemory = false);

public sealed class EngineRunner
{
    private readonly object _outputLock = new();
    private readonly List<string> _recentOutput = new();
    private Process? _process;
    private bool _memoryError;
    private readonly string _enginePath;
    private StreamWriter? _runLog;

    /// <summary>Полный лог последнего запуска движка (команда + весь вывод).</summary>
    public static string RunLogPath => Path.Combine(SettingsService.SettingsFolder, "last_run.log");

    public EngineRunner()
    {
        _enginePath = ResolveEnginePath();
        EnsureExecutable();
    }

    public string EnginePath => _enginePath;

    public bool EngineExists => File.Exists(EnginePath);

    private static string ResolveEnginePath()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "engine", "sd-cli");
        if (File.Exists(local))
            return local;

        // Удобно при запуске из IDE: используем уже установленный движок.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = new[]
        {
            Path.Combine(home, "AI", "SD-CLI-Avalonia-AMD", "engine", "sd-cli"),
            Path.Combine(home, "AI", "sd-cli-gui", "engine", "sd-cli"),
            Path.Combine(home, "AI", "SD-CLI", "engine", "sd-cli"),
        };
        foreach (var installed in candidates)
        {
            if (File.Exists(installed))
                return installed;
        }

        return local;
    }

    private void EnsureExecutable()
    {
        if (!OperatingSystem.IsLinux() || !File.Exists(EnginePath))
            return;

        try
        {
            var mode = File.GetUnixFileMode(EnginePath);
            var execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            if ((mode & execute) != execute)
                File.SetUnixFileMode(EnginePath, mode | execute);
        }
        catch
        {
            // Если файл не исполняемый, процесс просто не запустится — сообщим об этом в логе.
        }
    }

    public void Cancel()
    {
        try
        {
            if (_process is { HasExited: false })
                _process.Kill(true);
        }
        catch
        {
            // Процесс мог завершиться между проверкой и вызовом Kill.
        }
    }

    public Task<EngineResult> RunAsync(
        GenerationRequest request,
        IProgress<string> log,
        CancellationToken cancellationToken,
        bool cpuOnly = false)
    {
        if (!File.Exists(EnginePath))
            return Task.FromResult(new EngineResult(false, request.OutputPath, -1, "Не найден engine/sd-cli"));

        var psi = CreateStartInfo();
        psi.ArgumentList.Add("-m");
        psi.ArgumentList.Add(request.ModelPath);
        psi.ArgumentList.Add("-p");
        psi.ArgumentList.Add(request.FinalPrompt.Replace("\"", ""));
        psi.ArgumentList.Add("-n");
        psi.ArgumentList.Add(request.NegativePrompt.Replace("\"", ""));
        psi.ArgumentList.Add("-W");
        psi.ArgumentList.Add(((int)request.Width).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-H");
        psi.ArgumentList.Add(((int)request.Height).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--steps");
        psi.ArgumentList.Add(((int)request.Steps).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--cfg-scale");
        psi.ArgumentList.Add(request.Cfg.ToString("0.0", CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--sampling-method");
        psi.ArgumentList.Add("dpm++2m");
        psi.ArgumentList.Add("--vae-tiling");
        // На RDNA1 Vulkan-декодер VAE падает с free(): invalid pointer.
        // CPU-декодирование медленнее, но стабильно на всех картах.
        psi.ArgumentList.Add("--backend");
        psi.ArgumentList.Add(cpuOnly ? "cpu" : "vae=cpu");
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add(((int)request.Seed).ToString(CultureInfo.InvariantCulture));

        if (!string.IsNullOrWhiteSpace(request.VaePath) && File.Exists(request.VaePath))
        {
            psi.ArgumentList.Add("--vae");
            psi.ArgumentList.Add(request.VaePath);
        }

        if (!string.IsNullOrWhiteSpace(request.InitImagePath))
        {
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(request.InitImagePath);
            psi.ArgumentList.Add("--strength");
            psi.ArgumentList.Add(request.InitImageStrength.ToString("0.00", CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrWhiteSpace(request.MaskPath) && File.Exists(request.MaskPath))
        {
            psi.ArgumentList.Add("--mask");
            psi.ArgumentList.Add(request.MaskPath);
        }

        if (request.UseLora && !string.IsNullOrWhiteSpace(request.LoraPath))
        {
            var loraDir = Path.GetDirectoryName(request.LoraPath);
            if (!string.IsNullOrEmpty(loraDir))
            {
                psi.ArgumentList.Add("--lora-model-dir");
                psi.ArgumentList.Add(loraDir);
            }
        }

        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add(request.OutputPath);

        if (request.ExtraArgs is { Count: > 0 })
        {
            foreach (var arg in request.ExtraArgs)
                psi.ArgumentList.Add(arg);
        }

        return RunProcessAsync(psi, request.OutputPath, log, cancellationToken);
    }

    public Task<EngineResult> RunVideoAsync(
        VideoGenerationRequest request,
        IProgress<string> log,
        CancellationToken cancellationToken,
        bool cpuOnly = false)
    {
        if (!File.Exists(EnginePath))
            return Task.FromResult(new EngineResult(false, request.OutputPath, -1, "Не найден engine/sd-cli"));

        var psi = CreateStartInfo();
        psi.ArgumentList.Add("-M");
        psi.ArgumentList.Add("vid_gen");
        psi.ArgumentList.Add("--diffusion-model");
        psi.ArgumentList.Add(request.DiffusionModelPath);

        if (!string.IsNullOrWhiteSpace(request.TextEncoderPath))
        {
            psi.ArgumentList.Add("--t5xxl");
            psi.ArgumentList.Add(request.TextEncoderPath);
        }

        if (!string.IsNullOrWhiteSpace(request.VaePath))
        {
            psi.ArgumentList.Add("--vae");
            psi.ArgumentList.Add(request.VaePath);
        }

        if (!string.IsNullOrWhiteSpace(request.ClipVisionPath))
        {
            psi.ArgumentList.Add("--clip_vision");
            psi.ArgumentList.Add(request.ClipVisionPath);
        }

        if (!string.IsNullOrWhiteSpace(request.InitImagePath))
        {
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(request.InitImagePath);
        }

        if (!string.IsNullOrWhiteSpace(request.EndImagePath))
        {
            psi.ArgumentList.Add("--end-img");
            psi.ArgumentList.Add(request.EndImagePath);
        }

        psi.ArgumentList.Add("-p");
        psi.ArgumentList.Add(request.FinalPrompt.Replace("\"", ""));
        psi.ArgumentList.Add("-n");
        psi.ArgumentList.Add(request.NegativePrompt.Replace("\"", ""));
        psi.ArgumentList.Add("-W");
        psi.ArgumentList.Add(((int)request.Width).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("-H");
        psi.ArgumentList.Add(((int)request.Height).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--steps");
        psi.ArgumentList.Add(((int)request.Steps).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--cfg-scale");
        psi.ArgumentList.Add(request.Cfg.ToString("0.0", CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--sampling-method");
        psi.ArgumentList.Add("dpm++2m");
        psi.ArgumentList.Add("--backend");
        psi.ArgumentList.Add(cpuOnly ? "cpu" : "vae=cpu");
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add(((int)request.Seed).ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--video-frames");
        psi.ArgumentList.Add(request.Frames.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--fps");
        psi.ArgumentList.Add(request.Fps.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--preview");
        psi.ArgumentList.Add("vae");
        psi.ArgumentList.Add("--preview-path");
        psi.ArgumentList.Add(request.PreviewPath);
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add(request.OutputPath);

        if (request.ExtraArgs is { Count: > 0 })
        {
            foreach (var arg in request.ExtraArgs)
                psi.ArgumentList.Add(arg);
        }

        return RunProcessAsync(psi, request.OutputPath, log, cancellationToken);
    }

    private ProcessStartInfo CreateStartInfo()
    {
        return new ProcessStartInfo
        {
            FileName = EnginePath,
            WorkingDirectory = Path.GetDirectoryName(EnginePath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
    }

    private async Task<EngineResult> RunProcessAsync(
        ProcessStartInfo psi,
        string outputPath,
        IProgress<string> log,
        CancellationToken cancellationToken)
    {
        var outputFolder = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputFolder))
            Directory.CreateDirectory(outputFolder);

        lock (_outputLock)
        {
            _recentOutput.Clear();
            _memoryError = false;
        }

        OpenRunLog(psi);

        using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _process = process;

        process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                Remember(e.Data);
                AppendRunLog(e.Data);
                log.Report(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                Remember("[err] " + e.Data);
                AppendRunLog("[err] " + e.Data);
                log.Report("[err] " + e.Data);
            }
        };

        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(true);
            }
            catch
            {
                // Игнорируем гонку завершения и отмены.
            }
        });

        try
        {
            if (!process.Start())
            {
                CloseRunLog("--- не удалось запустить sd-cli ---");
                return new EngineResult(false, outputPath, -1, "Не удалось запустить sd-cli");
            }
        }
        catch (Exception ex)
        {
            _process = null;
            CloseRunLog("--- не удалось запустить sd-cli: " + ex.Message + " ---");
            return new EngineResult(false, outputPath, -1, ex.Message);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            CloseRunLog("--- генерация отменена ---");
            return new EngineResult(false, outputPath, -2, "Генерация отменена");
        }
        finally
        {
            try { await process.WaitForExitAsync().ConfigureAwait(false); } catch { }
            process.CancelOutputRead();
            process.CancelErrorRead();
            _process = null;
        }

        var success = process.ExitCode == 0 && File.Exists(outputPath);
        var message = success
            ? "Готово"
            : process.ExitCode == 0
                ? "Файл результата не создан"
                : BuildFailureMessage(process.ExitCode);

        CloseRunLog("--- exit " + process.ExitCode.ToString(CultureInfo.InvariantCulture)
            + ", " + (success ? "OK" : "FAIL") + ": " + message + " ---");

        return new EngineResult(success, outputPath, process.ExitCode, message, _memoryError);
    }

    private void OpenRunLog(ProcessStartInfo psi)
    {
        try
        {
            Directory.CreateDirectory(SettingsService.SettingsFolder);
            var info = new FileInfo(RunLogPath);
            // Копим несколько последних запусков, но не даём файлу расти бесконечно.
            var append = info.Exists && info.Length < 2 * 1024 * 1024;
            var writer = new StreamWriter(RunLogPath, append, new UTF8Encoding(false))
            {
                AutoFlush = true
            };
            _runLog = writer;
            writer.WriteLine();
            writer.WriteLine("=== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ===");
            writer.WriteLine("$ " + DescribeCommand(psi));
            writer.WriteLine("---");
        }
        catch
        {
            // Лог не должен мешать генерации.
            _runLog = null;
        }
    }

    private void AppendRunLog(string line)
    {
        var writer = _runLog;
        if (writer is null)
            return;

        try
        {
            lock (_outputLock)
                writer.WriteLine(line);
        }
        catch
        {
            // Лог не должен мешать генерации.
        }
    }

    private void CloseRunLog(string summary)
    {
        var writer = _runLog;
        _runLog = null;
        if (writer is null)
            return;

        try
        {
            writer.WriteLine(summary);
            writer.Dispose();
        }
        catch
        {
            // Лог не должен мешать генерации.
        }
    }

    private static string DescribeCommand(ProcessStartInfo psi)
    {
        var parts = new List<string> { Quote(psi.FileName) };
        foreach (var argument in psi.ArgumentList)
            parts.Add(Quote(argument));
        return string.Join(" ", parts);
    }

    private static string Quote(string value)
    {
        if (value.Length > 0 && value.IndexOfAny(new[] { ' ', '\t', '"', '\'' }) < 0)
            return value;
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private void Remember(string line)
    {
        lock (_outputLock)
        {
            _recentOutput.Add(line);
            if (_recentOutput.Count > 60)
                _recentOutput.RemoveAt(0);
        }

        if (IsMemoryErrorLine(line))
            _memoryError = true;
    }

    private static bool IsMemoryErrorLine(string line)
    {
        return line.Contains("cannot make enough memory", StringComparison.OrdinalIgnoreCase)
            || line.Contains("failed during weight preparation", StringComparison.OrdinalIgnoreCase)
            || line.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
            || line.Contains("outofdevicememory", StringComparison.OrdinalIgnoreCase)
            || line.Contains("bad_alloc", StringComparison.OrdinalIgnoreCase);
    }

    private string BuildFailureMessage(int exitCode)
    {
        if (_memoryError)
            return "Недостаточно видеопамяти (VRAM). Закройте LM Studio или другие GPU-программы";

        string? lastError = null;
        lock (_outputLock)
        {
            for (var i = _recentOutput.Count - 1; i >= 0; i--)
            {
                var line = _recentOutput[i];
                if (line.Contains("[E]", StringComparison.Ordinal)
                    || line.Contains("error", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("failed", StringComparison.OrdinalIgnoreCase))
                {
                    lastError = line;
                    break;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(lastError))
        {
            var text = lastError.StartsWith("[err] ", StringComparison.Ordinal)
                ? lastError[6..]
                : lastError;
            if (text.Length > 220)
                text = text[..220] + "…";
            return "sd-cli: " + text;
        }

        return "sd-cli завершился с кодом " + exitCode.ToString(CultureInfo.InvariantCulture);
    }
}
