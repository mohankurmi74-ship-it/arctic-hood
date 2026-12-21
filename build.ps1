$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fxDir  = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wv2Lib = Join-Path $PSScriptRoot "vendor\webview2\lib\net462"
$wv2Native = Join-Path $PSScriptRoot "vendor\webview2\runtimes\win-x64\native\WebView2Loader.dll"

$refs = @(
    "$fxDir\System.dll",
    "$fxDir\System.Windows.Forms.dll",
    "$fxDir\System.Drawing.dll",
    "$fxDir\System.Core.dll",
    "$fxDir\Microsoft.CSharp.dll",
    "$fxDir\System.Xaml.dll",
    "$fxDir\Microsoft.VisualBasic.dll",
    "$fxDir\System.Web.Extensions.dll",
    "$fxDir\System.Xml.dll",
    "$fxDir\System.Xml.Linq.dll",
    "$fxDir\System.Management.dll",
    "$wpfDir\WindowsBase.dll",
    "$wpfDir\PresentationCore.dll",
    "$wpfDir\PresentationFramework.dll",
    "$wv2Lib\Microsoft.Web.WebView2.Core.dll",
    "$wv2Lib\Microsoft.Web.WebView2.Wpf.dll"
)

$sources = @(
    "src\Brand.cs",
    "src\Theme.cs",
    "src\YtmThemes.cs",
    "src\Models.cs",
    "src\StudioCatalog.cs",
    "src\BetterLyricsService.cs",
    "src\Lyrics.cs",
    "src\LyricScene.cs",
    "src\ClassicLyrics.cs",
    "src\TypewriterPaper.cs",
    "src\OriginalLyrics.cs",
    "src\AmberTrail.cs",
    "src\YtmFeaturesUi.cs",
    "src\Ambient.cs",
    "src\NotchWindow.cs",
    "src\MiniPlayerWindow.cs",
    "src\Icons.cs",
    "src\ApiServices.cs",
    "src\YouTubeWebPlayer.cs",
    "src\AudioEngine.cs",
    "src\WindowsPlayback.cs",
    "src\MainWindow.cs",
    "src\Program.cs"
)

$args = @(
    "/nologo",
    "/optimize+",
    "/platform:x64",
    "/target:winexe",
    "/resource:Assets\AmberTrail.avi,Sonora.AmberTrail.avi",
    "/resource:Assets\Brand\arctic-hood.png,Sonora.Brand.png",
    "/win32icon:Assets\Brand\arctic-hood.ico",
    "/out:Arctic hood.exe"
)
foreach ($r in $refs) {
    $args += "/reference:$r"
}
$args += $sources

Write-Host "Building Arctic hood.exe (x64 + WebView2)..."
& $csc @args
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Copy-Item "$wv2Lib\Microsoft.Web.WebView2.Core.dll" $PSScriptRoot -Force
Copy-Item "$wv2Lib\Microsoft.Web.WebView2.Wpf.dll" $PSScriptRoot -Force
Copy-Item $wv2Native $PSScriptRoot -Force

Write-Host "Successfully built Arctic hood.exe"

$musicDir = Join-Path $PSScriptRoot 'Music'
if (-not (Test-Path (Join-Path $musicDir 'Glass Tide.wav'))) {
    [void][Reflection.Assembly]::LoadFrom((Resolve-Path '.\Arctic hood.exe').Path)
    [Sonora.StudioCatalog]::BuildMusic($musicDir)
}
