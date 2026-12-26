using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Covers the F1-F6 feature expansion: Win11 AI/ad governance, core privacy/telemetry,
/// Windows Update deferral, reversible Edge policies, gaming/power tuning, and network utilities.
/// </summary>
public class FeatureExpansionTests
{
    [Theory]
    [InlineData("privacy.copilotPolicy")]
    [InlineData("privacy.windowsRecall")]
    [InlineData("privacy.clickToDo")]
    [InlineData("privacy.notepadAi")]
    [InlineData("privacy.paintAi")]
    [InlineData("privacy.consumerFeatures")]
    [InlineData("privacy.lockScreenTips")]
    [InlineData("privacy.oobeSuggestions")]
    [InlineData("privacy.startRecommendations")]
    [InlineData("explorer.syncProviderNotifications")]
    [InlineData("privacy.telemetryPolicy")]
    [InlineData("privacy.activityHistory")]
    [InlineData("privacy.clipboardCloudSync")]
    [InlineData("privacy.errorReporting")]
    [InlineData("system.autoRebootAfterUpdate")]
    [InlineData("performance.gameMode")]
    [InlineData("performance.mouseAcceleration")]
    [InlineData("performance.stickyKeysShortcut")]
    public async Task New_positive_feature_toggles_default_on_and_round_trip(string tweakId)
    {
        var registry = new FakeRegistryService();
        var catalog = TestCatalog.Create(registry);
        var tweak = catalog.FindTweak(tweakId);

        Assert.NotNull(tweak);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(TweakState.On, await tweak!.GetStateAsync(ct));

        Assert.True((await tweak.ApplyAsync(false, ct)).Success);
        Assert.Equal(TweakState.Off, await tweak.GetStateAsync(ct));

        Assert.True((await tweak.ApplyAsync(true, ct)).Success);
        Assert.Equal(TweakState.On, await tweak.GetStateAsync(ct));
    }

    [Fact]
    public async Task Hags_toggle_uses_value_2_for_on_and_1_for_off()
    {
        const string key = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        var registry = new FakeRegistryService();
        var catalog = TestCatalog.Create(registry);
        var hags = catalog.FindTweak("performance.hags")!;
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(TweakState.Off, await hags.GetStateAsync(ct));

        Assert.True((await hags.ApplyAsync(true, ct)).Success);
        Assert.Equal(2, registry.GetInt(key, "HwSchMode"));
        Assert.Equal(TweakState.On, await hags.GetStateAsync(ct));

        Assert.True((await hags.ApplyAsync(false, ct)).Success);
        Assert.Equal(1, registry.GetInt(key, "HwSchMode"));
        Assert.Equal(TweakState.Off, await hags.GetStateAsync(ct));
    }

    [Fact]
    public async Task StickyKeys_toggle_preserves_other_accessibility_flag_bits()
    {
        const string key = @"HKEY_CURRENT_USER\Control Panel\Accessibility\StickyKeys";
        var registry = new FakeRegistryService();
        registry.SetRaw(key, "Flags", "62"); // 62 = 58 | 4 (SKF_HOTKEYACTIVE)

        var catalog = TestCatalog.Create(registry);
        var tweak = catalog.FindTweak("performance.stickyKeysShortcut")!;
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(TweakState.On, await tweak.GetStateAsync(ct));

        Assert.True((await tweak.ApplyAsync(false, ct)).Success);
        Assert.Equal("58", registry.GetString(key, "Flags"));
        Assert.Equal(TweakState.Off, await tweak.GetStateAsync(ct));

        Assert.True((await tweak.ApplyAsync(true, ct)).Success);
        Assert.Equal("62", registry.GetString(key, "Flags"));
        Assert.Equal(TweakState.On, await tweak.GetStateAsync(ct));
    }

    [Fact]
    public async Task Update_channel_choice_writes_and_clears_deferral_policies()
    {
        const string key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        var registry = new FakeRegistryService();
        var catalog = TestCatalog.Create(registry);
        var choice = catalog.AllChoices.Single(c => c.Id == "system.updateChannel");
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(0, await choice.GetSelectedIndexAsync(ct));

        Assert.True((await choice.ApplyAsync(1, ct)).Success);
        Assert.Equal(1, await choice.GetSelectedIndexAsync(ct));
        Assert.Equal(365, registry.GetInt(key, "DeferFeatureUpdatesPeriodInDays"));
        Assert.Equal(4, registry.GetInt(key, "DeferQualityUpdatesPeriodInDays"));

        Assert.True((await choice.ApplyAsync(0, ct)).Success);
        Assert.Equal(0, await choice.GetSelectedIndexAsync(ct));
        Assert.Null(registry.GetInt(key, "DeferFeatureUpdatesPeriodInDays"));
    }

    [Fact]
    public void Edge_policies_are_unique_and_round_trip()
    {
        Assert.Equal(8, EdgeService.Policies.Count);
        Assert.Equal(
            EdgeService.Policies.Count,
            EdgeService.Policies.Select(p => p.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(
            EdgeService.Policies.Count,
            EdgeService.Policies.Select(p => p.ValueName).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var registry = new FakeRegistryService();
        var edge = new EdgeService(registry, new FakeCommandRunner());

        foreach (var policy in EdgeService.Policies)
        {
            Assert.True(edge.GetPolicyEnabled(policy));

            edge.SetPolicyEnabled(policy, false);
            Assert.False(edge.GetPolicyEnabled(policy));

            edge.SetPolicyEnabled(policy, true);
            Assert.True(edge.GetPolicyEnabled(policy));
        }
    }

    [Fact]
    public async Task Ultimate_performance_action_duplicates_and_activates_when_missing()
    {
        const string newGuid = "11111111-2222-3333-4444-555555555555";
        var runner = new FakeCommandRunner
        {
            CmdHandler = (cmd, _) =>
            {
                if (cmd == "powercfg /list")
                {
                    return Task.FromResult(new CommandResult(0, "电源方案 GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (平衡) *", string.Empty));
                }

                if (cmd.StartsWith("powercfg -duplicatescheme", StringComparison.Ordinal))
                {
                    return Task.FromResult(new CommandResult(0, $"电源方案 GUID: {newGuid}  (卓越性能)", string.Empty));
                }

                return Task.FromResult(new CommandResult(0, string.Empty, string.Empty));
            }
        };

        var catalog = TestCatalog.Create(commandRunner: runner);
        var action = catalog.AllActions.Single(a => a.Id == "action.enableUltimatePerformance");

        var result = await action.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Contains(runner.CmdCommands, c => c.Contains("-duplicatescheme", StringComparison.Ordinal));
        Assert.Contains(runner.CmdCommands, c => c == $"powercfg /setactive {newGuid}");
    }

    [Fact]
    public async Task Ultimate_performance_action_reuses_existing_scheme_without_duplicating()
    {
        const string existingGuid = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        var runner = new FakeCommandRunner
        {
            CmdHandler = (cmd, _) => cmd == "powercfg /list"
                ? Task.FromResult(new CommandResult(0, $"电源方案 GUID: {existingGuid}  (卓越性能)", string.Empty))
                : Task.FromResult(new CommandResult(0, string.Empty, string.Empty))
        };

        var catalog = TestCatalog.Create(commandRunner: runner);
        var action = catalog.AllActions.Single(a => a.Id == "action.enableUltimatePerformance");

        var result = await action.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.DoesNotContain(runner.CmdCommands, c => c.Contains("-duplicatescheme", StringComparison.Ordinal));
        Assert.Contains(runner.CmdCommands, c => c == $"powercfg /setactive {existingGuid}");
    }

    [Fact]
    public async Task Restore_balanced_power_action_uses_the_exact_scheme_balanced_guid()
    {
        var runner = new FakeCommandRunner();
        var catalog = TestCatalog.Create(commandRunner: runner);
        var action = catalog.AllActions.Single(a => a.Id == "action.restoreBalancedPower");

        var result = await action.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Contains(runner.CmdCommands, c => c == "powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e");
    }

    [Fact]
    public async Task Network_dns_and_reset_actions_run_expected_commands()
    {
        var runner = new FakeCommandRunner
        {
            PowerShellHandler = (_, _) => Task.FromResult(new CommandResult(0, "以太网", string.Empty))
        };

        var catalog = TestCatalog.Create(commandRunner: runner);
        var ct = TestContext.Current.CancellationToken;

        var dnsAli = catalog.AllActions.Single(a => a.Id == "action.dnsAli");
        var dnsResult = await dnsAli.ExecuteAsync(ct);
        Assert.True(dnsResult.Success);
        Assert.Contains("223.5.5.5", dnsResult.Message);
        Assert.Contains("以太网", dnsResult.Message);
        Assert.Contains(runner.PowerShellCommands, c => c.Contains("223.5.5.5", StringComparison.Ordinal));
        Assert.Contains(runner.CmdCommands, c => c == "ipconfig /flushdns");

        var reset = catalog.AllActions.Single(a => a.Id == "action.resetWinsock");
        var resetResult = await reset.ExecuteAsync(ct);
        Assert.True(resetResult.Success);
        Assert.Contains(runner.CmdCommands, c => c == "netsh winsock reset");
        Assert.Contains(runner.CmdCommands, c => c == "netsh int ip reset");
    }
}
