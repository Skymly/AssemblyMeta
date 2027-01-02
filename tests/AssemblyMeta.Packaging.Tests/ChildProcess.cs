using System.Diagnostics;

namespace AssemblyMeta.Packaging.Tests;

internal static class ChildProcess
{
    internal static (int ExitCode, string Text) Run(ProcessStartInfo start, string step)
    {
        // Reused MSBuild workers can retain redirected pipes and temporary task DLLs.
        if (start.FileName == "dotnet")
        {
            start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        }

        var timer = Stopwatch.StartNew();
        using var process = Process.Start(start) ?? throw new InvalidOperationException("无法启动 " + start.FileName);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        var exit = timer.ElapsedMilliseconds;
        Trace(step, $"exit={exit} pid={process.Id}");
        var text = stdout.GetAwaiter().GetResult() + Environment.NewLine + stderr.GetAwaiter().GetResult();
        Trace(step, $"drain={timer.ElapsedMilliseconds - exit} pid={process.Id} code={process.ExitCode}");
        return (process.ExitCode, text);
    }

    private static readonly object Gate = new();

    private static void Trace(string step, string result)
    {
        if (Environment.GetEnvironmentVariable("AM_PACKAGING_TRACE") is { Length: > 0 } path)
        {
            lock (Gate)
            {
                File.AppendAllText(path, $"{DateTime.UtcNow:O} {step} {result}{Environment.NewLine}");
            }
        }
    }
}
