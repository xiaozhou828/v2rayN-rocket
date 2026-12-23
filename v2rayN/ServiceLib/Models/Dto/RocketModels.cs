namespace ServiceLib.Models.Dto;

public enum ERocketRoutingMode
{
    Config = 0, // 配置（分流/绕过大陆）
    Proxy = 1,  // 代理（全局代理）
    Direct = 2, // 直连（绕过代理）
}

public partial class RocketNodeItem : ReactiveObject
{
    public string IndexId { get; set; } = string.Empty;
    public EConfigType ConfigType { get; set; } = EConfigType.SOCKS;
    public string Address { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    [Reactive]
    public partial string Remarks { get; set; }

    [Reactive]
    public partial bool IsSelected { get; set; }

    [Reactive]
    public partial int DelayMs { get; set; }

    [Reactive]
    public partial string DelayText { get; set; }

    [Reactive]
    public partial string DelayColorHex { get; set; }

    public string ProtocolBadge => ConfigType switch
    {
        EConfigType.SOCKS => "SOCKS5",
        EConfigType.HTTP => "HTTP",
        EConfigType.Shadowsocks => "SS",
        EConfigType.VMess => "VMess",
        EConfigType.VLESS => "VLESS",
        EConfigType.Trojan => "Trojan",
        EConfigType.Hysteria2 => "Hy2",
        EConfigType.WireGuard => "WG",
        _ => ConfigType.ToString()
    };

    public bool HasAuth => !string.IsNullOrWhiteSpace(Username);

    public string EndpointDisplay => Port > 0 ? $"{Address}:{Port}" : Address;

    public string DisplayTitle => string.IsNullOrWhiteSpace(Remarks) ? EndpointDisplay : Remarks;

    public RocketNodeItem()
    {
        Remarks = string.Empty;
        DelayText = string.Empty;
        DelayColorHex = "#8E8E93";
    }

    public void UpdateDelay(int delayMs)
    {
        DelayMs = delayMs;
        if (delayMs <= 0)
        {
            DelayText = "超时";
            DelayColorHex = "#FF3B30";
        }
        else if (delayMs < 200)
        {
            DelayText = $"{delayMs} ms";
            DelayColorHex = "#34C759";
        }
        else if (delayMs < 500)
        {
            DelayText = $"{delayMs} ms";
            DelayColorHex = "#FF9500";
        }
        else
        {
            DelayText = $"{delayMs} ms";
            DelayColorHex = "#FF3B30";
        }
    }

    public static RocketNodeItem FromProfile(ProfileItem item, string? activeIndexId, int delayMs = 0)
    {
        var node = new RocketNodeItem
        {
            IndexId = item.IndexId ?? string.Empty,
            ConfigType = item.ConfigType,
            Remarks = item.Remarks ?? string.Empty,
            Address = item.Address ?? string.Empty,
            Port = item.Port,
            Username = item.Username ?? string.Empty,
            Password = item.Password ?? string.Empty,
            IsSelected = !string.IsNullOrEmpty(activeIndexId) && item.IndexId == activeIndexId,
        };

        if (delayMs > 0)
        {
            node.UpdateDelay(delayMs);
        }
        else if (delayMs < 0)
        {
            node.UpdateDelay(-1);
        }

        return node;
    }
}
