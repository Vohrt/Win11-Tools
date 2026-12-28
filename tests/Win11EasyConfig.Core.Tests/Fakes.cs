using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Catalog;
using Win11EasyConfig.Core.Services;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// In-memory registry that records every write/delete so apply results can be asserted.
/// Reads return the current (fake) state, mirroring the real registry.
/// </summary>
internal sealed class FakeRegistryService : IRegistryService
{
    private readonly Dictionary<(string Key, string Name), object> _values = new();
    private readonly Dictionary<string, IReadOnlyList<string>> _subKeys = new(StringComparer.OrdinalIgnoreCase);

    public void SetSubKeys(string keyPath, IReadOnlyList<string> names) =>
        _subKeys[keyPath] = names;

    public List<(string KeyPath, string ValueName, object? Value)> Writes { get; } = [];

    public List<(string KeyPath, string ValueName)> Deletes { get; } = [];

    public List<string> DeletedTrees { get; } = [];

    /// <summary>Seeds a value without recording it as a write (test setup).</summary>
    public void SetRaw(string keyPath, string valueName, object value) =>
        _values[(keyPath, valueName)] = value;

    public int? GetInt(string keyPath, string valueName) =>
        _values.TryGetValue((keyPath, valueName), out var value) && value is int i ? i : null;

    public string? GetString(string keyPath, string valueName) =>
        _values.TryGetValue((keyPath, valueName), out var value) ? value as string : null;

    public byte[]? GetBinary(string keyPath, string valueName) =>
        _values.TryGetValue((keyPath, valueName), out var value) && value is byte[] bytes
            ? (byte[])bytes.Clone()
            : null;

    public void SetInt(string keyPath, string valueName, int value)
    {
        Writes.Add((keyPath, valueName, value));
        _values[(keyPath, valueName)] = value;
    }

    public void SetString(string keyPath, string valueName, string value)
    {
        Writes.Add((keyPath, valueName, value));
        _values[(keyPath, valueName)] = value;
    }

    public void SetBinary(string keyPath, string valueName, byte[] value)
    {
        Writes.Add((keyPath, valueName, (byte[])value.Clone()));
        _values[(keyPath, valueName)] = (byte[])value.Clone();
    }

    public void DeleteValue(string keyPath, string valueName)
    {
        Deletes.Add((keyPath, valueName));
        _values.Remove((keyPath, valueName));
    }

    public void DeleteKeyTree(string keyPath)
    {
        DeletedTrees.Add(keyPath);
        foreach (var key in _values.Keys
                     .Where(k => k.Key.StartsWith(keyPath, StringComparison.OrdinalIgnoreCase))
                     .ToList())
        {
            _values.Remove(key);
        }
    }

    public IReadOnlyList<string> GetSubKeyNames(string keyPath) =>
        _subKeys.TryGetValue(keyPath, out var names) ? names : [];

    public IReadOnlyList<string> GetValueNames(string keyPath) =>
        _values.Keys
            .Where(k => string.Equals(k.Key, keyPath, StringComparison.OrdinalIgnoreCase))
            .Select(k => k.Name)
            .ToArray();
}

/// <summary>Command runner that never executes anything; commands and launches are recorded.</summary>
internal sealed class FakeCommandRunner : ICommandRunner
{
    public List<string> Launched { get; } = [];

    public List<string> CmdCommands { get; } = [];

    public List<string> PowerShellCommands { get; } = [];

    public Func<string, CancellationToken, Task<CommandResult>>? CmdHandler { get; set; }

    public Func<string, CancellationToken, Task<CommandResult>>? PowerShellHandler { get; set; }

    public Task<CommandResult> RunCmdAsync(string command, CancellationToken cancellationToken = default)
    {
        CmdCommands.Add(command);
        return CmdHandler is not null
            ? CmdHandler(command, cancellationToken)
            : Task.FromResult(new CommandResult(0, string.Empty, string.Empty));
    }

    public async Task<CommandResult> RunCmdAsync(
        string command,
        Action<string>? onOutputLine,
        CancellationToken cancellationToken = default)
    {
        var result = await RunCmdAsync(command, cancellationToken);
        if (onOutputLine is not null)
        {
            foreach (var line in result.Output.Split('\n'))
            {
                onOutputLine(line);
            }
        }

        return result;
    }

    public Task<CommandResult> RunPowerShellAsync(string command, CancellationToken cancellationToken = default)
    {
        PowerShellCommands.Add(command);
        return PowerShellHandler is not null
            ? PowerShellHandler(command, cancellationToken)
            : Task.FromResult(new CommandResult(0, string.Empty, string.Empty));
    }

    public void Launch(string fileName, string? arguments = null) =>
        Launched.Add(string.IsNullOrEmpty(arguments) ? fileName : $"{fileName} {arguments}");
}

/// <summary>Service manager fake with configurable snapshots and call tracking.</summary>
internal sealed class FakeWindowsServiceManager : IWindowsServiceManager
{
    private readonly Dictionary<string, ServiceSnapshot> _snapshots = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Started { get; } = [];

    public List<string> Stopped { get; } = [];

    public void SetService(string serviceName, ServiceSnapshot snapshot) =>
        _snapshots[serviceName] = snapshot;

    public ServiceSnapshot GetService(string serviceName) =>
        _snapshots.TryGetValue(serviceName, out var snapshot)
            ? snapshot
            : new ServiceSnapshot(Exists: false, StartupMode: ServiceStartupMode.Unknown, IsRunning: false);

    public Task SetStartupAsync(string serviceName, ServiceStartupMode mode, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task StartAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        Started.Add(serviceName);
        return Task.CompletedTask;
    }

    public Task StopAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        Stopped.Add(serviceName);
        return Task.CompletedTask;
    }
}

internal static class TestCatalog
{
    /// <summary>
    /// Builds the real catalog on top of fakes. <see cref="WindowsInfoService"/> and
    /// <see cref="ShellService"/> are stateless readers, so the real ones are fine here.
    /// </summary>
    public static TweakCatalog Create(
        FakeRegistryService? registry = null,
        FakeCommandRunner? commandRunner = null) =>
        new(registry ?? new FakeRegistryService(),
            commandRunner ?? new FakeCommandRunner(),
            new FakeWindowsServiceManager(),
            new WindowsInfoService(),
            new ShellService());
}
