using Win11EasyConfig.Core.Abstractions;
using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Models;
using Win11EasyConfig.Core.Settings;
using Win11EasyConfig.Core.Tweaks;

namespace Win11EasyConfig.Core.Catalog;

/// <summary>
/// Network utilities, stack repair and public DNS quick switchers for the "网络" page.
/// </summary>
internal static class NetworkExtras
{
    public static IEnumerable<IActionCommand> CreateActions(ICommandRunner runner)
    {
        // --- Firewall & common network utilities (moved from Performance to Network) ---
        yield return new ActionCommand("action.firewallStatus", "防火墙状态…", TweakCategory.Network, "防火墙与常用操作",
            _ => { runner.Launch("firewall.cpl"); return Task.FromResult(TweakApplyResult.Ok()); });

        yield return new ActionCommand("action.firewallRules", "防火墙规则设置…", TweakCategory.Network, "防火墙与常用操作",
            _ => { runner.Launch("wf.msc"); return Task.FromResult(TweakApplyResult.Ok()); });

        yield return new ActionCommand("action.flushDns", "刷新 DNS 解析缓存", TweakCategory.Network, "防火墙与常用操作",
            async ct =>
            {
                var result = await runner.RunCmdAsync("ipconfig /flushdns", ct).ConfigureAwait(false);
                return result.ExitCode == 0
                    ? new TweakApplyResult(true, CoreLocalization.Get("action.action.flushDns.done"))
                    : TweakApplyResult.Fail(CoreLocalization.Format("action.action.flushDns.fail", result.Output.Trim()));
            });

        yield return new ActionCommand("action.editHosts", "修改 HOSTS 文件", TweakCategory.Network, "防火墙与常用操作",
            _ =>
            {
                var hosts = Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");
                runner.Launch("notepad.exe", $"\"{hosts}\"");
                return Task.FromResult(TweakApplyResult.Ok());
            });

        // --- Network stack repair ---
        yield return new ActionCommand("action.resetWinsock", "重置 Winsock 与 TCP/IP 网络栈", TweakCategory.Network, "网络修复",
            async ct =>
            {
                var winsock = await runner.RunCmdAsync("netsh winsock reset", ct).ConfigureAwait(false);
                var ip = await runner.RunCmdAsync("netsh int ip reset", ct).ConfigureAwait(false);
                if (winsock.ExitCode != 0 || ip.ExitCode != 0)
                {
                    var detail = string.Join("；", new[] { winsock.Output.Trim(), ip.Output.Trim() }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                    return TweakApplyResult.Fail(CoreLocalization.Format("action.action.resetWinsock.fail", detail));
                }

                return new TweakApplyResult(true, CoreLocalization.Get("action.action.resetWinsock.done"));
            })
        {
            Description = "修复网页打不开、代理残留或网络协议异常，执行后需重启电脑生效。",
            ConfirmationMessage = "确定要重置 Winsock 与 TCP/IP 网络栈吗？部分虚拟网卡或自定义网络配置可能需要重新设置，且需重启电脑后生效。",
            IsDestructive = true
        };

        yield return new ActionCommand("action.releaseRenewIp", "释放并重新获取 DHCP IP", TweakCategory.Network, "网络修复",
            async ct =>
            {
                await runner.RunCmdAsync("ipconfig /release", ct).ConfigureAwait(false);
                var renew = await runner.RunCmdAsync("ipconfig /renew", ct).ConfigureAwait(false);
                return renew.ExitCode == 0
                    ? new TweakApplyResult(true, CoreLocalization.Get("action.action.releaseRenewIp.done"))
                    : TweakApplyResult.Fail(CoreLocalization.Format("action.action.releaseRenewIp.fail", renew.Output.Trim()));
            })
        {
            Description = "网络连接短暂中断数秒后重新向路由器申请 IP 地址。"
        };

        // --- Public DNS quick switchers (active hardware adapters) ---
        yield return CreateDnsAction(
            runner,
            "action.dnsAuto",
            "恢复自动获取 DNS（DHCP）",
            "将当前活动网卡的 DNS 恢复为自动从路由器/DHCP 获取。",
            servers: null);

        yield return CreateDnsAction(
            runner,
            "action.dnsAli",
            "设为阿里 DNS（223.5.5.5）",
            "主 223.5.5.5 / 备 223.6.6.6，适合国内网络日常解析。",
            servers: ["223.5.5.5", "223.6.6.6"]);

        yield return CreateDnsAction(
            runner,
            "action.dnsTencent",
            "设为腾讯 DNSPod（119.29.29.29）",
            "主 119.29.29.29 / 备 182.254.116.116，国内低延迟公共 DNS。",
            servers: ["119.29.29.29", "182.254.116.116"]);

        yield return CreateDnsAction(
            runner,
            "action.dnsCloudflare",
            "设为 Cloudflare（1.1.1.1）",
            "主 1.1.1.1 / 备 1.0.0.1，注重隐私的国际公共 DNS。",
            servers: ["1.1.1.1", "1.0.0.1"]);
    }

    private static ActionCommand CreateDnsAction(
        ICommandRunner runner,
        string id,
        string title,
        string description,
        string[]? servers)
    {
        return new ActionCommand(id, title, TweakCategory.Network, "公共 DNS 快捷设置（当前活动网卡）",
            async ct =>
            {
                var applySnippet = servers is null
                    ? "Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses -ErrorAction Stop"
                    : $"Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses @({string.Join(",", servers.Select(s => $"'{s}'"))}) -ErrorAction Stop";

                var script =
                    "$adapters = @(Get-NetAdapter | Where-Object { $_.Status -eq 'Up' -and $_.HardwareInterface -eq $true }); " +
                    "if ($adapters.Count -eq 0) { $adapters = @(Get-NetAdapter | Where-Object { $_.Status -eq 'Up' -and $_.InterfaceDescription -notmatch 'Loopback' }) }; " +
                    "if ($adapters.Count -eq 0) { Write-Error '未检测到已连接的活动网络适配器。'; exit 1 }; " +
                    "$names = @(); " +
                    $"foreach ($_ in $adapters) {{ {applySnippet}; $names += $_.Name }}; " +
                    "Write-Output ($names -join '、')";

                var result = await runner.RunPowerShellAsync(script, ct).ConfigureAwait(false);
                if (result.ExitCode != 0 || !string.IsNullOrWhiteSpace(result.StandardError))
                {
                    var error = !string.IsNullOrWhiteSpace(result.StandardError)
                        ? result.StandardError.Trim()
                        : result.StandardOutput.Trim();
                    return TweakApplyResult.Fail(CoreLocalization.Format("action.dns.fail", error));
                }

                await runner.RunCmdAsync("ipconfig /flushdns", ct).ConfigureAwait(false);

                var appliedAdapters = result.StandardOutput.Trim();
                var label = servers is null ? CoreLocalization.Get("action.dns.dhcpLabel") : string.Join(" / ", servers);
                return new TweakApplyResult(
                    true,
                    string.IsNullOrEmpty(appliedAdapters)
                        ? CoreLocalization.Format("action.dns.doneGeneric", label)
                        : CoreLocalization.Format("action.dns.doneAdapters", appliedAdapters, label));
            })
        {
            Description = description
        };
    }
}
