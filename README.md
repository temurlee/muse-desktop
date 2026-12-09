# Muse 桌面版（Windows 套壳）

Muse 网页版（https://muse.ai/）的独立桌面窗口，基于 .NET 9 WPF + Microsoft Edge WebView2。

## 下载

到 [Releases](https://github.com/temurlee/muse-desktop/releases/latest) 下载 `Muse.exe`，双击即可运行，无需安装。

## 功能

- 打开即进入 Muse 页面，系统标准标题栏（纯白底、黑色标题），无地址栏与导航按钮
- 登录状态持久保存在 `%LOCALAPPDATA%\MuseDesktop\WebView2`，与日常使用的 Edge 互不影响
- 点关闭按钮只最小化到任务栏，程序继续在后台运行；再次双击 exe 会唤起并前置已打开的窗口
- 系统托盘常驻 Muse 图标，右键菜单“打开 Muse / 退出”，只有“退出”会真正结束进程
- 打开时恢复上次的窗口位置、大小与最大化状态
- Muse / Meta / Facebook / Instagram / WhatsApp / Google 账号域名留在应用内，其它链接用系统默认浏览器打开
- 高 DPI（PerMonitorV2）适配，内容清晰

## 运行环境

- Windows 10 / 11 x64
- .NET 9 桌面运行时（Microsoft.WindowsDesktop.App 9.x）
- Microsoft Edge WebView2 运行时（Win10/11 一般已随 Edge 安装）

缺少 WebView2 运行时会弹出提示并给出下载地址。

## 重新编译

在仓库根目录执行：

```powershell
dotnet publish src/MuseApp/MuseApp.csproj -c Release -o publish
```

产物 `publish/Muse.exe` 为单文件，约 1.4 MB。首次还原会从 `src/NuGet.config` 配置的源下载 WebView2 SDK。

## 本地数据

- `%LOCALAPPDATA%\MuseDesktop\WebView2`：登录 Cookie、缓存
- `%LOCALAPPDATA%\MuseDesktop\window.json`：窗口位置与大小

删除整个 `MuseDesktop` 目录即可清空登录状态与窗口设置。

## 说明

本项目只是网页的桌面容器，Muse 的账号、数据和功能均由 Meta 官方服务提供；应用不会读取或上传你的任何内容。
