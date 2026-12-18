$ErrorActionPreference = "Stop"

# 1. 从 .csproj 中提取唯一权威版本号
[xml]$csproj = Get-Content ".\SaaSDesktopShell.csproj"
$version = $csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "未在 SaaSDesktopShell.csproj 中找到 <Version> 配置！" }

# 配置你的公网发布基础地址（用于自动生成 version.json 中的下载直链）
# 你的 GitHub Releases 精准下载基础路径
$repoSlug = "kucoll/saas-desktop-shell"
$releaseBaseUrl = "https://github.com/$repoSlug/releases/download/v$version"

# 2. 初始化隔离的临时构建目录与标准产物输出目录
$tempRoot = ".\build_temp"
$portableDir = "$tempRoot\portable"
$standaloneDir = "$tempRoot\standalone"
$artifactDir = ".\release_artifacts\v$version"

if (Test-Path $tempRoot) { Remove-Item $tempRoot -Recurse -Force }
if (Test-Path $artifactDir) { Remove-Item $artifactDir -Recurse -Force }
New-Item -ItemType Directory -Path $portableDir, $standaloneDir, $artifactDir | Out-Null

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host " 开始执行标准发版构建流水线 | 版本: v$version" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

# 3. 阶段一：构建轻量化绿色便携版 (Portable ZIP)
Write-Host "[1/4] 正在构建轻量化绿色版 (依赖系统 .NET 运行时)..." -ForegroundColor Yellow
dotnet publish -c Release -r win-x64 --self-contained false -o $portableDir
Get-ChildItem -Path $portableDir -Include *.pdb, *.xml -Recurse | Remove-Item -Force

$zipName = "SaaSDesktopShell_v${version}_win-x64_Portable.zip"
$zipPath = "$artifactDir\$zipName"
Compress-Archive -Path "$portableDir\*" -DestinationPath $zipPath -Force

# 4. 阶段二：构建全独立单文件版 + Inno Setup 安装包
# 去掉 -p:IncludeAllContentForSelfExtract=true 这一行（保留 -p:IncludeNativeLibrariesForSelfExtract=true 即可）。
# 新版 .NET 默认会将托管程序集直接内存加载到单文件 EXE 中，不需要再解压到临时磁盘，启动更快且消除警告。
Write-Host "[2/4] 正在构建全独立单文件版 (免装环境)..." -ForegroundColor Yellow
dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $standaloneDir
Get-ChildItem -Path $standaloneDir -Include *.pdb, *.xml -Recurse | Remove-Item -Force

Write-Host "[3/4] 正在封装 Inno Setup 标准安装程序..." -ForegroundColor Yellow
$isccCandidates = @(
    "D:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
)
$isccPath = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $isccPath) { throw "未找到 ISCC.exe，请确认已安装 Inno Setup 6！" }

$setupName = "SaaSDesktopShell_Setup_v${version}_win-x64.exe"
& $isccPath "/DMyAppVersion=$version" "/DSourceDir=$standaloneDir" "/DOutDir=$artifactDir" ".\setup.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup 编译失败，退出码: $LASTEXITCODE" }

# 5. 阶段三：生成标准 SHA256 校验清单与云端 version.json
Write-Host "[4/4] 正在生成 SHA256 校验文件与云端 version.json..." -ForegroundColor Yellow
$hashLines = @()
foreach ($file in Get-ChildItem -Path $artifactDir -File) {
    $hash = (Get-FileHash -Path $file.FullName -Algorithm SHA256).Hash.ToLower()
    $hashLines += "$hash  $($file.Name)"
}
$hashLines | Out-File -FilePath "$artifactDir\SHA256SUMS.txt" -Encoding utf8

$versionManifest = @{
    latestVersion      = $version
    minRequiredVersion = $version
    releaseNotes       = "1. 客户端外壳更新至 v$version`n2. 优化硬件通信与系统托盘稳定性"
    downloadUrl        = "$releaseBaseUrl/$setupName"
    portableUrl        = "$releaseBaseUrl/$zipName"
} | ConvertTo-Json -Depth 3
$versionManifest | Out-File -FilePath "$artifactDir\version.json" -Encoding utf8

# 6. 清理临时构建目录
Remove-Item $tempRoot -Recurse -Force

Write-Host "==========================================================" -ForegroundColor Green
Write-Host " 全量发版构建成功！所有产物已归档至: $artifactDir" -ForegroundColor Green
Get-ChildItem -Path $artifactDir | ForEach-Object {
    Write-Host ("  - {0,-45} ({1:N2} MB)" -f $_.Name, ($_.Length / 1MB)) -ForegroundColor White
}
Write-Host "==========================================================" -ForegroundColor Green