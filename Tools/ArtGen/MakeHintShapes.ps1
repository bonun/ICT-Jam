<#
.SYNOPSIS
  Makes a plain white silhouette of every item PNG, used as the "something goes here" hint
  on puzzle spots: Assets/Art/Items/<id>.png -> Assets/Art/Items/Shapes/<id>.png.
  Alpha is kept, colour becomes white. ImportArt.ps1 runs this after importing; run it by hand
  after replacing an item PNG, then Tools > Build Level Game Scene.
#>
param([string]$Project)

$ErrorActionPreference = 'Stop'
if (-not $Project) { $Project = (Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "..\..")).Path }
Add-Type -AssemblyName System.Drawing

if (-not ('HintShapeTools' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class HintShapeTools
{
    public static void White(string path, string outPath)
    {
        using (var s = new Bitmap(path))
        using (var b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(b)) g.DrawImage(s, 0, 0, s.Width, s.Height);
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var p = new int[b.Width * b.Height];
            Marshal.Copy(d.Scan0, p, 0, p.Length);
            for (int i = 0; i < p.Length; i++) p[i] = (int)((uint)p[i] & 0xFF000000u) | 0xFFFFFF;
            Marshal.Copy(p, 0, d.Scan0, p.Length);
            b.UnlockBits(d);
            b.Save(outPath, ImageFormat.Png);
        }
    }
}
'@
}

$items = Join-Path $Project "Assets\Art\Items"
$shapes = Join-Path $items "Shapes"
New-Item -ItemType Directory -Force $shapes | Out-Null
foreach ($f in Get-ChildItem -LiteralPath $items -Filter *.png -File) {
    [HintShapeTools]::White($f.FullName, (Join-Path $shapes $f.Name))
    Write-Host "  shape Items/$($f.Name) -> Items/Shapes/$($f.Name)"
}
