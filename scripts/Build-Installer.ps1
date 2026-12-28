#Requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)] [string] $Archive)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Find-BailongMakeNSIS {
    $cmd = Get-Command 'makensis.exe' -CommandType Application -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $roots = @(
        $env:NSIS_HOME
        (Join-Path ${env:ProgramFiles(x86)} 'NSIS')
        (Join-Path $env:ProgramFiles 'NSIS')
        (Join-Path $env:LOCALAPPDATA 'Programs\NSIS')
    )
    $tauri = Join-Path $env:LOCALAPPDATA 'tauri'
    if (Test-Path -LiteralPath $tauri) {
        $roots += Get-ChildItem -LiteralPath $tauri -Directory -Filter 'NSIS-3.*' |
            Sort-Object LastWriteTime -Descending | Select-Object -ExpandProperty FullName
    }
    foreach ($root in $roots) {
        if ($root -and (Test-Path -LiteralPath "$root\makensis.exe" -PathType Leaf)) {
            return "$root\makensis.exe"
        }
    }
    throw '请安装 NSIS 3，将 makensis.exe 加入 PATH 或把 NSIS_HOME 指向安装目录。https://nsis.sourceforge.io/Download'
}

$compiler = Find-BailongMakeNSIS
$zip = Get-Item -LiteralPath $Archive
$hash = (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash
if ((Get-Content -LiteralPath ($zip.FullName + '.sha256') -Raw).Trim() -ne "$hash  $($zip.Name)") {
    throw 'ZIP 的 SHA-256 与发布摘要不一致。'
}

# Use the same app files and manifest as the versioned automatic update.
$name = 'BailongPet-Setup-win-x64.exe'
$target = Join-Path $zip.DirectoryName $name
$stage = Join-Path $zip.DirectoryName ([IO.Path]::GetRandomFileName())
[IO.Directory]::CreateDirectory($stage) | Out-Null
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $stage)
    $payload = Join-Path $stage 'app'
    $version = (Get-Item -LiteralPath "$payload\BailongPet.exe").VersionInfo.ProductVersion.Split('+')[0]
    if ($version -notmatch '^\d+\.\d+\.\d+$' -or $zip.Name -cne "BailongPet-$version-win-x64.zip") {
        throw "程序版本与发布包名称不匹配。$version / $($zip.Name)"
    }

    $output = Join-Path $stage $name
    & $compiler '/V2' '/WX' '/INPUTCHARSET' 'UTF8' "/DVERSION=$version" "/DPAYLOAD=$payload" "/DTARGET=$output" (Join-Path $PSScriptRoot 'Setup.nsi')
    if ($LASTEXITCODE -ne 0) { throw "NSIS 编译失败，退出码 $LASTEXITCODE。" }
    $digest = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::Move($output, $target, $true)
    [IO.File]::WriteAllText("$target.sha256", "$digest  $name" + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
} finally {
    [IO.Directory]::Delete($stage, $true)
}
Get-Item -LiteralPath $target, "$target.sha256"
