using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Reflection;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using HidSharp;

namespace SaaSDesktopShell;

[ClassInterface(ClassInterfaceType.AutoDual)]
[ComVisible(true)]
public class NativeBridge
{
    private readonly WebView2 _webView;
    private SerialPort? _serialPort;

    // 私有字段：保存当前打开的 HID 设备与后台读取取消令牌
    private HidStream? _hidStream;
    private CancellationTokenSource? _hidCts;

    // 【上线配置点 1】：正式上线时，在这里填入你的 SaaS 域名（如 "https://yourdomain.com"）
    // 当前保留 "demo.local" 用于加载本地演示页面，"" 用于兼容本地调试
    private static readonly string[] AllowedHosts = { "app.local", "https://yourdomain.com", "localhost" };

    public NativeBridge(WebView2 webView)
    {
        _webView = webView;
    }

    private void EnsureTrustedOrigin()
    {
        var uri = _webView.Source;
        if (uri == null || !AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException($"拒绝来自未授权域名的调用: {uri?.Host}");
        }
    }

    // ================= 1. 客户端外壳版本 =================
    // public string GetShellVersion() => "1.0.0";
    /**
     * 获取客户端外壳版本号,从当前运行的 .exe 元数据中动态读取版本号（自动去掉末尾多余的 .0）
     */
    public string GetShellVersion()
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        return ver != null ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : "1.0.0";
    }

    // ================= 2. 本地文件读写 =================
    public string ReadLocalFile(string fileName)
    {
        EnsureTrustedOrigin();
        string baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SaaSDesktopShell");
        Directory.CreateDirectory(baseDir);
        string fullPath = Path.GetFullPath(Path.Combine(baseDir, fileName));
        if (!fullPath.StartsWith(baseDir)) throw new UnauthorizedAccessException("非法文件路径");

        return File.Exists(fullPath) ? File.ReadAllText(fullPath) : "(文件尚未创建)";
    }

    public string WriteLocalFile(string fileName, string content)
    {
        EnsureTrustedOrigin();
        string baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SaaSDesktopShell");
        Directory.CreateDirectory(baseDir);
        string fullPath = Path.GetFullPath(Path.Combine(baseDir, fileName));
        if (!fullPath.StartsWith(baseDir)) throw new UnauthorizedAccessException("非法文件路径");

        File.WriteAllText(fullPath, content);
        return fullPath; // 返回实际保存的本地路径方便演示查看
    }

    // ================= 3. 标准串口通信 =================
    public string GetSerialPorts()
    {
        EnsureTrustedOrigin();
        return JsonSerializer.Serialize(SerialPort.GetPortNames());
    }

    public string OpenSerialPort(string portName, int baudRate)
    {
        EnsureTrustedOrigin();
        try
        {
            CloseSerialPort();
            _serialPort = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One);
            _serialPort.DataReceived += (_, _) =>
            {
                try
                {
                    string data = _serialPort.ReadExisting();
                    _webView.BeginInvoke(() =>
                    {
                        string safeJson = JsonSerializer.Serialize(data);
                        _webView.ExecuteScriptAsync($"window.dispatchEvent(new CustomEvent('serial-data', {{ detail: {safeJson} }}));");
                    });
                }
                catch { }
            };
            _serialPort.Open();
            return JsonSerializer.Serialize(new { success = true, message = $"已打开 {portName} ({baudRate})" });
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new { success = false, message = ex.Message });
        }
    }

    public string SendSerialData(string text)
    {
        EnsureTrustedOrigin();
        if (_serialPort is { IsOpen: true })
        {
            _serialPort.Write(text);
            return "发送成功";
        }
        return "串口未打开";
    }

    public void CloseSerialPort()
    {
        if (_serialPort != null)
        {
            if (_serialPort.IsOpen) _serialPort.Close();
            _serialPort.Dispose();
            _serialPort = null;
        }
    }

    // ================= 4. 原生 DLL 调用测试 =================
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [DllImport("kernel32.dll")]
    private static extern bool Beep(uint dwFreq, uint dwDuration);

    public string TestNativeDll(string message)
    {
        EnsureTrustedOrigin();
        Beep(850, 250);

        // 获取所属主窗体句柄，使系统弹窗成为严格的应用级模态窗口（锁定背后的主窗口）
        IntPtr ownerHwnd = IntPtr.Zero;
        if (_webView.FindForm() is Form mainForm)
        {
            ownerHwnd = mainForm.Handle;
        }

         // 0x40 (信息图标) | 0x0000 (MB_APPLMODAL 应用模态) | 0x10000 (MB_SETFOREGROUND 置顶焦点)
        int btn = MessageBoxW(ownerHwnd, message, "原生 DLL 桥接调用成功", 0x40 | 0x10000);
        // int btn = MessageBoxW(IntPtr.Zero, message, "原生 DLL 桥接调用成功", 0x40);
        return $"原生 user32.dll & kernel32.dll 调用完成，弹窗返回值: {btn}";
    }

    // ================= 新增 1：直接保存 Base64 照片为本地 .jpg 文件 =================
    public string SavePhotoToJpg(string base64Data, string fileName)
    {
        EnsureTrustedOrigin();
        string photoDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SaaSDesktopShell", "Photos");
        Directory.CreateDirectory(photoDir);

        // 去掉 "data:image/jpeg;base64," 前缀
        int commaIdx = base64Data.IndexOf(',');
        string pureBase64 = commaIdx >= 0 ? base64Data[(commaIdx + 1)..] : base64Data;
        byte[] imgBytes = Convert.FromBase64String(pureBase64);

        string safeName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName)
            ? $"photo_{DateTime.Now:yyyyMMdd_HHmmss}.jpg"
            : fileName);
        string fullPath = Path.Combine(photoDir, safeName);
        File.WriteAllBytes(fullPath, imgBytes);

        return fullPath; // 返回本地保存的完整路径
    }

    // ================= 新增 2：调用 vendor_device.dll 读取 ID / IC 卡 =================
    [DllImport("dll\\vendor_device.dll", CallingConvention = CallingConvention.StdCall)]
    private static extern int Vendor_ReadIdCard(byte[] outBuffer, int bufferSize);

    [DllImport("dll\\vendor_device.dll", CallingConvention = CallingConvention.StdCall)]
    private static extern int Vendor_ReadIcCard(byte[] outBuffer, int bufferSize);

    public string ReadCardFromDll(string cardType)
    {
        EnsureTrustedOrigin();
        byte[] buf = new byte[256];
        int ret = cardType.Equals("IC", StringComparison.OrdinalIgnoreCase)
            ? Vendor_ReadIcCard(buf, buf.Length)
            : Vendor_ReadIdCard(buf, buf.Length);

        string rawText = System.Text.Encoding.UTF8.GetString(buf).TrimEnd('\0');
        return JsonSerializer.Serialize(new { code = ret, type = cardType.ToUpper(), result = rawText });
    }


    // ================= 5. USB HID 免驱设备枚举、发送与后台异步监听 =================
    // 1) 枚举本机所有已连接的 USB HID 设备（返回 VID、PID 与设备名称）
    public string GetHidDevices()
    {
        EnsureTrustedOrigin();
        var list = DeviceList.Local.GetHidDevices().Select(d =>
        {
            string name;
            try { name = d.GetProductName(); } catch { name = "未知 HID 设备"; }
            return new
            {
                vid = $"0x{d.VendorID:X4}",
                pid = $"0x{d.ProductID:X4}",
                vendorId = d.VendorID,
                productId = d.ProductID,
                productName = name,
                maxInputLen = d.GetMaxInputReportLength(),
                maxOutputLen = d.GetMaxOutputReportLength()
            };
        }).ToList();

        return JsonSerializer.Serialize(list);
    }

    // 2) 按 VID 和 PID 打开指定 HID 设备，并开启后台线程持续监听设备主动上报的数据
    public bool OpenHidDevice(int vendorId, int productId)
    {
        EnsureTrustedOrigin();
        CloseHidDevice();

        var device = DeviceList.Local.GetHidDevices(vendorId, productId).FirstOrDefault();
        if (device == null) throw new Exception($"未找到指定的 HID 设备 (VID:{vendorId:X4}, PID:{productId:X4})");

        if (!device.TryOpen(out _hidStream))
            throw new Exception("打开 HID 设备失败，可能被系统独占（如键盘/鼠标）或被其他程序占用");

        _hidStream.ReadTimeout = Timeout.Infinite;
        int inputLen = device.GetMaxInputReportLength();
        _hidCts = new CancellationTokenSource();
        var token = _hidCts.Token;

        // 开启后台线程持续读取 HID 报文，收到后转成十六进制字符串推送给前端 JS
        Task.Run(() =>
        {
            byte[] buffer = new byte[inputLen];
            while (!token.IsCancellationRequested && _hidStream != null)
            {
                try
                {
                    int bytesRead = _hidStream.Read(buffer, 0, buffer.Length);
                    if (bytesRead > 0)
                    {
                        string hexStr = BitConverter.ToString(buffer, 0, bytesRead).Replace("-", " ");
                        _webView.BeginInvoke(() =>
                        {
                            string safeJson = JsonSerializer.Serialize(hexStr);
                            _webView.ExecuteScriptAsync($"window.dispatchEvent(new CustomEvent('hid-data', {{ detail: {safeJson} }}));");
                        });
                    }
                }
                catch { break; }
            }
        }, token);

        return true;
    }

    // 3) 向已打开的 HID 设备发送十六进制报文（例如 "00 01 02 FF"）
    public bool SendHidHexData(string hexString)
    {
        EnsureTrustedOrigin();
        if (_hidStream == null) throw new Exception("请先打开 HID 设备");

        byte[] payload = hexString
            .Split(new[] { ' ', '-', ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(h => Convert.ToByte(h, 16))
            .ToArray();

        _hidStream.Write(payload);
        return true;
    }

    public void CloseHidDevice()
    {
        _hidCts?.Cancel();
        _hidStream?.Close();
        _hidStream?.Dispose();
        _hidStream = null;
    }

    // ================= 6. 客户端静默自动更新下载模块 =================
    // 传入新版本安装包下载地址（如 Inno Setup 打包的 Setup_v1.0.1.exe），下载后触发静默覆盖安装并退出当前进程
    public async Task<string> DownloadAndInstallUpdate(string installerUrl)
    {
        EnsureTrustedOrigin();
        if (!Uri.TryCreate(installerUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("仅允许通过 HTTPS 协议下载更新包");
        }

        string tempFile = Path.Combine(Path.GetTempPath(), $"SaaSShell_Update_{Guid.NewGuid():N}.exe");

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? -1L;
        await using var contentStream = await response.Content.ReadAsStreamAsync();
        await using var fileStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

        byte[] buffer = new byte[8192];
        long totalRead = 0;
        int lastPercent = -1;
        int bytesRead;

        while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
            totalRead += bytesRead;

            // 实时向网页端推送下载进度百分比（0~100）
            if (totalBytes > 0)
            {
                int percent = (int)(totalRead * 100 / totalBytes);
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    _webView.BeginInvoke(() =>
                    {
                        _webView.ExecuteScriptAsync($"window.dispatchEvent(new CustomEvent('update-progress', {{ detail: {percent} }}));");
                    });
                }
            }
        }
        await fileStream.FlushAsync();
        fileStream.Close();

        // 启动 Inno Setup 静默安装参数（/VERYSILENT 无界面覆盖，/SUPPRESSMSGBOXES 屏蔽提示框）
        Process.Start(new ProcessStartInfo
        {
            FileName = tempFile,
            Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART",
            UseShellExecute = true
        });

        // 延迟 500ms 退出当前旧版本进程，解除 exe 文件占用
        _ = Task.Delay(500).ContinueWith(_ => Application.Exit());
        return "下载完成，正在启动静默升级...";
    }

}
