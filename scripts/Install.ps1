#Requires -Version 5.1
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# 使用当前宿主自带的模块，兼容从 PowerShell 7 启动的 Windows PowerShell。
Import-Module (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Utility/Microsoft.PowerShell.Utility.psd1')
Import-Module (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Management/Microsoft.PowerShell.Management.psd1')

function Test-BailongDesktopRuntime {
    $root = $env:DOTNET_ROOT_X64
    if (-not $root) { $root = $env:DOTNET_ROOT }
    if (-not $root) {
        $root = [Microsoft.Win32.Registry]::GetValue(
            'HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', $null)
    }
    if (-not $root) { $root = Join-Path $env:ProgramW6432 'dotnet' }
    $dotnet = Join-Path $root 'dotnet.exe'
    if (-not (Test-Path -LiteralPath $dotnet -PathType Leaf)) { return $false }
    $runtimes = & $dotnet --list-runtimes --arch x64
    return $LASTEXITCODE -eq 0 -and [bool]($runtimes -match '^Microsoft\.WindowsDesktop\.App 10\.0\.\d+\s')
}

function Install-BailongStickerLinks($Shell, [string] $Exe, [string] $Data, [string] $Programs, [string] $Desktop) {
    $stickers = [ordered]@{ Xiaoyun = '小云'; Xiaoxing = '小星' }
    foreach ($parent in $Programs, $Desktop) {
        $folder = Join-Path $parent '桌面伙伴'
        if ($parent -eq $Programs) { [void][IO.Directory]::CreateDirectory($folder) }
        if (![IO.Directory]::Exists($folder) -or
            ([IO.File]::GetAttributes($folder) -band [IO.FileAttributes]::ReparsePoint)) { continue }
        foreach ($id in $stickers.Keys) {
            $title = "$($stickers[$id]) · 桌面贴纸"
            $path = Join-Path $folder "$title.lnk"
            $exists = [IO.File]::Exists($path)
            # 开始菜单提供新入口，桌面只接管旧版安装的同一角色。
            if (!$exists -and $parent -eq $Desktop) { continue }
            if ([IO.Directory]::Exists($path) -or
                ($exists -and ([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint))) { continue }
            $link = $Shell.CreateShortcut($path)
            if ($exists) {
                $legacy = Join-Path $Data "Themes\$id\Sticker.exe"
                if ($link.TargetPath -ne $legacy -or $link.Arguments) { continue }
            }
            $link.TargetPath = $Exe
            $link.Arguments = '--sticker ' + $id.ToLowerInvariant()
            $link.Description = $title
            $link.WorkingDirectory = [IO.Path]::GetDirectoryName($Exe)
            $link.IconLocation = "$Exe,0"
            $link.Save()
        }
    }
}

$app = Join-Path $PSScriptRoot 'app'
$manifest = Join-Path $app 'SHA256SUMS'
if (-not (Test-Path -LiteralPath $manifest -PathType Leaf)) {
    throw '请完整解压 Windows 发布包，再双击其中的“安装.cmd”。'
}
if (-not [Environment]::Is64BitOperatingSystem) { throw '白龙娘桌宠需要 64 位 Windows。' }
if (-not (Test-BailongDesktopRuntime)) {
    [Console]::Error.WriteLine('请先安装 .NET 10 桌面运行时 x64，再运行安装程序。https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe')
    exit 10
}

$files = @('BailongPet.exe', 'bailong_pixels.dll', 'libwebp-LICENSE.txt', 'LICENSE',
    'THIRD-PARTY-NOTICES.md', 'libwebp-sys-LICENSE.txt', 'portrait-8k.png', 'Uninstall.ps1')
$checksums = @(Get-Content -LiteralPath $manifest -Encoding UTF8)
if ($checksums.Count -ne $files.Count) { throw '安装包清单不完整，请重新解压发布包。' }
$bytes = 0L
foreach ($name in $files) {
    $file = Get-Item -LiteralPath (Join-Path $app $name)
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    if ($file.Length -eq 0 -or $checksums -notcontains "$hash  $name") {
        throw "文件校验失败，请重新解压发布包：$name"
    }
    $bytes += $file.Length
}
$version = (Get-Item -LiteralPath (Join-Path $app 'BailongPet.exe')).VersionInfo.ProductVersion.Split('+')[0]

$homeDir = Join-Path $env:LOCALAPPDATA 'Programs\BailongPet'
$data = Join-Path $env:LOCALAPPDATA 'BailongPet'
$exe = Join-Path $homeDir 'BailongPet.exe'
$uninstall = Join-Path $homeDir 'Uninstall.ps1'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\BailongPet'
$powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$upgrade = Test-Path -LiteralPath $key
if ($upgrade) {
    if ((Get-Item -LiteralPath $key).GetValue('InstallLocation') -ne $homeDir) {
        throw '现有的 BailongPet 安装记录指向其他目录。'
    }
} elseif ((Test-Path -LiteralPath $homeDir) -and (Get-ChildItem -LiteralPath $homeDir -Force | Select-Object -First 1)) {
    throw "安装目录已被占用：$homeDir"
}

$shell = New-Object -ComObject WScript.Shell
$entries = @(
    @{ Folder='DesktopDirectory'; Title='白龙娘'; Arguments='' }
    @{ Folder='Programs'; Title='白龙娘'; Arguments='' }
    @{ Folder='Programs'; Title='切换角色与同步皮肤'; Arguments='--skins' }
)
$links = foreach ($entry in $entries) {
    $path = Join-Path ([Environment]::GetFolderPath($entry.Folder)) ($entry.Title + '.lnk')
    $link = $shell.CreateShortcut($path)
    if ((Test-Path -LiteralPath $path) -and $link.TargetPath -ne $exe) {
        throw "同名快捷方式指向其他应用：$path"
    }
    $link.Arguments = $entry.Arguments
    $link.Description = $entry.Title
    $link
}

# 旧版在退出时保存位置与偏好。等待文件句柄释放后再替换程序。
foreach ($process in [Diagnostics.Process]::GetProcessesByName('BailongPet')) {
    if ($process.Path -ne $exe) { continue }
    if ($process.SessionId -ne [Diagnostics.Process]::GetCurrentProcess().SessionId) {
        throw '请先在其他登录会话中退出白龙娘。'
    }
    $signal = Start-Process -FilePath $exe -ArgumentList '--exit' -WindowStyle Hidden -PassThru
    if (-not $signal.WaitForExit(5000) -or $signal.ExitCode -ne 0 -or -not $process.WaitForExit(10000)) {
        throw '请从托盘退出白龙娘后重试。'
    }
}

[void][IO.Directory]::CreateDirectory($homeDir)
[void][IO.Directory]::CreateDirectory($data)
foreach ($name in $files) {
    $destination = if ($name -eq 'portrait-8k.png') {
        Join-Path $data '白龙娘-8K.png'
    } else {
        Join-Path $homeDir $name
    }
    Copy-Item -LiteralPath (Join-Path $app $name) -Destination $destination -Force
}

foreach ($link in $links) {
    $link.TargetPath = $exe
    $link.WorkingDirectory = $homeDir
    $link.IconLocation = "$exe,0"
    $link.Save()
}
Install-BailongStickerLinks $shell $exe $data ([Environment]::GetFolderPath('Programs')) ([Environment]::GetFolderPath('DesktopDirectory'))

$entry = @{
    DisplayName = '白龙娘桌宠'
    DisplayVersion = $version
    DisplayIcon = "$exe,0"
    InstallLocation = $homeDir
    InstallDate = Get-Date -Format 'yyyyMMdd'
    UninstallString = '"{0}" -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "{1}"' -f $powershell, $uninstall
    NoModify = 1
    NoRepair = 1
    EstimatedSize = [int][Math]::Ceiling($bytes / 1KB)
}
if (-not $upgrade) { New-Item -Path $key -Force | Out-Null }
foreach ($field in $entry.GetEnumerator()) {
    $kind = if ($field.Value -is [int]) { 'DWord' } else { 'String' }
    New-ItemProperty -LiteralPath $key -Name $field.Key -Value $field.Value -PropertyType $kind -Force | Out-Null
}

# The pet itself is the visible, interactive application.
Start-Process -FilePath $exe -WorkingDirectory $homeDir
