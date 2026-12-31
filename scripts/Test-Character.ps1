#Requires -Version 7.0
[CmdletBinding()]
param([string] $Path = (Join-Path $PSScriptRoot '../assets/character'))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$groups = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../docs/character-assets.json') -Raw | ConvertFrom-Json
$folder = [IO.Path]::TrimEndingDirectorySeparator((Get-Item -LiteralPath $Path).FullName)
$names = @(Get-ChildItem -LiteralPath $folder -File -Force -Filter '*.png' | ForEach-Object Name)
$missing = @($groups.files | Where-Object { $_ -cnotin $names })
$extra = @($names | Where-Object { $_ -cnotin $groups.files })
# The source directory retains retired corner drawings. Candidate folders
# contain only the sprites embedded by BailongPet.csproj.
if ($folder -eq [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../assets/character'))) {
    $extra = @($extra | Where-Object { $_ -cnotlike 'corner*.png' })
}
if ($missing.Count -or $extra.Count) {
    $issues = @(
        if ($missing.Count) { "缺少 $($missing -join '、')" }
        if ($extra.Count) { "多出 $($extra -join '、')" }
    )
    throw "请核对贴图文件名及大小写。$($issues -join '。')"
}

# 先按 Rust 打包器的要求检查原始 PNG，再用 Windows 解码后的像素逐格检查透明背景。
Add-Type -TypeDefinition @'
using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;

public static class BailongSpriteCheck
{
    public static void Header(string path, int width, int height)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        var bytes = reader.ReadBytes(26);
        string name = Path.GetFileName(path);
        if (bytes.Length < 26 || BitConverter.ToString(bytes, 0, 16) != "89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52")
            throw new InvalidDataException($"{name} 缺少有效的 PNG 文件头。");
        var w = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16));
        var h = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20));
        if (w != width || h != height)
            throw new InvalidDataException($"{name} 为 {w}×{h}，需要 {width}×{height}。");
        if (bytes[24] != 8 || bytes[25] != 6)
            throw new InvalidDataException($"{name} 请导出为每通道 8 位的 RGBA PNG。");
    }

    public static int Alpha(string name, IntPtr pixels, int stride, int w, int h, int splitX, int splitY)
    {
        if (splitX < 1 || splitX > w || splitY < 1 || splitY > h)
            throw new InvalidDataException($"{name} 分格线超出画布，请核对 character-assets.json。");
        int[] xs = { 0, splitX, w }, ys = { 0, splitY, h };
        int cells = 0;
        for (int row = 0; ys[row] < h; row++)
        for (int col = 0; xs[col] < w; col++)
        {
            bool clear = false, ink = false;
            for (int y = ys[row]; y < ys[row+1] && !(clear && ink); y++)
            for (int x = xs[col]; x < xs[col+1]; x++)
            {
                byte alpha = Marshal.ReadByte(pixels, y * stride + x * 4 + 3);
                if (alpha == 0) clear = true;
                else ink = true;
                if (clear && ink) break;
            }
            if (!clear || !ink)
                throw new InvalidDataException($"{name} 第 {row+1} 行第 {col+1} 格" +
                    (ink ? "缺少全透明像素。" : "是空白帧。"));
            cells++;
        }
        return cells;
    }
}
'@

$cells = 0
foreach ($group in $groups) {
    foreach ($name in $group.files) {
        $file = Join-Path $folder $name
        [BailongSpriteCheck]::Header($file, $group.width, $group.height)
        $image = [System.Drawing.Bitmap]::new($file)
        try {
            $bounds = [System.Drawing.Rectangle]::new(0, 0, $image.Width, $image.Height)
            $data = $image.LockBits($bounds, 'ReadOnly', 'Format32bppArgb')
            try {
                $cells += [BailongSpriteCheck]::Alpha($name, $data.Scan0, $data.Stride, $image.Width, $image.Height,
                    $group.splitX, $group.splitY)
            } finally {
                $image.UnlockBits($data)
            }
        } finally {
            $image.Dispose()
        }
    }
}

"已检查 $($groups.files.Count) 张贴图、$cells 个图格，文件名、尺寸、8 位 RGBA 格式与分格透明度均符合要求。"
