using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SaaSDesktopShell;

public partial class Form1 : Form
{
    private readonly WebView2 _webView = new();
    private readonly NotifyIcon _trayIcon = new();
    private bool _isRealExit = false; // 标记是否为真正的彻底退出

    // ================= 1. 终极形态切换开关 =================
    // false = 加载本地 wwwroot 目录（适合当前 Demo 或本地 Vue/React 打包产物）
    // true  = 加载云端远程 SaaS 地址（最终上线形态）
    private static readonly bool UseRemoteSaas = false;
    private const string RemoteSaasUrl = "https://yourdomain.com";
    private const string LocalVirtualHost = "app.local";
    // ========================================================

    public Form1()
    {
        Text = "SaaS 桌面客户端";
        Width = 1200;
        Height = 800;
        StartPosition = FormStartPosition.CenterScreen;

         // 设置窗口左上角与任务栏图标
        string iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        if (File.Exists(iconPath))
        {
            Icon = new Icon(iconPath);
        }


        _webView.Dock = DockStyle.Fill;
        Controls.Add(_webView);

        InitSystemTray();

        Load += async (_, _) => await InitWebViewAsync();

        FormClosing += OnFormClosingToTray;
    }

    // ================= 初始化 Windows 系统托盘 =================
    private void InitSystemTray()
    {
        _trayIcon.Text = "SaaS 桌面客户端（后台运行中）";
        _trayIcon.Icon = Icon ?? SystemIcons.Application;
        _trayIcon.Visible = true;

        // 双击托盘图标恢复并置顶窗口
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();

        // 创建托盘右键菜单
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("打开主界面", null, (_, _) => ShowMainWindow());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("彻底退出程序", null, (_, _) =>
        {
            _isRealExit = true;
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            Application.Exit();
        });

        _trayIcon.ContextMenuStrip = trayMenu;
    }

    private void ShowMainWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    // 拦截右上角关闭按钮：改为最小化隐藏到系统托盘（保持硬件通信不断开）
    private void OnFormClosingToTray(object? sender, FormClosingEventArgs e)
    {
        // 如果是代码触发的退出（如自动升级重启或托盘点“彻底退出”），直接放行
        if (_isRealExit || e.CloseReason == CloseReason.ApplicationExitCall || e.CloseReason == CloseReason.WindowsShutDown)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            return;
        }

        // 否则取消关闭，隐藏主窗口到托盘并弹出右下角气泡提示
        e.Cancel = true;
        Hide();
        _trayIcon.ShowBalloonTip(2000, "SaaS 桌面客户端", "程序已最小化到系统托盘，硬件服务仍在后台运行。", ToolTipIcon.Info);
    }

    private async Task InitWebViewAsync()
    {

        string userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SaaSDesktopShell", "WebView2Cache");
        // System.Diagnostics.Debug.WriteLine
        System.Diagnostics.Debug.WriteLine($"WebView2 user data folder: {userDataFolder}");

        var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
        // 【关键】必须先等待这一行初始化完成，CoreWebView2 才不会为 null
        await _webView.EnsureCoreWebView2Async(env);


        #if DEBUG
        // 开发环境：允许按 F12 打开开发者工具和右键菜单
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
        _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
        #else
        // 生产发布环境（Release）：彻底禁用 F12、快捷键检查和默认右键菜单
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
        _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        #endif

        // 2. 自动放行摄像头与麦克风权限
        _webView.CoreWebView2.PermissionRequested += (_, e) =>
        {
            // 仅放行摄像头（Camera）和麦克风（Microphone）权限
            if (e.PermissionKind == CoreWebView2PermissionKind.Camera ||
                e.PermissionKind == CoreWebView2PermissionKind.Microphone)
            {
                e.State = CoreWebView2PermissionState.Allow;
            }
        };

        // 3. 注入本地桥接对象
        _webView.CoreWebView2.AddHostObjectToScript("bridge", new NativeBridge(_webView));

        // 4. 加载页面
        if (UseRemoteSaas)
        {
            // 【终极形态】直接加载云端 SaaS 系统
            _webView.Source = new Uri(RemoteSaasUrl);
        }
        else
        {
            // 【本地目录形态】将 wwwroot 文件夹映射为 https://app.local
            string wwwrootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            Directory.CreateDirectory(wwwrootPath);

            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                LocalVirtualHost,
                wwwrootPath,
                CoreWebView2HostResourceAccessKind.Allow);

            // 自动加载 wwwroot/index.html（兼容 Vue/React 单页应用相对路径）
            _webView.Source = new Uri($"https://{LocalVirtualHost}/index.html");
            // System.Diagnostics.Debug.WriteLine
            Console.WriteLine($"Local virtual host: {LocalVirtualHost}, source URL: {_webView.Source.AbsoluteUri}");
        }
    }
}
