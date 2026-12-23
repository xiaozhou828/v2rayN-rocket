namespace ServiceLib.ViewModels;

/// <summary>
/// Shadowrocket-style Main ViewModel for cross-platform Desktop (macOS & Windows).
/// </summary>
public partial class RocketMainViewModel : MyReactiveObject
{
    public Interaction<RxVoid, string?> ReadClipboardInteraction { get; } = new();
    public Interaction<string, RxVoid> ShowToastInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> OpenRoutingSettingInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> OpenDnsSettingInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> OpenOptionSettingInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> OpenSubSettingInteraction { get; } = new();

    private readonly RocketBackendService _backend = RocketBackendService.Instance;
    private readonly System.Timers.Timer _durationTimer;
    private DateTime? _connectedAt;
    private bool _suppressConnectToggle;
    private bool _suppressRoutingChange;

    public ObservableCollection<RocketNodeItem> Nodes { get; } = [];
    public ObservableCollection<string> Logs { get; } = [];

    #region Connection State

    [Reactive]
    public partial bool IsConnected { get; set; }

    [Reactive]
    public partial bool IsConnecting { get; set; }

    [Reactive]
    public partial string ConnectionStatusText { get; set; }

    [Reactive]
    public partial string ConnectionSubtitle { get; set; }

    [Reactive]
    public partial string ConnectedDurationText { get; set; }

    [Reactive]
    public partial string StatusDotColorHex { get; set; }

    #endregion Connection State

    #region Routing & Nodes

    [Reactive]
    public partial int RoutingModeIndex { get; set; }

    [Reactive]
    public partial string RoutingModeDescription { get; set; }

    [Reactive]
    public partial string SearchQuery { get; set; }

    [Reactive]
    public partial bool IsTestingLatency { get; set; }

    [Reactive]
    public partial string LatencyStatusText { get; set; }

    [Reactive]
    public partial int NodeCount { get; set; }

    [Reactive]
    public partial bool HasNoNodes { get; set; }

    #endregion Routing & Nodes

    #region Navigation & Traffic

    [Reactive]
    public partial int SelectedTabIndex { get; set; }

    [Reactive]
    public partial string ProxyUpSpeed { get; set; }

    [Reactive]
    public partial string ProxyDownSpeed { get; set; }

    [Reactive]
    public partial string DirectUpSpeed { get; set; }

    [Reactive]
    public partial string DirectDownSpeed { get; set; }

    [Reactive]
    public partial string LocalEndpointText { get; set; }

    #endregion Navigation & Traffic

    #region Quick Add / Edit Sheet

    [Reactive]
    public partial bool IsAddSheetOpen { get; set; }

    [Reactive]
    public partial string AddSheetTitle { get; set; }

    [Reactive]
    public partial int AddProtocolIndex { get; set; } // 0 = SOCKS5, 1 = HTTP

    [Reactive]
    public partial string AddRemarks { get; set; }

    [Reactive]
    public partial string AddAddress { get; set; }

    [Reactive]
    public partial string AddPort { get; set; }

    [Reactive]
    public partial string AddUsername { get; set; }

    [Reactive]
    public partial string AddPassword { get; set; }

    [Reactive]
    public partial string QuickPasteText { get; set; }

    private string? _editingIndexId;

    #endregion Quick Add / Edit Sheet

    #region Settings

    [Reactive]
    public partial string LocalPortInput { get; set; }

    [Reactive]
    public partial bool AllowLan { get; set; }

    [Reactive]
    public partial bool IsDarkTheme { get; set; }

    [Reactive]
    public partial string CoreStatusText { get; set; }

    [Reactive]
    public partial string CoreStatusColorHex { get; set; }

    [Reactive]
    public partial string PlatformLabel { get; set; }

    #endregion Settings

    #region Commands

    public ReactiveCommand<RocketNodeItem, RxVoid> SelectNodeCmd { get; }
    public ReactiveCommand<RocketNodeItem, RxVoid> EditNodeCmd { get; }
    public ReactiveCommand<RocketNodeItem, RxVoid> DeleteNodeCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> TestAllLatencyCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenAddSheetCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> CloseAddSheetCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SaveQuickNodeCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SmartImportPasteCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ImportClipboardCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ClearLogsCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SaveSettingsCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenDataFolderCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenRoutingSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenDnsSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenOptionSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenSubSettingCmd { get; }
    public ReactiveCommand<string, RxVoid> SelectTabCmd { get; }
    public ReactiveCommand<string, RxVoid> SelectRoutingModeCmd { get; }

    #endregion Commands

    public RocketMainViewModel()
    {
        _config = ConfigTextHandler.Config;

        ConnectionStatusText = "未连接";
        ConnectionSubtitle = "点击右侧开关启动代理";
        ConnectedDurationText = string.Empty;
        StatusDotColorHex = "#8E8E93";
        RoutingModeDescription = "根据分流规则智能路由（推荐）";
        SearchQuery = string.Empty;
        LatencyStatusText = "点击测试所有节点延迟";
        ProxyUpSpeed = "0 B/s";
        ProxyDownSpeed = "0 B/s";
        DirectUpSpeed = "0 B/s";
        DirectDownSpeed = "0 B/s";
        AddSheetTitle = "添加代理节点";
        AddRemarks = string.Empty;
        AddAddress = string.Empty;
        AddPort = string.Empty;
        AddUsername = string.Empty;
        AddPassword = string.Empty;
        QuickPasteText = string.Empty;

        var localPort = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
        LocalPortInput = (localPort > 0 ? localPort : 10808).ToString();
        LocalEndpointText = $"127.0.0.1:{LocalPortInput}";
        AllowLan = _config.Inbound?.FirstOrDefault()?.AllowLANConn ?? false;
        IsDarkTheme = string.Equals(_config.UiItem?.CurrentTheme, nameof(ETheme.Dark), StringComparison.OrdinalIgnoreCase);
        PlatformLabel = Utils.IsWindows() ? "Windows" : Utils.IsMacOS() ? "macOS" : "Linux";

        CoreStatusText = string.Empty;
        CoreStatusColorHex = "#8E8E93";
        RefreshCoreStatus();

        _durationTimer = new System.Timers.Timer(1000);
        _durationTimer.Elapsed += (_, _) =>
        {
            if (_connectedAt.HasValue && IsConnected)
            {
                var span = DateTime.Now - _connectedAt.Value;
                RxSchedulers.MainThreadScheduler.Schedule(() =>
                {
                    ConnectedDurationText = span.ToString(@"hh\:mm\:ss");
                });
            }
        };

        // Commands
        SelectNodeCmd = ReactiveCommand.CreateFromTask<RocketNodeItem>(SelectNodeAsync);
        EditNodeCmd = ReactiveCommand.Create<RocketNodeItem>(OpenEditSheet);
        DeleteNodeCmd = ReactiveCommand.CreateFromTask<RocketNodeItem>(DeleteNodeAsync);
        TestAllLatencyCmd = ReactiveCommand.CreateFromTask(TestAllLatencyAsync);
        OpenAddSheetCmd = ReactiveCommand.Create(OpenNewAddSheet);
        CloseAddSheetCmd = ReactiveCommand.Create(() => { IsAddSheetOpen = false; });
        SaveQuickNodeCmd = ReactiveCommand.CreateFromTask(SaveQuickNodeAsync);
        SmartImportPasteCmd = ReactiveCommand.CreateFromTask(SmartImportPasteAsync);
        ImportClipboardCmd = ReactiveCommand.CreateFromTask(ImportFromClipboardAsync);
        ClearLogsCmd = ReactiveCommand.Create(() => Logs.Clear());
        SaveSettingsCmd = ReactiveCommand.CreateFromTask(SaveSettingsAsync);
        OpenDataFolderCmd = ReactiveCommand.Create(OpenDataFolder);
        OpenRoutingSettingCmd = ReactiveCommand.CreateFromTask(async () => await OpenRoutingSettingInteraction.HandleSafe(RxVoid.Default));
        OpenDnsSettingCmd = ReactiveCommand.CreateFromTask(async () => await OpenDnsSettingInteraction.HandleSafe(RxVoid.Default));
        OpenOptionSettingCmd = ReactiveCommand.CreateFromTask(async () => await OpenOptionSettingInteraction.HandleSafe(RxVoid.Default));
        OpenSubSettingCmd = ReactiveCommand.CreateFromTask(async () => await OpenSubSettingInteraction.HandleSafe(RxVoid.Default));
        SelectTabCmd = ReactiveCommand.Create<string>(idxStr =>
        {
            if (int.TryParse(idxStr, out var idx))
            {
                SelectedTabIndex = idx;
            }
        });
        SelectRoutingModeCmd = ReactiveCommand.Create<string>(modeStr =>
        {
            if (int.TryParse(modeStr, out var mode))
            {
                RoutingModeIndex = mode;
            }
        });

        // Reactive subscriptions
        this.WhenAnyValue(x => x.IsConnected)
            .Skip(1)
            .Where(_ => !_suppressConnectToggle)
            .SubscribeAsync(async connected => await HandleConnectionToggleAsync(connected));

        this.WhenAnyValue(x => x.RoutingModeIndex)
            .Skip(1)
            .Where(_ => !_suppressRoutingChange)
            .SubscribeAsync(async idx => await HandleRoutingModeChangedAsync((ERocketRoutingMode)idx));

        this.WhenAnyValue(x => x.SearchQuery)
            .Skip(1)
            .SubscribeAsync(async _ => await RefreshNodesAsync());

        // AppEvents for logs & live speeds
        AppEvents.SendMsgViewRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(msg => AppendLog(msg));

        AppEvents.DispatcherStatisticsRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(stat =>
            {
                if (stat == null) return;
                ProxyUpSpeed = $"{Utils.HumanFy(stat.ProxyUp)}/s";
                ProxyDownSpeed = $"{Utils.HumanFy(stat.ProxyDown)}/s";
                DirectUpSpeed = $"{Utils.HumanFy(stat.DirectUp)}/s";
                DirectDownSpeed = $"{Utils.HumanFy(stat.DirectDown)}/s";
            });

        _ = InitializeAsync();
    }

    public async Task InitializeAsync()
    {
        await CoreManager.Instance.Init(_config, async (notify, msg) =>
        {
            RxSchedulers.MainThreadScheduler.Schedule(() => AppendLog(msg));
            await Task.CompletedTask;
        });

        var mode = await _backend.DetectCurrentRoutingModeAsync();
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            _suppressRoutingChange = true;
            RoutingModeIndex = (int)mode;
            UpdateRoutingDescription(mode);
            _suppressRoutingChange = false;
        });

        await RefreshNodesAsync();
        AppendLog($"Shadowrocket Desktop ({PlatformLabel}) 已就绪，本地端口 {LocalEndpointText}");
    }

    public async Task RefreshNodesAsync()
    {
        var list = await _backend.GetAllNodesAsync(SearchQuery);
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            Nodes.Clear();
            foreach (var n in list)
            {
                Nodes.Add(n);
            }
            NodeCount = Nodes.Count;
            HasNoNodes = Nodes.Count == 0;

            var active = Nodes.FirstOrDefault(n => n.IsSelected);
            if (!IsConnected)
            {
                ConnectionSubtitle = active != null
                    ? $"已选节点：{active.DisplayTitle}"
                    : "点击右上角 + 添加 HTTP / SOCKS5 节点";
            }
            else if (active != null)
            {
                ConnectionSubtitle = $"{active.ProtocolBadge} · {active.DisplayTitle}";
            }
        });
    }

    private async Task HandleConnectionToggleAsync(bool targetConnected)
    {
        if (IsConnecting) return;
        IsConnecting = true;

        try
        {
            if (targetConnected)
            {
                ConnectionStatusText = "连接中...";
                StatusDotColorHex = "#FF9500";
                var (ok, msg) = await _backend.ConnectAsync();
                if (ok)
                {
                    _connectedAt = DateTime.Now;
                    _durationTimer.Start();
                    ConnectionStatusText = _backend.CurrentRoutingMode == ERocketRoutingMode.Direct ? "直连中" : "已连接";
                    StatusDotColorHex = "#34C759";
                    AppendLog(msg);
                    await ShowToastInteraction.HandleSafe(msg);
                }
                else
                {
                    _suppressConnectToggle = true;
                    IsConnected = false;
                    _suppressConnectToggle = false;
                    ConnectionStatusText = "未连接";
                    StatusDotColorHex = "#FF3B30";
                    AppendLog($"连接失败：{msg}");
                    await ShowToastInteraction.HandleSafe(msg);
                }
            }
            else
            {
                _durationTimer.Stop();
                _connectedAt = null;
                ConnectedDurationText = string.Empty;
                var (_, msg) = await _backend.DisconnectAsync();
                ConnectionStatusText = "未连接";
                StatusDotColorHex = "#8E8E93";
                AppendLog(msg);
                await ShowToastInteraction.HandleSafe(msg);
            }

            await RefreshNodesAsync();
        }
        finally
        {
            IsConnecting = false;
        }
    }

    private async Task HandleRoutingModeChangedAsync(ERocketRoutingMode mode)
    {
        UpdateRoutingDescription(mode);
        var (ok, msg) = await _backend.ApplyRoutingModeAsync(mode, true);
        if (ok && IsConnected)
        {
            ConnectionStatusText = mode == ERocketRoutingMode.Direct ? "直连中" : "已连接";
        }
        AppendLog(msg);
        await ShowToastInteraction.HandleSafe(msg);
    }

    private void UpdateRoutingDescription(ERocketRoutingMode mode)
    {
        RoutingModeDescription = mode switch
        {
            ERocketRoutingMode.Config => "配置模式：国内直连、海外走代理（绕过大陆规则）",
            ERocketRoutingMode.Proxy => "代理模式：所有流量强制通过当前代理节点",
            ERocketRoutingMode.Direct => "直连模式：所有流量直接访问，不经过代理",
            _ => string.Empty
        };
    }

    private async Task SelectNodeAsync(RocketNodeItem? node)
    {
        if (node == null) return;
        var (ok, msg) = await _backend.SelectNodeAsync(node.IndexId);
        await RefreshNodesAsync();
        AppendLog(msg);
        if (!ok)
        {
            await ShowToastInteraction.HandleSafe(msg);
        }
    }

    private async Task TestAllLatencyAsync()
    {
        if (IsTestingLatency || Nodes.Count == 0)
        {
            if (Nodes.Count == 0)
            {
                await ShowToastInteraction.HandleSafe("请先添加节点后再测速");
            }
            return;
        }

        IsTestingLatency = true;
        LatencyStatusText = "正在测试连通性...";
        int tested = 0;
        int okCount = 0;

        try
        {
            await _backend.TestNodesTcpLatencyAsync(Nodes.ToList(), (indexId, delay) =>
            {
                RxSchedulers.MainThreadScheduler.Schedule(() =>
                {
                    tested++;
                    if (delay > 0) okCount++;
                    var target = Nodes.FirstOrDefault(n => n.IndexId == indexId);
                    target?.UpdateDelay(delay);
                    LatencyStatusText = $"测速中 ({tested}/{Nodes.Count})";
                });
            });

            LatencyStatusText = $"测速完成：{okCount}/{Nodes.Count} 可用";
            AppendLog($"连通性测试完成：{okCount}/{Nodes.Count} 个节点可用");
        }
        finally
        {
            IsTestingLatency = false;
        }
    }

    private void OpenNewAddSheet()
    {
        _editingIndexId = null;
        AddSheetTitle = "添加代理节点";
        AddProtocolIndex = 0;
        AddRemarks = string.Empty;
        AddAddress = string.Empty;
        AddPort = string.Empty;
        AddUsername = string.Empty;
        AddPassword = string.Empty;
        QuickPasteText = string.Empty;
        IsAddSheetOpen = true;
    }

    private void OpenEditSheet(RocketNodeItem? node)
    {
        if (node == null) return;
        _editingIndexId = node.IndexId;
        AddSheetTitle = "编辑代理节点";
        AddProtocolIndex = node.ConfigType == EConfigType.HTTP ? 1 : 0;
        AddRemarks = node.Remarks;
        AddAddress = node.Address;
        AddPort = node.Port > 0 ? node.Port.ToString() : string.Empty;
        AddUsername = node.Username;
        AddPassword = node.Password;
        QuickPasteText = string.Empty;
        IsAddSheetOpen = true;
    }

    private async Task SaveQuickNodeAsync()
    {
        if (!int.TryParse(AddPort?.Trim(), out var port) || port is <= 0 or >= 65536)
        {
            await ShowToastInteraction.HandleSafe("端口号必须是 1-65535 之间的数字");
            return;
        }

        var protocol = AddProtocolIndex == 1 ? EConfigType.HTTP : EConfigType.SOCKS;
        var (ok, msg, _) = await _backend.AddOrUpdateSimpleProxyAsync(
            protocol,
            AddAddress,
            port,
            AddUsername,
            AddPassword,
            AddRemarks,
            _editingIndexId);

        if (ok)
        {
            IsAddSheetOpen = false;
            await RefreshNodesAsync();
            AppendLog(msg);
        }
        await ShowToastInteraction.HandleSafe(msg);
    }

    private async Task SmartImportPasteAsync()
    {
        var protocol = AddProtocolIndex == 1 ? EConfigType.HTTP : EConfigType.SOCKS;
        var (count, msg) = await _backend.SmartImportTextAsync(QuickPasteText, protocol);
        if (count > 0)
        {
            QuickPasteText = string.Empty;
            IsAddSheetOpen = false;
            await RefreshNodesAsync();
            AppendLog(msg);
        }
        await ShowToastInteraction.HandleSafe(msg);
    }

    private async Task ImportFromClipboardAsync()
    {
        var clip = await ReadClipboardInteraction.HandleSafe(RxVoid.Default);
        if (string.IsNullOrWhiteSpace(clip))
        {
            await ShowToastInteraction.HandleSafe("剪贴板为空");
            return;
        }

        var (count, msg) = await _backend.SmartImportTextAsync(clip, EConfigType.SOCKS);
        if (count > 0)
        {
            await RefreshNodesAsync();
            AppendLog(msg);
        }
        await ShowToastInteraction.HandleSafe(msg);
    }

    private async Task DeleteNodeAsync(RocketNodeItem? node)
    {
        if (node == null) return;
        if (await _backend.DeleteNodeAsync(node.IndexId))
        {
            await RefreshNodesAsync();
            AppendLog($"已删除节点：{node.DisplayTitle}");
            await ShowToastInteraction.HandleSafe($"已删除 {node.DisplayTitle}");
        }
    }

    private async Task SaveSettingsAsync()
    {
        if (int.TryParse(LocalPortInput?.Trim(), out var port) && port is > 1024 and < 65535)
        {
            var inbound = _config.Inbound?.FirstOrDefault();
            if (inbound != null)
            {
                inbound.LocalPort = port;
                inbound.AllowLANConn = AllowLan;
            }
            LocalEndpointText = $"127.0.0.1:{port}";
        }

        await ConfigTextHandler.SaveConfig();
        await ShowToastInteraction.HandleSafe("设置已保存");
        AppendLog($"设置已更新：本地端口 {LocalEndpointText}，局域网共享 {(AllowLan ? "开" : "关")}");
    }

    public void RefreshCoreStatus()
    {
        var (ok, status, _) = _backend.CheckCoreBinaryAvailable(ECoreType.Xray);
        if (!ok)
        {
            var sb = _backend.CheckCoreBinaryAvailable(ECoreType.sing_box);
            if (sb.Available)
            {
                CoreStatusText = sb.StatusText;
                CoreStatusColorHex = "#34C759";
                return;
            }
        }

        CoreStatusText = status;
        CoreStatusColorHex = ok ? "#34C759" : "#FF9500";
    }

    private void OpenDataFolder()
    {
        var path = Utils.StartupPath();
        if (Utils.IsWindows())
        {
            ProcUtils.ProcessStart(path);
        }
        else if (Utils.IsMacOS())
        {
            ProcUtils.ProcessStart("open", path);
        }
        else
        {
            ProcUtils.ProcessStart("xdg-open", path);
        }
    }

    public async Task ShutdownCleanlyAsync()
    {
        _durationTimer.Stop();
        if (IsConnected)
        {
            await _backend.DisconnectAsync();
        }
    }

    private void AppendLog(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var line = $"[{DateTime.Now:HH:mm:ss}] {message.Trim()}";
        Logs.Insert(0, line);
        while (Logs.Count > 200)
        {
            Logs.RemoveAt(Logs.Count - 1);
        }
    }
}
