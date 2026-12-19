

vscode安装 C# Dev Kit插件

```bash
dotnet --version
dotnet --list-sdks

dotnet new winforms -n SaaSDesktopShell

nuget list source
dotnet nuget add source https://api.nuget.org/v3/index.json -n nuget.org
dotnet nuget remove source nuget.org


dotnet add package Microsoft.Web.WebView2
dotnet add package System.IO.Ports


dotnet run

# 打包可执行文件,独立单文件绿色版（最省心，客户电脑无需装任何 .NET 环境）
# • 只有一个约 65MB 的 .exe 文件，发给客户放到任意文件夹双击就能运行（Win10/Win11 自带 WebView2）。
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

# 极小体积版（约 3MB ~ 5MB）,
# • 特点：体积只有几兆，但如果客户电脑没装过 .NET 10 Desktop Runtime，首次双击时 Windows 会自动弹出一个官方下载引导框提示客户安装。
dotnet publish -c Release -r win-x64 --self-contained false



你可以先按上面的步骤把 内置测试页（NavigateToString） 跑起来，看看点击按钮后是否能成功听到蜂鸣器声并弹出原生系统窗口。跑通后如果你需要我补充 自动升级接口的完整 C# 下载安装代码，或者进一步对接 具体某个串口协议的十六进制（Hex）字节流收发，随时告诉我！

```


## 生成模拟dll
```bash

dotnet new classlib -n VendorDeviceMock
cd VendorDeviceMock
dotnet add package DNNE
dotnet build -c Release -r win-x64

```

# VendorDeviceMock.csproj内容
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <!-- 指定生成的文件名为 vendor_device.dll -->
    <AssemblyName>vendor_device</AssemblyName>
  </PropertyGroup>
</Project>
```

## PowerShell 7安装
新版跨平台 PowerShell 7（pwsh）原生默认以 UTF-8 解析所有脚本，不会有任何中文乱码问题，如果需要可以通过 winget install Microsoft.PowerShell 安装。


## zig编译dll

```bash

winget install zig.zig
zig cc -shared -o vendor_device.dll vendor_device.c
# 生成 32 位 DLL
zig cc -target x86-windows -shared -s -Wl,--out-implib,nul -o vendor_device_win32.dll vendor_device.c 
zig cc -target x86-windows -shared -s -Wl,--out-implib,nul -o vendor_device_win32.dll vendor_device.c vendor_device.def

# 不生成不生成 .pdb和.lib
zig cc -shared -s -Wl,--out-implib,nul -o vendor_device.dll vendor_device.c


```

## git

```bash

# 打上与 SaaSDesktopShell.csproj 中 <Version> 一致的标签触发云端构建
git tag v1.0.0
git push origin v1.0.0

# 如果之前已经打过同名的 v1.0.0 标签，想重新触发只需先删掉旧标签：再重新执行打标签和推送即可
git tag -d v1.0.0 && git push origin :refs/tags/v1.0.0
# 一键重新打标签并推送
git tag -d v1.0.0 && git push origin :refs/tags/v1.0.0 && git tag v1.0.0 && git push origin v1.0.0
```