using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Win11EasyConfig.Core.Abstractions;

namespace Win11EasyConfig.Core.Services;

/// <summary>
/// Runs console commands without ever showing a window. Output is captured asynchronously so a
/// chatty command (DISM, netsh) cannot deadlock by filling the pipe buffer.
/// </summary>
public sealed class CommandRunner : ICommandRunner
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly Encoding CmdEncoding = ResolveOemEncoding();

    [DllImport("kernel32.dll")]
    private static extern uint GetOEMCP();

    public Task<CommandResult> RunCmdAsync(string command, CancellationToken cancellationToken = default) =>
        RunAsync("cmd.exe", $"/d /c {command}", CmdEncoding, onOutputLine: null, cancellationToken);

    public Task<CommandResult> RunCmdAsync(
        string command,
        Action<string>? onOutputLine,
        CancellationToken cancellationToken = default) =>
        RunAsync("cmd.exe", $"/d /c {command}", CmdEncoding, onOutputLine, cancellationToken);

    public Task<CommandResult> RunPowerShellAsync(string command, CancellationToken cancellationToken = default)
    {
        // Force UTF-8 output and pass the script via -EncodedCommand so quotes and non-ASCII
        // characters never get mangled by the command-line parser or the system OEM code page.
        var wrapped =
            "[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false); " +
            "$OutputEncoding = [System.Text.UTF8Encoding]::new($false); " +
            command;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));
        return RunAsync(
            "powershell.exe",
            $"-NoLogo -NoProfile -NonInteractive -EncodedCommand {encoded}",
            Utf8NoBom,
            onOutputLine: null,
            cancellationToken);
    }

    public void Launch(string fileName, string? arguments = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments ?? string.Empty,
            UseShellExecute = true
        };

        Process.Start(startInfo);
    }

    private static Encoding ResolveOemEncoding()
    {
        try
        {
            var oemCodePage = (int)GetOEMCP();
            if (oemCodePage > 0)
            {
                return CodePagesEncodingProvider.Instance.GetEncoding(oemCodePage) ?? Utf8NoBom;
            }
        }
        catch
        {
            // Fall back to UTF-8 if code page resolution fails on an unusual host.
        }

        return Utf8NoBom;
    }

    private static async Task<CommandResult> RunAsync(
        string fileName,
        string arguments,
        Encoding outputEncoding,
        Action<string>? onOutputLine,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = outputEncoding,
            StandardErrorEncoding = outputEncoding
        };

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stdout.AppendLine(e.Data);
                onOutputLine?.Invoke(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                stderr.AppendLine(e.Data);
                onOutputLine?.Invoke(e.Data);
            }
        };

        if (!process.Start())
        {
            return new CommandResult(-1, string.Empty, $"Failed to start {fileName}.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        return new CommandResult(process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best effort only.
        }
    }
}
