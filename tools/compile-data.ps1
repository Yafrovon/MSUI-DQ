<# PIPE-01/02: build local packs from the player's MPQs. No database, SSH, or downloaded caches.
   Run from any directory. Outputs are local/ignored and can be discarded and rebuilt. #>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$ClientData,
    [Parameter(Mandatory=$true)][string]$Godot,
    [string]$OutputRoot,
    [switch]$Force
)
$ErrorActionPreference='Stop'
$fpsRepo=Split-Path $PSScriptRoot -Parent
$ClientData=(Resolve-Path -LiteralPath $ClientData).Path
$Godot=(Resolve-Path -LiteralPath $Godot).Path
if (!(Get-ChildItem -LiteralPath $ClientData -File -Filter '*.MPQ')) { throw 'Point -ClientData at the 1.12.1 Data directory containing the MPQs.' }
if (!(Test-Path -LiteralPath $Godot -PathType Leaf)) { throw 'Point -Godot at the Godot .NET console executable.' }
if (!$OutputRoot) { $OutputRoot=Join-Path $fpsRepo '_work' }
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null
$fpsReceipt=[ordered]@{ startedUtc=[DateTime]::UtcNow.ToString('O'); source='Local player MPQs and source checkouts; no SQL/SSH'; stages=@(); completed=$false }
$fpsReceiptPath=Join-Path $OutputRoot 'compile-receipt.json'
function Invoke-FpsStage([string]$Name,[string]$Program,[string[]]$Arguments) {
    $fpsWatch=[Diagnostics.Stopwatch]::StartNew()
    & $Program @Arguments
    $fpsCode=$LASTEXITCODE
    $fpsReceipt.stages+=@{name=$Name;exitCode=$fpsCode;seconds=[Math]::Round($fpsWatch.Elapsed.TotalSeconds,2)}
    $fpsReceipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $fpsReceiptPath -Encoding utf8
    if ($fpsCode -ne 0) { throw "$Name failed with exit code $fpsCode; see $fpsReceiptPath" }
}
Push-Location $fpsRepo
$fpsOldWorld=$env:FPS_WORLD
try {
    Invoke-FpsStage 'compiler' 'dotnet' @('build','src/Fps.PackBuilder','-c','Release')
    Invoke-FpsStage 'core tests' 'dotnet' @('test','tests/Fps.Core.Tests')
    Invoke-FpsStage 'Godot client' 'dotnet' @('build','godot/Fps.Client.csproj')
    $fpsCompiler=Join-Path $fpsRepo 'src/Fps.PackBuilder/bin/Release/net9.0/Fps.PackBuilder.dll'
    $fpsPacks=Join-Path $OutputRoot 'packs'
    $fpsWorld=Join-Path $OutputRoot 'world/brd'
    $fpsForceArgs=@(); if ($Force) { $fpsForceArgs=@('--force') }
    Invoke-FpsStage 'BRD world' 'dotnet' (@($fpsCompiler,'global-wmo','--client-data',$ClientData,'--output',$fpsWorld,'--map','BlackrockDepths','--spawn','456.929,34.0923,-68.0896,4.71239','--spawn-source','areatrigger_teleport 1466')+$fpsForceArgs)
    foreach($fpsKind in @('ui','items','gameobjects')) {
        Invoke-FpsStage $fpsKind 'dotnet' (@($fpsCompiler,$fpsKind,'--client-data',$ClientData,'--output',(Join-Path $fpsPacks "fps-$fpsKind"))+$fpsForceArgs)
    }
    Invoke-FpsStage 'spell visuals' 'dotnet' (@($fpsCompiler,'spells','--client-data',$ClientData,'--recipes','data/build','--output',(Join-Path $fpsPacks 'fps-spell-visuals'))+$fpsForceArgs)
    $fpsDisplays=((Get-Content -LiteralPath 'data/build/creatures.json' -Raw | ConvertFrom-Json).displayIds -join ',')
    Invoke-FpsStage 'creatures' 'dotnet' (@($fpsCompiler,'creatures','--client-data',$ClientData,'--output',(Join-Path $fpsPacks 'brd-creatures'),'--displays',$fpsDisplays)+$fpsForceArgs)
    $env:FPS_WORLD=Join-Path $fpsWorld 'world.json'
    # Native Godot must run hidden when a helper is launched with Start-Process.
    $fpsNavLog=Join-Path $OutputRoot 'navmesh-build.log'
    $fpsNavErr=Join-Path $OutputRoot 'navmesh-build.err'
    $fpsNav=Start-Process -FilePath $Godot -ArgumentList '--headless --path godot -- --bake-navmesh' -WindowStyle Hidden -RedirectStandardOutput $fpsNavLog -RedirectStandardError $fpsNavErr -PassThru -Wait
    $fpsReceipt.stages+=@{name='navigation';exitCode=$fpsNav.ExitCode;log='navmesh-build.log'}
    if ($fpsNav.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $fpsWorld 'navmesh.res'))) { throw 'Navigation bake failed; inspect its local logs.' }
    # DEC-106: the campaign's outdoor worlds, then one floor map per chapter.
    foreach($fpsTiled in @((Get-Content -LiteralPath 'data/build/worlds.json' -Raw | ConvertFrom-Json).worlds | Where-Object { $_.tiles })) {
        Invoke-FpsStage "$($fpsTiled.map) world" 'dotnet' (@($fpsCompiler,'tiles','--client-data',$ClientData,'--output',(Join-Path $OutputRoot "world/$($fpsTiled.output)"),'--map',$fpsTiled.map,'--tiles',$fpsTiled.tiles)+$fpsForceArgs)
        foreach($fpsChapter in $fpsTiled.chapters) {
            $fpsFloor=Join-Path $OutputRoot "world/$($fpsTiled.output)/nav-$fpsChapter.scn"
            if ((Test-Path -LiteralPath $fpsFloor) -and !$Force) { continue }
            $fpsNavLog=Join-Path $OutputRoot "navmesh-$fpsChapter.log"
            $fpsNav=Start-Process -FilePath $Godot -ArgumentList "--headless --path godot -- --bake-navmesh --chapter=$fpsChapter" -WindowStyle Hidden -RedirectStandardOutput $fpsNavLog -RedirectStandardError (Join-Path $OutputRoot "navmesh-$fpsChapter.err") -PassThru -Wait
            $fpsReceipt.stages+=@{name="navigation $fpsChapter";exitCode=$fpsNav.ExitCode;log="navmesh-$fpsChapter.log"}
            if ($fpsNav.ExitCode -ne 0 -or !(Test-Path -LiteralPath $fpsFloor)) { throw "Navigation bake failed for $fpsChapter; inspect its local logs." }
        }
    }
    # DEC-092: remember the selected editor locally for subsequent play.cmd launches.
    $fpsLocal=Join-Path $fpsRepo '_work'
    New-Item -ItemType Directory -Path $fpsLocal -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $fpsLocal 'godot-path.txt'),$Godot)
    $fpsReceipt.completed=$true
    $fpsReceipt.finishedUtc=[DateTime]::UtcNow.ToString('O')
    Write-Host "Build complete: $fpsReceiptPath"
    Write-Host "World: $env:FPS_WORLD (set FPS_WORLD to use a non-default output directory)."
} finally {
    $fpsReceipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $fpsReceiptPath -Encoding utf8
    $env:FPS_WORLD=$fpsOldWorld
    Pop-Location
}
