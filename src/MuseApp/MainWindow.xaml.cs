using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;

namespace MuseApp;

public partial class MainWindow : Window
{
    private const string HomeUrl = "https://muse.ai/";

    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int WmSetIcon = 0x0080;
    private const int IconSmall = 0;
    private const int IconBig = 1;

    private static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MuseDesktop");

    private static readonly string WebViewDataDir = Path.Combine(DataDir, "WebView2");
    private static readonly string WindowStateFile = Path.Combine(DataDir, "window.json");

    private static readonly string[] InAppHosts =
    {
        "muse.ai",
        "meta.com",
        "meta.ai",
        "facebook.com",
        "fb.com",
        "fbcdn.net",
        "fbsbx.com",
        "instagram.com",
        "cdninstagram.com",
        "whatsapp.com",
        "whatsapp.net",
        "google.com",
        "gstatic.com",
        "googleusercontent.com"
    };

    private static readonly string[] RedirectHosts =
    {
        "l.meta.ai",
        "l.facebook.com",
        "lm.facebook.com",
        "l.instagram.com"
    };

    private bool _loading;
    private bool _exiting;
    private Forms.NotifyIcon? _trayIcon;
    private System.Drawing.Icon? _windowIcon;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => PrepareTitleBar();
        RestoreWindowBounds();
        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _trayIcon?.Dispose();
            _trayIcon = null;
            _windowIcon?.Dispose();
            _windowIcon = null;
        };
        CreateTrayIcon();
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    public void AllowExit()
    {
        _exiting = true;
    }

    private void CreateTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开 Muse", null, (_, _) => BringToFront());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => ExitApplication());

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Muse",
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                BringToFront();
            }
        };
    }

    private static System.Drawing.Icon LoadTrayIcon() => LoadIconFromResource(16)!;

    private static System.Drawing.Icon? LoadIconFromResource(int size)
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Assets/muse.ico"));
        var stream = new MemoryStream();
        resource.Stream.CopyTo(stream);
        stream.Position = 0;
        return new System.Drawing.Icon(stream, new System.Drawing.Size(size, size));
    }

    private void ExitApplication()
    {
        _exiting = true;
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        SaveWindowBounds();

        if (_exiting)
        {
            return;
        }

        e.Cancel = true;
        WindowState = WindowState.Minimized;
    }

    private void PrepareTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var white = 0x00FFFFFF;
        var black = 0x000000;
        var lightMode = 0;
        DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref lightMode, sizeof(int));
        DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref white, sizeof(int));
        DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref black, sizeof(int));

        var blankIcon = CreateBlankIcon();
        _windowIcon = LoadIconFromResource(48);

        if (blankIcon == IntPtr.Zero || _windowIcon is null)
        {
            return;
        }

        SendMessage(hwnd, WmSetIcon, (IntPtr)IconSmall, blankIcon);
        SendMessage(hwnd, WmSetIcon, (IntPtr)IconBig, _windowIcon.Handle);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIcon(IntPtr instance, int width, int height, byte planes, byte bits, byte[] andMask, byte[] xorMask);

    private static IntPtr CreateBlankIcon()
    {
        var andMask = new byte[16 * 16 / 8];
        Array.Fill(andMask, (byte)0xFF);
        var xorMask = new byte[16 * 16 * 4];
        return CreateIcon(IntPtr.Zero, 16, 16, 1, 32, andMask, xorMask);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, WebViewDataDir);
            await Web.EnsureCoreWebView2Async(environment);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show(
                "未检测到 Microsoft Edge WebView2 运行时，无法启动 Muse。\n\n" +
                "请安装后重试：https://go.microsoft.com/fwlink/p/?LinkId=2124703",
                "Muse",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
            return;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Muse 启动失败：" + ex.Message,
                "Muse",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
            return;
        }

        var core = Web.CoreWebView2;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.NavigationStarting += OnNavigationStarting;
        core.NewWindowRequested += OnNewWindowRequested;
        core.NavigationCompleted += OnNavigationCompleted;

        _loading = true;
        core.Navigate(HomeUrl);
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (TryGetRedirectTarget(e.Uri, out var redirect))
        {
            e.Cancel = true;
            OpenExternally(redirect);
            return;
        }

        if (IsExternalLink(e.Uri))
        {
            e.Cancel = true;
            OpenExternally(e.Uri);
        }
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;

        if (TryGetRedirectTarget(e.Uri, out var redirect))
        {
            OpenExternally(redirect);
            return;
        }

        if (IsExternalLink(e.Uri))
        {
            OpenExternally(e.Uri);
            return;
        }

        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            Web.CoreWebView2.Navigate(uri.AbsoluteUri);
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_loading && e.IsSuccess)
        {
            _loading = false;
            Overlay.Visibility = Visibility.Collapsed;
            return;
        }

        if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
        {
            _loading = false;
            Progress.Visibility = Visibility.Collapsed;
            OverlayText.Text = "无法加载 Muse，请检查网络连接后重新打开应用。";
            Overlay.Visibility = Visibility.Visible;
        }
    }

    private static bool IsExternalLink(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme == Uri.UriSchemeMailto || uri.Scheme == "tel")
        {
            return true;
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var host = uri.Host;
        foreach (var allowed in InAppHosts)
        {
            if (host.Equals(allowed, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryGetRedirectTarget(string? url, out string target)
    {
        target = url ?? string.Empty;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            !RedirectHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0 || pair[..separator] != "u")
            {
                continue;
            }

            var decoded = Uri.UnescapeDataString(pair[(separator + 1)..]);
            if (Uri.TryCreate(decoded, UriKind.Absolute, out var destination) &&
                (destination.Scheme == Uri.UriSchemeHttp || destination.Scheme == Uri.UriSchemeHttps))
            {
                target = decoded;
            }

            break;
        }

        return true;
    }

    private static void OpenExternally(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Nothing sensible to do when the shell has no handler for the link.
        }
    }

    private void RestoreWindowBounds()
    {
        var work = SystemParameters.WorkArea;
        Width = Math.Clamp(work.Width * 0.9, 800, 1280);
        Height = Math.Clamp(work.Height * 0.9, 600, 860);
        Left = work.Left + (work.Width - Width) / 2;
        Top = work.Top + (work.Height - Height) / 2;

        try
        {
            if (!File.Exists(WindowStateFile))
            {
                return;
            }

            var state = JsonSerializer.Deserialize<WindowBounds>(File.ReadAllText(WindowStateFile));
            if (state is null || !state.IsValid())
            {
                return;
            }

            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualTop = SystemParameters.VirtualScreenTop;
            var virtualWidth = SystemParameters.VirtualScreenWidth;
            var virtualHeight = SystemParameters.VirtualScreenHeight;

            var overlapsVisibleScreen =
                state.Left < virtualLeft + virtualWidth &&
                state.Left + state.Width > virtualLeft &&
                state.Top < virtualTop + virtualHeight &&
                state.Top + state.Height > virtualTop;

            if (!overlapsVisibleScreen)
            {
                return;
            }

            Left = state.Left;
            Top = state.Top;
            Width = state.Width;
            Height = state.Height;

            if (state.Maximized)
            {
                WindowState = WindowState.Maximized;
            }
        }
        catch
        {
            // A damaged state file should never block startup.
        }
    }

    private void SaveWindowBounds()
    {
        try
        {
            var bounds = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, Width, Height);
            if (bounds.IsEmpty || double.IsNaN(bounds.Width) || bounds.Width <= 0)
            {
                return;
            }

            Directory.CreateDirectory(DataDir);
            var state = new WindowBounds(
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                WindowState == WindowState.Maximized);
            File.WriteAllText(WindowStateFile, JsonSerializer.Serialize(state));
        }
        catch
        {
            // Failing to persist window geometry is not worth interrupting shutdown.
        }
    }

    private sealed record WindowBounds(double Left, double Top, double Width, double Height, bool Maximized)
    {
        public bool IsValid()
        {
            return double.IsFinite(Left) &&
                   double.IsFinite(Top) &&
                   double.IsFinite(Width) &&
                   double.IsFinite(Height) &&
                   Width >= 640 &&
                   Height >= 480;
        }
    }
}
