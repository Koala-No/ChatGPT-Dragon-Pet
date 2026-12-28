#Requires -Version 7.0
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $root 'artifacts/publish/win-x64'
$release = Join-Path $root 'artifacts/release'
if (Test-Path -LiteralPath (Join-Path $publish 'BailongPet.dll')) {
    throw '请先用 scripts/Build.ps1 生成单文件发布目录。'
}

$payload = [ordered]@{}
foreach ($name in 'BailongPet.exe', 'bailong_pixels.dll', 'libwebp-LICENSE.txt', 'LICENSE',
        'THIRD-PARTY-NOTICES.md', 'libwebp-sys-LICENSE.txt') {
    $payload[$name] = Get-Item -LiteralPath (Join-Path $publish $name)
}
$payload['portrait-8k.png'] = Get-Item -LiteralPath (Join-Path $root 'assets/portrait-8k.png')
$payload['Uninstall.ps1'] = Get-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall.ps1')
$version = $payload['BailongPet.exe'].VersionInfo.ProductVersion.Split('+')[0]
if ($version -notmatch '^\d+\.\d+\.\d+(?:-[a-z0-9.-]+)?$') {
    throw "BailongPet.exe 的产品版本格式有误：$version"
}

$zipName = "BailongPet-$version-win-x64.zip"
[void][IO.Directory]::CreateDirectory($release)
$target = Join-Path $release $zipName
$temp = Join-Path $release ([IO.Path]::GetRandomFileName())
$utf8 = [Text.UTF8Encoding]::new($false)
try {
    $zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create, $utf8)
    try {
        foreach ($name in '安装.cmd', 'Install.ps1') {
            $path = Join-Path $PSScriptRoot $name
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $path, $name)
        }
        $checksums = foreach ($name in $payload.Keys) {
            $item = $payload[$name]
            if ($item.Length -eq 0) { throw "发布文件为空：$name" }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $item.FullName, "app/$name")
            $hash = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            "$hash  $name"
        }
        $manifest = $zip.CreateEntry('app/SHA256SUMS')
        $manifest.LastWriteTime = $payload['BailongPet.exe'].LastWriteTime
        $writer = [IO.StreamWriter]::new($manifest.Open(), $utf8)
        try { $writer.WriteLine([string]::Join([Environment]::NewLine, $checksums)) }
        finally { $writer.Dispose() }
    } finally { $zip.Dispose() }

    $digest = (Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::Move($temp, $target, $true)
    [IO.File]::WriteAllText("$target.sha256", "$digest  $zipName" + [Environment]::NewLine, $utf8)
} finally {
    if (Test-Path -LiteralPath $temp -PathType Leaf) { Remove-Item -LiteralPath $temp }
}
Get-Item -LiteralPath $target, "$target.sha256"
& (Join-Path $PSScriptRoot 'Build-Installer.ps1') -Archive $target
