namespace ServiceLib.Services;

/// <summary>
/// Shadowrocket-style unified backend controller built on top of v2rayN's ServiceLib.
/// Simplifies v2rayN's multi-step core + system proxy + routing workflow into single-toggle
/// Shadowrocket semantics that work identically across macOS and Windows.
/// </summary>
public class RocketBackendService
{
    private static readonly Lazy<RocketBackendService> _instance = new(() => new RocketBackendService());
    public static RocketBackendService Instance => _instance.Value;

    private readonly SemaphoreSlim _stateLock = new(1, 1);

    public bool IsConnected { get; private set; }
    public ERocketRoutingMode CurrentRoutingMode { get; private set; } = ERocketRoutingMode.Config;

    public async Task<List<RocketNodeItem>> GetAllNodesAsync(string? filter = null)
    {
        var config = ConfigTextHandler.Config;
        var items = await ConfigDbQuery.ProfileItems(string.Empty) ?? [];
        var exMap = await ProfileExManager.Instance.GetProfileExs();

        var query = items.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(filter))
        {
            var kw = filter.Trim();
            query = query.Where(x =>
                (x.Remarks?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.Address?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                x.ConfigType.ToString().Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        var result = new List<RocketNodeItem>();
        foreach (var item in query)
        {
            var ex = exMap?.FirstOrDefault(e => e.IndexId == item.IndexId);
            var delay = ex?.Delay ?? 0;
            result.Add(RocketNodeItem.FromProfile(item, config.IndexId, delay));
        }

        return result;
    }

    public async Task<ERocketRoutingMode> DetectCurrentRoutingModeAsync()
    {
        await ConfigDbHandler.InitBuiltinRouting();
        var routings = await ConfigDbQuery.RoutingItems() ?? [];
        var active = routings.FirstOrDefault(r => r.IsActive);
        if (active != null)
        {
            if (active.Remarks.Contains("Global", StringComparison.OrdinalIgnoreCase) ||
                active.Remarks.Contains("全局", StringComparison.OrdinalIgnoreCase))
            {
                CurrentRoutingMode = ERocketRoutingMode.Proxy;
                return CurrentRoutingMode;
            }
        }

        CurrentRoutingMode = ERocketRoutingMode.Config;
        return CurrentRoutingMode;
    }

    public async Task<(bool Success, string Message)> ApplyRoutingModeAsync(ERocketRoutingMode mode, bool applyImmediatelyIfConnected = true)
    {
        CurrentRoutingMode = mode;
        var config = ConfigTextHandler.Config;

        await ConfigDbHandler.InitBuiltinRouting();
        var routings = await ConfigDbQuery.RoutingItems() ?? [];

        if (mode == ERocketRoutingMode.Proxy)
        {
            var globalRule = routings.FirstOrDefault(r =>
                r.Remarks.Contains("Global", StringComparison.OrdinalIgnoreCase) ||
                r.Remarks.Contains("全局", StringComparison.OrdinalIgnoreCase));
            if (globalRule != null)
            {
                await ConfigDbHandler.SetDefaultRouting(globalRule);
            }
        }
        else if (mode == ERocketRoutingMode.Config)
        {
            var whiteRule = routings.FirstOrDefault(r =>
                r.Remarks.Contains("Whitelist", StringComparison.OrdinalIgnoreCase) ||
                r.Remarks.Contains("绕过大陆", StringComparison.OrdinalIgnoreCase))
                ?? routings.FirstOrDefault();
            if (whiteRule != null)
            {
                await ConfigDbHandler.SetDefaultRouting(whiteRule);
            }
        }

        if (applyImmediatelyIfConnected && IsConnected)
        {
            if (mode == ERocketRoutingMode.Direct)
            {
                config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedClear;
                await SysProxyHandler.UpdateSysProxy(config, true);
                await ConfigTextHandler.SaveConfig();
                return (true, "已切换为直连模式（系统代理已暂停）");
            }

            return await ConnectInternalAsync();
        }

        return (true, mode switch
        {
            ERocketRoutingMode.Config => "已选择：配置模式（智能分流）",
            ERocketRoutingMode.Proxy => "已选择：代理模式（全局代理）",
            _ => "已选择：直连模式"
        });
    }

    public async Task<(bool Success, string Message)> ConnectAsync()
    {
        await _stateLock.WaitAsync();
        try
        {
            return await ConnectInternalAsync();
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task<(bool Success, string Message)> ConnectInternalAsync()
    {
        var config = ConfigTextHandler.Config;

        // Direct mode: keep connected state but bypass system proxy cleanly
        if (CurrentRoutingMode == ERocketRoutingMode.Direct)
        {
            config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedClear;
            await SysProxyHandler.UpdateSysProxy(config, true);
            await ConfigTextHandler.SaveConfig();
            IsConnected = true;
            return (true, "直连模式已就绪");
        }

        var profile = await ConfigTextHandler.GetDefaultServer();
        if (profile == null)
        {
            var all = await ConfigDbQuery.ProfileItems(string.Empty);
            profile = all?.FirstOrDefault();
            if (profile != null)
            {
                await ConfigTextHandler.SetDefaultServerIndex(profile.IndexId);
            }
        }

        if (profile == null)
        {
            IsConnected = false;
            return (false, "请先添加一个代理节点");
        }

        await ConfigDbHandler.InitBuiltinRouting();

        var buildResult = await CoreConfigContextBuilder.BuildAll(config, profile);
        if (!buildResult.Success || buildResult.MainResult?.Context == null)
        {
            IsConnected = false;
            var errMsg = buildResult.CombinedValidatorResult?.Errors?.FirstOrDefault() ?? "生成内核配置失败";
            return (false, errMsg);
        }

        var coreCheck = CheckCoreBinaryAvailable(buildResult.MainResult.Context.RunCoreType);
        if (!coreCheck.Available)
        {
            IsConnected = false;
            return (false, coreCheck.Hint);
        }

        await CoreManager.Instance.LoadCore(buildResult.MainResult.Context, buildResult.PreSocksResult?.Context);

        config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedChange;
        await SysProxyHandler.UpdateSysProxy(config, false);
        await ConfigTextHandler.SaveConfig();

        IsConnected = true;
        return (true, $"已连接至 {profile.Remarks}");
    }

    public async Task<(bool Success, string Message)> DisconnectAsync()
    {
        await _stateLock.WaitAsync();
        try
        {
            var config = ConfigTextHandler.Config;
            config.SystemProxyItem.SysProxyType = ESysProxyType.ForcedClear;
            await SysProxyHandler.UpdateSysProxy(config, true);
            await CoreManager.Instance.CoreStop();
            await ConfigTextHandler.SaveConfig();

            IsConnected = false;
            return (true, "已断开连接并清除系统代理");
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task<(bool Success, string Message)> SelectNodeAsync(string indexId)
    {
        if (string.IsNullOrWhiteSpace(indexId))
        {
            return (false, "无效节点");
        }

        var item = await ConfigDbQuery.GetProfileItem(indexId);
        if (item == null)
        {
            return (false, "节点不存在");
        }

        await ConfigTextHandler.SetDefaultServerIndex(indexId);

        if (IsConnected && CurrentRoutingMode != ERocketRoutingMode.Direct)
        {
            return await ConnectAsync();
        }

        return (true, $"已选中节点：{item.Remarks}");
    }

    public async Task<(bool Success, string Message, ProfileItem? Item)> AddOrUpdateSimpleProxyAsync(
        EConfigType configType,
        string address,
        int port,
        string username,
        string password,
        string remarks,
        string? editingIndexId = null)
    {
        if (string.IsNullOrWhiteSpace(address) || port is <= 0 or >= 65536)
        {
            return (false, "请输入有效的服务器地址和端口 (1-65535)", null);
        }

        ProfileItem item;
        if (!string.IsNullOrWhiteSpace(editingIndexId))
        {
            item = await ConfigDbQuery.GetProfileItem(editingIndexId) ?? new ProfileItem();
        }
        else
        {
            item = new ProfileItem();
        }

        item.ConfigType = configType;
        item.Address = address.Trim();
        item.Port = port;
        item.Username = username?.Trim() ?? string.Empty;
        item.Password = password?.Trim() ?? string.Empty;
        item.Remarks = string.IsNullOrWhiteSpace(remarks)
            ? $"{(configType == EConfigType.HTTP ? "HTTP" : "SOCKS5")} {item.Address}:{item.Port}"
            : remarks.Trim();

        int ret = configType switch
        {
            EConfigType.HTTP => await ConfigDbHandler.AddHttpServer(item),
            EConfigType.SOCKS => await ConfigDbHandler.AddSocksServer(item),
            _ => await ConfigDbHandler.AddServer(item),
        };

        if (ret != 0)
        {
            return (false, "保存节点失败", null);
        }

        // If no default server is selected yet, automatically select this one
        var currentDefault = await ConfigTextHandler.GetDefaultServer();
        if (currentDefault == null && !string.IsNullOrEmpty(item.IndexId))
        {
            await ConfigTextHandler.SetDefaultServerIndex(item.IndexId);
        }

        return (true, $"已保存节点：{item.Remarks}", item);
    }

    /// <summary>
    /// Smartly imports IPRoyal / standard proxy strings:
    /// - host:port:username:password
    /// - host:port
    /// - socks5://user:pass@host:port#remark
    /// - http://user:pass@host:port#remark
    /// - vmess://, vless://, ss://, trojan://, etc.
    /// </summary>
    public async Task<(int Count, string Message)> SmartImportTextAsync(string rawText, EConfigType defaultPlainProtocol = EConfigType.SOCKS)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return (0, "剪贴板或输入内容为空");
        }

        var lines = rawText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        int added = 0;
        var standardShareLines = new List<string>();

        foreach (var line in lines)
        {
            // 1. Check standard URI schemes for socks5/http
            if (line.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("socks://", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseProxyUri(line, out var parsedUri))
                {
                    var res = await AddOrUpdateSimpleProxyAsync(
                        parsedUri.ConfigType,
                        parsedUri.Address,
                        parsedUri.Port,
                        parsedUri.Username,
                        parsedUri.Password,
                        parsedUri.Remarks);
                    if (res.Success) added++;
                    continue;
                }
            }

            // 2. Check IPRoyal / plain format: host:port:user:pass or host:port
            if (!line.Contains("://"))
            {
                if (TryParsePlainProxyLine(line, defaultPlainProtocol, out var parsedPlain))
                {
                    var res = await AddOrUpdateSimpleProxyAsync(
                        parsedPlain.ConfigType,
                        parsedPlain.Address,
                        parsedPlain.Port,
                        parsedPlain.Username,
                        parsedPlain.Password,
                        parsedPlain.Remarks);
                    if (res.Success) added++;
                    continue;
                }
            }

            // 3. Fallback to v2rayN's built-in batch parser (vmess, vless, ss, trojan, etc.)
            standardShareLines.Add(line);
        }

        if (standardShareLines.Count > 0)
        {
            var batchText = string.Join(Environment.NewLine, standardShareLines);
            var batchAdded = await ConfigDbHandler.AddBatchServers(batchText, string.Empty, false);
            if (batchAdded > 0)
            {
                added += batchAdded;
            }
        }

        return added > 0
            ? (added, $"成功导入 {added} 个节点")
            : (0, "未能识别有效的代理格式（支持 ip:port:user:pass、socks5://、http://、vmess:// 等）");
    }

    private static bool TryParseProxyUri(string line, out ProfileItem item)
    {
        item = new ProfileItem();
        var normalized = line.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase)
            ? "socks://" + line["socks5://".Length..]
            : line;

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) || uri.Port <= 0)
        {
            return false;
        }

        var isHttp = line.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                     line.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        item.ConfigType = isHttp ? EConfigType.HTTP : EConfigType.SOCKS;
        item.Address = uri.Host;
        item.Port = uri.Port;
        item.Remarks = Uri.UnescapeDataString(uri.Fragment.TrimStart('#'));

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split(':', 2);
            item.Username = Uri.UnescapeDataString(parts[0]);
            if (parts.Length > 1)
            {
                item.Password = Uri.UnescapeDataString(parts[1]);
            }
        }

        if (string.IsNullOrWhiteSpace(item.Remarks))
        {
            item.Remarks = $"{(isHttp ? "HTTP" : "SOCKS5")} {item.Address}:{item.Port}";
        }

        return !string.IsNullOrWhiteSpace(item.Address);
    }

    private static bool TryParsePlainProxyLine(string line, EConfigType protocol, out ProfileItem item)
    {
        item = new ProfileItem();

        // Support optional #remark suffix
        var remark = string.Empty;
        var hashIdx = line.IndexOf('#');
        var body = line;
        if (hashIdx > 0)
        {
            remark = line[(hashIdx + 1)..].Trim();
            body = line[..hashIdx].Trim();
        }

        // Format A: user:pass@host:port
        if (body.Contains('@'))
        {
            var atParts = body.Split('@', 2);
            var authParts = atParts[0].Split(':', 2);
            var hostParts = atParts[1].Split(':', 2);
            if (hostParts.Length == 2 && int.TryParse(hostParts[1], out var p) && p is > 0 and < 65536)
            {
                item.ConfigType = protocol;
                item.Address = hostParts[0].Trim();
                item.Port = p;
                item.Username = authParts[0].Trim();
                item.Password = authParts.Length > 1 ? authParts[1].Trim() : string.Empty;
                item.Remarks = string.IsNullOrWhiteSpace(remark) ? $"{item.Address}:{item.Port}" : remark;
                return !string.IsNullOrWhiteSpace(item.Address);
            }
            return false;
        }

        // Format B: host:port:user:pass or host:port (IPRoyal default!)
        var parts = body.Split(':');
        if (parts.Length >= 2 && int.TryParse(parts[1], out var port) && port is > 0 and < 65536)
        {
            item.ConfigType = protocol;
            item.Address = parts[0].Trim();
            item.Port = port;
            if (parts.Length >= 4)
            {
                item.Username = parts[2].Trim();
                item.Password = string.Join(':', parts.Skip(3)).Trim();
            }
            else if (parts.Length == 3)
            {
                item.Username = parts[2].Trim();
            }

            item.Remarks = string.IsNullOrWhiteSpace(remark)
                ? $"{(protocol == EConfigType.HTTP ? "HTTP" : "SOCKS5")} {item.Address}:{item.Port}"
                : remark;

            return !string.IsNullOrWhiteSpace(item.Address);
        }

        return false;
    }

    public async Task<bool> DeleteNodeAsync(string indexId)
    {
        var item = await ConfigDbQuery.GetProfileItem(indexId);
        if (item == null)
        {
            return false;
        }

        await ConfigDbHandler.RemoveServers([item]);
        return true;
    }

    /// <summary>
    /// Fast concurrent TCP latency test for all nodes (works immediately even without external core binaries).
    /// </summary>
    public async Task TestNodesTcpLatencyAsync(
        IEnumerable<RocketNodeItem> nodes,
        Action<string, int> onNodeMeasured,
        CancellationToken ct = default)
    {
        var list = nodes.ToList();
        using var sem = new SemaphoreSlim(8, 8);

        var tasks = list.Select(async node =>
        {
            await sem.WaitAsync(ct);
            try
            {
                var delay = await MeasureTcpDelayAsync(node.Address, node.Port, 3000, ct);
                ProfileExManager.Instance.SetTestDelay(node.IndexId, delay);
                onNodeMeasured(node.IndexId, delay);
            }
            finally
            {
                sem.Release();
            }
        });

        await Task.WhenAll(tasks);
        await ProfileExManager.Instance.SaveTo();
    }

    private static async Task<int> MeasureTcpDelayAsync(string host, int port, int timeoutMs, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || port is <= 0 or >= 65536)
        {
            return -1;
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeoutMs);

        var sw = Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, cts.Token);
            sw.Stop();
            return Math.Max(1, (int)sw.ElapsedMilliseconds);
        }
        catch
        {
            return -1;
        }
    }

    public (bool Available, string StatusText, string Hint) CheckCoreBinaryAvailable(ECoreType coreType = ECoreType.Xray)
    {
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);
        if (coreInfo != null)
        {
            foreach (var name in coreInfo.CoreExes)
            {
                var exe = Utils.GetBinPath(Utils.GetExeName(name), coreInfo.CoreType.ToString());
                if (File.Exists(exe))
                {
                    return (true, $"{coreInfo.CoreType} 内核就绪", exe);
                }
            }
        }

        var binDir = Utils.GetBinPath(string.Empty, coreType.ToString());
        return (false,
            $"未检测到 {coreType} 内核",
            $"未找到 {coreType} 内核文件，请将 {Utils.GetExeName(coreType == ECoreType.sing_box ? "sing-box" : "xray")} 放入目录：{binDir}");
    }
}
