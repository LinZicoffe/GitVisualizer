# 生成应用程序图标：WPF-UI BranchFork24 风格
try { Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class IconHelper {
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr hIcon);
}
"@ } catch { }

Add-Type -AssemblyName System.Drawing

$size = 256
$bmp = New-Object System.Drawing.Bitmap($size, $size)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality

$g.FillRectangle([System.Drawing.Brushes]::Black, 0, 0, $size, $size)

$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 18)
$cx = [int]($size / 2)

# Y 形分支 + 顶横线
$g.DrawLine($pen, $cx, 48, $cx, 168)
$lx = $cx - 68; $rx = $cx + 68
$g.DrawLine($pen, $cx, 120, $lx, 200)
$g.DrawLine($pen, $cx, 120, $rx, 200)
$g.FillEllipse([System.Drawing.Brushes]::White, $cx - 16, 48 - 16, 32, 32)
$g.FillEllipse([System.Drawing.Brushes]::White, $lx - 16, 200 - 16, 32, 32)
$g.FillEllipse([System.Drawing.Brushes]::White, $rx - 16, 200 - 16, 32, 32)
$g.DrawLine($pen, $cx - 56, 56, $cx + 56, 56)

$pen.Dispose(); $g.Dispose()

# 转换为 ICO — 使用绝对路径避开 PowerShell 中文路径问题
$outputPath = [System.IO.Path]::GetFullPath(
    [System.IO.Path]::Combine($PWD.Path, "git可视化", "Assets", "icon.ico"))
Write-Host "Output: $outputPath"

$hIcon = $bmp.GetHicon()
try {
    $icon = [System.Drawing.Icon]::FromHandle($hIcon)
    $fs = [System.IO.File]::Create($outputPath)
    $icon.Save($fs)
    $fs.Close()
    $icon.Dispose()
    Write-Host "OK - icon.ico ($size`x$size)" -ForegroundColor Green
} finally { [IconHelper]::DestroyIcon($hIcon) | Out-Null }
$bmp.Dispose()
