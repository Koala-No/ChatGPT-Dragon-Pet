#Requires -Version 5.1
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# 使用当前宿主自带的模块，兼容从 PowerShell 7 启动的 Windows PowerShell。
Import-Module (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Utility/Microsoft.PowerShell.Utility.psd1')
Import-Module (Join-Path $PSHOME 'Modules/Microsoft.PowerShell.Management/Microsoft.PowerShell.Management.psd1')

function Remove-BailongStickerLinks($Shell, [string] $Exe, [string] $Programs, [string] $Desktop) {
    $stickers = [ordered]@{ xiaoyun = '小云'; xiaoxing = '小星' }
    foreach ($parent in $Programs, $Desktop) {
        $folder = Join-Path $parent '桌面伙伴'
        if (![IO.Directory]::Exists($folder) -or
            ([IO.File]::GetAttributes($folder) -band [IO.FileAttributes]::ReparsePoint)) { continue }
        foreach ($id in $stickers.Keys) {
            $title = "$($stickers[$id]) · 桌面贴纸"
            $path = Join-Path $folder "$title.lnk"
            if (![IO.File]::Exists($path) -or
                ([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint)) { continue }
            $link = $Shell.CreateShortcut($path)
            if ($link.TargetPath -eq $Exe -and $link.Arguments -ceq "--sticker $id" -and $link.Description -ceq $title) {
                Remove-Item -LiteralPath $path
            }
        }
    }
}

$homeDir = Join-Path $env:LOCALAPPDATA 'Programs\BailongPet'
$exe = Join-Path $homeDir 'BailongPet.exe'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\BailongPet'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$settingsDir = Join-Path $env:LOCALAPPDATA 'BailongPet'
$settings = Join-Path $settingsDir 'settings.json'
if ($PSCommandPath -ne (Join-Path $homeDir 'Uninstall.ps1') -or
    (Get-Item -LiteralPath $key).GetValue('InstallLocation') -ne $homeDir) {
    throw '卸载程序位置与安装记录不一致。'
}

foreach ($process in [Diagnostics.Process]::GetProcessesByName('BailongPet')) {
    if ($process.Path -ne $exe) { continue }
    if ($process.SessionId -ne [Diagnostics.Process]::GetCurrentProcess().SessionId) {
        throw '请先在其他登录会话中退出白龙娘。'
    }
    $signal = Start-Process -FilePath $exe -ArgumentList '--exit' -WindowStyle Hidden -PassThru
    if (-not $signal.WaitForExit(5000) -or $signal.ExitCode -ne 0 -or -not $process.WaitForExit(10000)) {
        throw '白龙娘仍在运行，请从托盘退出后重试。'
    }
}

$shell = New-Object -ComObject WScript.Shell
$links = @(
    (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '白龙娘.lnk')
    (Join-Path ([Environment]::GetFolderPath('Programs')) '白龙娘.lnk')
    (Join-Path ([Environment]::GetFolderPath('Programs')) '切换角色与同步皮肤.lnk')
    (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '桌面伙伴/切换角色与同步皮肤.lnk')
    (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '桌面伙伴/桌宠设置.lnk')
    (Join-Path ([Environment]::GetFolderPath('Startup')) 'BailongPet.lnk')
)
foreach ($path in $links) {
    if ((Test-Path -LiteralPath $path) -and $shell.CreateShortcut($path).TargetPath -eq $exe) {
        Remove-Item -LiteralPath $path
    }
}
Remove-BailongStickerLinks $shell $exe ([Environment]::GetFolderPath('Programs')) ([Environment]::GetFolderPath('DesktopDirectory'))
if (Test-Path -LiteralPath $run) {
    $startup = (Get-Item -LiteralPath $run).GetValue('BailongPet')
    $target = [regex]::Escape($exe)
    if ($startup -match "^\s*(?:`"$target`"|$target)(?:\s|$)") {
        Remove-ItemProperty -LiteralPath $run -Name BailongPet
    }
}

foreach ($name in 'BailongPet.exe', 'bailong_pixels.dll', 'libwebp-LICENSE.txt', 'LICENSE',
        'THIRD-PARTY-NOTICES.md', 'libwebp-sys-LICENSE.txt') {
    $path = Join-Path $homeDir $name
    if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
}
$portraits = foreach ($character in 'Lanxi', 'Liuguang', 'Douya') {
    $png = Join-Path $settingsDir "$character-8K.png"
    $png
    "$png.tmp"
}
foreach ($path in $portraits + @($settings, "$settings.tmp", (Join-Path $settingsDir '白龙娘-8K.png'),
        (Join-Path $settingsDir 'theme-sync.json'), (Join-Path $settingsDir 'theme-sync.json.tmp'),
        (Join-Path $settingsDir 'release-notices.txt'))) {
    if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
}
Remove-Item -LiteralPath $key
Remove-Item -LiteralPath $PSCommandPath
foreach ($folder in $settingsDir, $homeDir) {
    if ((Test-Path -LiteralPath $folder -PathType Container) -and
        -not (Get-ChildItem -LiteralPath $folder -Force | Select-Object -First 1)) {
        [IO.Directory]::Delete($folder)
    }
}
