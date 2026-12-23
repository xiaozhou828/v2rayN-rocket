# Shadowrocket · v2rayN (macOS & Windows 跨平台版)

基于 [2dust/v2rayN](https://github.com/2dust/v2rayN) 原仓库深度重构的 **macOS 小火箭（Shadowrocket）风格桌面端**，前后端均按小火箭极简交互重新设计，同时完整适配 **macOS** 与 **Windows** 系统。

---

## 核心改造亮点

### 1. 小火箭风格前端（`v2rayN.Desktop` · Avalonia UI）
- **极简卡片式主界面**（440×780 紧凑窗口，自适应深色/浅色模式）：告别原版密密麻麻的表格、菜单栏与调试日志堆叠。
- **顶部总开关卡片**：一键开关连接，实时显示连接状态、当前节点与已连接时长。
- **全局路由三段切换**：内联一键切换 **配置（绕过大陆智能分流）** / **代理（全局代理）** / **直连（绕过代理）**。
- **一键连通性测试**：并发检测所有节点延迟，红/橙/绿直观标注 `ms` 延迟。
- **四栏底部导航**：`首页` / `配置` / `数据` / `设置`，结构清晰，同时保留高级路由/DNS/订阅管理入口。
- **HTTP / SOCKS5 快捷添加面板（适配 IPRoyal 等住宅代理）**：
  - 支持直接粘贴 `ip:port:user:pass`、`socks5://user:pass@ip:port`、`http://user:pass@ip:port` 以及常见机场链接（支持多行批量导入）。
  - 支持手动填写协议、地址、端口、用户名、密码与备注。

### 2. 小火箭风格统一后端（`ServiceLib`）
- 新增 `RocketBackendService`（[RocketBackendService.cs](v2rayN/ServiceLib/Services/RocketBackendService.cs)）与 `RocketMainViewModel`（[RocketMainViewModel.cs](v2rayN/ServiceLib/ViewModels/RocketMainViewModel.cs)）：
  - **单开关托管**：打开开关自动选节点 → 生成内核配置 → 启动 `Xray` / `sing-box` → 接管系统代理（Windows WinINET / macOS `networksetup`）；关闭开关或退出程序自动清除系统代理并停止内核。
  - **点击节点即切换**：已连接状态下点击任意节点自动热切换，无需先断再连。
  - **零内核即可测速**：内置并发 TCP 连通性测速，添加节点后即可秒测延迟。

---

## 下载与使用

1. 前往本仓库 **Releases** 页面下载对应系统压缩包：
   - **Windows 64位**：`Shadowrocket-v2rayN-windows-x64.zip`
   - **macOS Apple Silicon (M1/M2/M3/M4)**：`Shadowrocket-v2rayN-osx-arm64.zip`
   - **macOS Intel**：`Shadowrocket-v2rayN-osx-x64.zip`
2. 解压后将对应平台的代理内核（`xray.exe` / `xray` 或 `sing-box`）放入程序目录 `bin/Xray/`（或 `bin/sing_box/`）。
3. 启动 `v2rayN`，点击右上角 `+` 或 `📋` 粘贴你的 `ip:port:user:pass` 代理，打开总开关即可使用！

---

## 本地编译（macOS & Windows）

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)：

```bash
git clone --recursive <你的仓库地址>
cd v2rayN-rocket

# 本机运行（macOS / Windows）
dotnet run --project v2rayN/v2rayN.Desktop/v2rayN.Desktop.csproj

# 打包 Windows 64位单文件版本
dotnet publish v2rayN/v2rayN.Desktop/v2rayN.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/win-x64

# 打包 macOS Apple Silicon 单文件版本
dotnet publish v2rayN/v2rayN.Desktop/v2rayN.Desktop.csproj -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true -o publish/osx-arm64
```

---

## 致谢
- 上游项目：[2dust/v2rayN](https://github.com/2dust/v2rayN)（GPL-3.0）
