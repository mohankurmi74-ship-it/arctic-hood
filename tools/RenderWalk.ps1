param([int]$Frame = -1)
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'RenderWalk.cs') -ReferencedAssemblies System.Drawing,System.Core
$root = Split-Path $PSScriptRoot
if ($Frame -ge 0) {
    [RenderWalk]::Render(@((Join-Path $root "Assets\AmberTrail-$Frame.jpg"), "$Frame"))
} else {
    [RenderWalk]::Render(@((Join-Path $root 'Assets\AmberTrail.avi')))
}
