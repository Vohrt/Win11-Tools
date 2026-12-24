using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Features;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.Core.Tests;

/// <summary>
/// Verifies unified positive-feature toggle semantics across Explorer/Privacy/Performance/Edge
/// and ensures concurrent MMAgent reads coalesce into a single PowerShell call.
/// </summary>
public class PositiveSemanticsAndBatchingTests
{
    [Theory]
    [InlineData("explorer.removeShortcutArrow")]
    [InlineData("explorer.removeShieldIcon")]
    [InlineData("explorer.noShortcutText")]
    [InlineData("explorer.disableOneDrive")]
    [InlineData("privacy.cloudSearch")]
    [InlineData("privacy.webSearch")]
    [InlineData("privacy.searchHistory")]
    [InlineData("privacy.deliveryOptimization")]
    [InlineData("privacy.blockFeatureUpdate")]
    [InlineData("privacy.excludeMrt")]
    [InlineData("performance.disableUcpd")]
    public async Task Positive_feature_toggles_default_on_and_round_trip(string tweakId)
    {
        var registry = new FakeRegistryService();
        var catalog = TestCatalog.Create(registry);
        var tweak = catalog.FindTweak(tweakId);

        Assert.NotNull(tweak);
        var ct = TestContext.Current.CancellationToken;

        // With an empty registry (Windows default), each positive feature toggle reads On.
        Assert.Equal(TweakState.On, await tweak!.GetStateAsync(ct));

        // Turning it Off writes the disabling value/policy and reads back Off.
        Assert.True((await tweak.ApplyAsync(false, ct)).Success);
        Assert.Equal(TweakState.Off, await tweak.GetStateAsync(ct));

        // Turning it back On restores the enabled/default state and reads back On.
        Assert.True((await tweak.ApplyAsync(true, ct)).Success);
        Assert.Equal(TweakState.On, await tweak.GetStateAsync(ct));
    }

    [Fact]
    public void Edge_startup_boost_uses_positive_feature_semantics()
    {
        var registry = new FakeRegistryService();
        var edge = new EdgeService(registry, new FakeCommandRunner());

        Assert.True(edge.GetOverview().StartupBoostEnabled);

        edge.SetStartupBoostEnabled(false);
        Assert.False(edge.GetOverview().StartupBoostEnabled);

        edge.SetStartupBoostEnabled(true);
        Assert.True(edge.GetOverview().StartupBoostEnabled);
    }

    [Fact]
    public async Task Concurrent_mmagent_probes_coalesce_into_a_single_powershell_call()
    {
        const string sampleOutput = """
            ApplicationLaunchPrefetching : True
            ApplicationPreLaunch         : True
            MaxOperationAPIFiles         : 1024
            MemoryCompression            : True
            OperationAPI                 : True
            PageCombining                : False
            """;

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runner = new FakeCommandRunner
        {
            PowerShellHandler = async (command, ct) =>
            {
                if (command == "Get-MMAgent")
                {
                    await gate.Task.WaitAsync(ct);
                    return new CommandResult(0, sampleOutput, string.Empty);
                }

                return new CommandResult(0, string.Empty, string.Empty);
            }
        };

        var catalog = TestCatalog.Create(commandRunner: runner);
        var ct = TestContext.Current.CancellationToken;

        var mc = catalog.FindTweak("performance.memoryCompression")!;
        var prelaunch = catalog.FindTweak("performance.appPrelaunch")!;
        var prefetch = catalog.FindTweak("performance.appPrefetch")!;
        var combining = catalog.FindTweak("performance.pageCombining")!;
        var maxFiles = catalog.AllNumerics.Single(n => n.Id == "performance.maxPrefetchFiles");

        var t1 = mc.GetStateAsync(ct);
        var t2 = prelaunch.GetStateAsync(ct);
        var t3 = prefetch.GetStateAsync(ct);
        var t4 = combining.GetStateAsync(ct);
        var t5 = maxFiles.GetValueAsync(ct);

        gate.SetResult();

        Assert.Equal(TweakState.On, await t1);
        Assert.Equal(TweakState.On, await t2);
        Assert.Equal(TweakState.On, await t3);
        Assert.Equal(TweakState.Off, await t4);
        Assert.Equal(1024, await t5);

        Assert.Single(runner.PowerShellCommands, c => c == "Get-MMAgent");

        // Applying a write invalidates the cache so the next read queries Get-MMAgent again.
        Assert.True((await mc.ApplyAsync(false, ct)).Success);
        await mc.GetStateAsync(ct);

        Assert.Equal(2, runner.PowerShellCommands.Count(c => c == "Get-MMAgent"));
    }

    [Fact]
    public void Numeric_settings_carry_reboot_effect_scope()
    {
        var catalog = TestCatalog.Create();

        Assert.Equal(EffectScope.Reboot, catalog.AllNumerics.Single(n => n.Id == "performance.maxPrefetchFiles").Effect);
        Assert.Equal(EffectScope.Reboot, catalog.AllNumerics.Single(n => n.Id == "performance.rdpPort").Effect);
    }
}
