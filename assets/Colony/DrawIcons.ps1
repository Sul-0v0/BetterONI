# Render the three SVGs with WPF in PowerShell 7 on Windows.
using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging

param(
    [ValidateRange(16, 1024)][int]$Size = 96,
    [string]$OutputDir = $PSScriptRoot
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore
[void][IO.Directory]::CreateDirectory($OutputDir)

foreach ($name in 'BrandIcon','QualityIcon','DataIcon') {
    [xml]$doc = Get-Content -LiteralPath "$PSScriptRoot\$name.svg" -Raw -Encoding UTF8
    $svg = $doc.DocumentElement
    if ($svg.viewBox -ne '0 0 24 24') { throw "Unexpected grid in $name" }
    $pen = [Pen]::new([Brushes]::White, [double]$svg.'stroke-width')
    $pen.LineJoin = $pen.StartLineCap = $pen.EndLineCap = 'Round'
    $visual = [DrawingVisual]::new()
    $draw = $visual.RenderOpen()
    $scale = 4 * $Size / 24
    $draw.PushTransform([ScaleTransform]::new($scale, $scale))
    foreach ($node in $svg.ChildNodes) {
        if ($node.LocalName -eq 'title' -or $node.NodeType -eq 'Comment') { continue }
        $brush = if ($node.fill -eq 'currentColor') { [Brushes]::White }
        $line = if ($node.stroke -ne 'none') { $pen }
        switch ($node.LocalName) {
            'path' { $draw.DrawGeometry($brush, $line, [Geometry]::Parse($node.d)) }
            'circle' { $draw.DrawEllipse($brush, $line, [Point]::new($node.cx, $node.cy), $node.r, $node.r) }
            default { throw "Unsupported SVG element $($node.LocalName)" }
        }
    }
    $draw.Pop()
    $draw.Close()
    $large = [RenderTargetBitmap]::new($Size*4, $Size*4, 96, 96, [PixelFormats]::Pbgra32)
    $large.Render($visual)
    $small = [TransformedBitmap]::new($large, [ScaleTransform]::new(0.25, 0.25))
    $pixels = [byte[]]::new($Size*$Size*4)
    $small.CopyPixels($pixels, $Size*4, 0)
    # Preserve white RGB even in transparent texels for Unity's mipmaps.
    for ($i = 0; $i -lt $pixels.Length; $i += 4) {
        $pixels[$i] = $pixels[$i+1] = $pixels[$i+2] = 255
    }
    $image = [BitmapSource]::Create($Size, $Size, 96, 96, [PixelFormats]::Bgra32, $null, $pixels, $Size*4)
    $png = [PngBitmapEncoder]::new()
    $png.Frames.Add([BitmapFrame]::Create($image))
    $stream = [IO.File]::Create((Join-Path $OutputDir "$name.png"))
    try { $png.Save($stream) } finally { $stream.Dispose() }
}
