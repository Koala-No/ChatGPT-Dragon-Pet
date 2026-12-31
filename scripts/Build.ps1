#Requires -Version 7.0
[CmdletBinding()]
param([switch] $Package)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Find-BailongDevCmd {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere -PathType Leaf) {
        $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath -utf8
        if ($LASTEXITCODE -ne 0) { throw "vswhere 查询失败，退出码 $LASTEXITCODE。" }
        if ($vs) { return Join-Path $vs 'Common7\Tools\VsDevCmd.bat' }
    }

    # Windows can still resolve a registered IDE when the VS Installer catalog is empty.
    $ide = [Microsoft.Win32.Registry]::GetValue(
        'HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\devenv.exe', '', $null)
    if ($ide) {
        $common7 = Split-Path -Parent (Split-Path -Parent $ide.Trim('"'))
        return Join-Path $common7 'Tools\VsDevCmd.bat'
    }
}

# Run from the repository root so dotnet resolves the SDK using global.json.
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $rust = & rustc.exe -vV
    if ($LASTEXITCODE -ne 0 -or $rust -notcontains 'host: x86_64-pc-windows-msvc' -or
        -not ($rust -match '^release: \d+\.\d+\.\d+$')) {
        throw '请使用 Rust stable-x86_64-pc-windows-msvc 工具链。'
    }

    $publish = @('publish', 'src/BailongPet/BailongPet.csproj', '-c', 'Release', '-o', 'artifacts/publish/win-x64')
    $cl = Get-Command cl.exe -CommandType Application -ErrorAction SilentlyContinue
    $ready = $cl -and ($env:VSCMD_ARG_TGT_ARCH -eq 'x64' -or $cl.Source -match '\\x64\\cl\.exe$')
    $setup = if (-not $ready) { Find-BailongDevCmd }
    if ($setup -and (Test-Path -LiteralPath $setup -PathType Leaf)) {
        # Initialize MSVC only inside the child shell, retaining its PATH and SDK settings for Cargo.
        & $env:ComSpec /d /s /c ('call "{0}" -arch=x64 -host_arch=x64 -no_logo && dotnet.exe {1}' -f $setup, ($publish -join ' '))
    } else {
        # PackSprites owns the native dependency graph, including incremental builds.
        & dotnet.exe @publish
    }
    if ($LASTEXITCODE -ne 0) { throw "发布失败，退出码 $LASTEXITCODE。" }
    if ($Package) { & (Join-Path $PSScriptRoot 'Package.ps1') }
} finally {
    Pop-Location
}
