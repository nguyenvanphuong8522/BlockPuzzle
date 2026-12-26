# Draws the art (Assets/Art, the loading screen, the damage digits) and synthesizes the sounds (Assets/Audio).
# Usage (from the project root):
#   powershell -ExecutionPolicy Bypass -File Tools/AssetGen/generate.ps1                     everything
#   powershell -ExecutionPolicy Bypass -File Tools/AssetGen/generate.ps1 -Only crab,fx_boom  only the jobs whose name
#                                                                      contains one of these (see AddJobs in ArtGen.cs)
#   ... -Only ","                                                       all the art, no sounds
#   ... -Out D:\Preview                                                 into another folder, to look before replacing
# Then in Unity run the menu "Survivor/Setup Art & Audio" to (re)link everything.
param([string]$Only = "", [string]$Out = "")

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Resolve-Path (Join-Path $here "..\..")
if ($Out) { $root = (New-Item -ItemType Directory -Force $Out).FullName }
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$exe = Join-Path $env:TEMP "SurvivorAssetGen.exe"

$sources = Get-ChildItem $here -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /optimize /nowarn:0162,0168,0219,0649 /out:$exe /r:System.Drawing.dll $sources
if ($LASTEXITCODE -ne 0) { throw "Compile failed" }

if ($Only) { & $exe $root $Only } else { & $exe $root }
if ($LASTEXITCODE -ne 0) { throw "Generation failed" }
