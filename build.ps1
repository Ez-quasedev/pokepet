$ErrorActionPreference = 'Stop'
$dir = 'C:\Users\eliezer.antonio\.gemini\antigravity\scratch\pokemon-pet'
$spritesDir = Join-Path $dir 'sprites'
$icoPath = Join-Path $dir 'pokepet.ico'
$srcPath = Join-Path $dir 'PokePet.cs'
$outPath = Join-Path $dir 'PokePet.exe'
$rspPath = Join-Path $dir 'build.rsp'

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap(48, 48, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)
$red = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(232, 56, 56))
$white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$dark = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(35, 35, 40), 3.5)
$darkFill = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(35, 35, 40))

$g.FillPie($red, 3, 3, 42, 42, 180, 180)
$g.FillPie($white, 3, 3, 42, 42, 0, 180)
$g.DrawEllipse($dark, 3, 3, 42, 42)
$g.DrawLine($dark, 3, 24, 45, 24)
$g.FillEllipse($darkFill, 17, 17, 14, 14)
$g.FillEllipse($white, 20, 20, 8, 8)
$g.Dispose()

$pngStream = New-Object System.IO.MemoryStream
$bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()
$pngStream.Dispose()
$bmp.Dispose()

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]1)
$bw.Write([byte]48)
$bw.Write([byte]48)
$bw.Write([byte]0)
$bw.Write([byte]0)
$bw.Write([uint16]1)
$bw.Write([uint16]32)
$bw.Write([uint32]$pngBytes.Length)
$bw.Write([uint32]22)
$bw.Write($pngBytes)
$bw.Close()
$fs.Close()

$rspLines = New-Object System.Collections.Generic.List[string]
$rspLines.Add('/nologo')
$rspLines.Add('/target:winexe')
$rspLines.Add('/optimize+')
$rspLines.Add('/codepage:65001')
$rspLines.Add("/win32icon:`"$icoPath`"")
$rspLines.Add('/r:System.Windows.Forms.dll')
$rspLines.Add('/r:System.Drawing.dll')
$rspLines.Add("/out:`"$outPath`"")

# Embed all 100 sprite files directly into PokePet.exe
foreach ($style in @('hgss', 'gba', 'emerald', 'gbc')) {
    $sub = Join-Path $spritesDir $style
    if (Test-Path $sub) {
        Get-ChildItem -Path $sub -Filter '*.png' | ForEach-Object {
            $resName = "${style}_$($_.Name)"
            $rspLines.Add("/resource:`"$($_.FullName)`",$resName")
        }
    }
}
Get-ChildItem -Path $spritesDir -Filter '*.gif' | ForEach-Object {
    $resName = "bw_$($_.Name)"
    $rspLines.Add("/resource:`"$($_.FullName)`",$resName")
}

$rspLines.Add("`"$srcPath`"")
[System.IO.File]::WriteAllLines($rspPath, $rspLines, [System.Text.Encoding]::UTF8)

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc "@$rspPath"
if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}
$resCount = ($rspLines | Where-Object { $_ -like '/resource:*' }).Count
$info = Get-Item $outPath
Write-Output "Built $($info.Name) ($($info.Length) bytes) with $resCount embedded sprites!"
