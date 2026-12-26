# MSUI-DQ · Blackrock Depths

My MangosSuperUI Quake/Doom project turns the full Blackrock Depths map into a single-player FPS. Start in the Detention Block, fight through 29 encounters and reach the Imperial Seat. The weapon is your class.

> **Bring your own complete World of Warcraft 1.12.1 client files.** You need the original MPQ archives in the client's Data folder. This repository contains source and gameplay definitions. It includes no client, extracted assets or playable build.
>
> **One public checkout is enough.** The [asset compiler sources](vendor/SuperUI-ARPG/README.md) are included. No private repository access, second checkout, database or WoW server is required.

## Soundtrack

The clone includes **Frag Pulse**, **Cellblock Overdrive**, **Piston Choir** and **Crown of Cinders**. The game loads them from `data/audio`. Adjust Action music in Options. In-game client sounds still require your own MPQs.

## Quickstart for players and AI agents

Use Windows, PowerShell, the .NET 9 SDK and [Godot 4.6.3 .NET for Windows x86_64](https://godotengine.org/download/archive/4.6.3-stable/). Extract the entire Godot archive. Keep the console executable together with GodotSharp. Allow NuGet access for the first restore. Git is optional if you download the ZIP.

1. Clone this repository from a writable directory. You can also use GitHub’s **Code → Download ZIP**, extract it and open PowerShell in the directory containing `play.cmd`. Skip this step if you already have the source.

```powershell
git clone https://github.com/Yafrovon/MSUI-DQ.git
Set-Location MSUI-DQ
```

2. From the MSUI-DQ root, set the two paths when prompted. Paste full paths without surrounding quotes. Point to the directory containing the MPQs directly and to the Godot executable ending in _console.exe. Keep the client outside the repository.

```powershell
$ClientData = Read-Host '1.12.1 Data directory'
$env:GODOT_MONO = Read-Host 'Godot 4.6.3 .NET console executable'
dotnet --list-sdks
dotnet --list-runtimes
& $env:GODOT_MONO --version
if (!(Get-ChildItem -LiteralPath $ClientData -Filter *.MPQ -File)) { throw 'No MPQs found in Data' }
.\tools\compile-data.ps1 -ClientData $ClientData -Godot $env:GODOT_MONO
```

3. Expect a Godot version containing **mono**, Microsoft.NETCore.App 9.x and a build receipt with **completed** set to **true**. The script builds the included compiler, tests the simulation, builds the game and generates the local world, packs and navigation mesh. The build can take several minutes. Wait for the navigation bake to finish.

```powershell
if (!(Get-Content .\_work\compile-receipt.json -Raw | ConvertFrom-Json).completed) { throw 'Build incomplete' }
.\play.cmd
```

Choose **Enter Blackrock Depths**. Move with WASD, jump with Space, use switches with E and change weapons with the wheel or number keys. Try all three mouse buttons. Esc pauses. See the [campaign guide](docs/CAMPAIGN.md) for weapons and progression. For later launches, double-click `play.cmd`. Setup remembers Godot in the ignored `_work/godot-path.txt`. Set `GODOT_MONO` to override it if you move Godot.

## Agent verification and recovery

[Standalone verification](docs/VERIFICATION.md#dec-092--standalone-archive-verification) covers the compiler, tests, first room and soundtrack.

For an unattended setup, assign the two path variables directly using the player's supplied locations. If either input is missing, report exactly what is missing. Never download client files, request credentials in chat or run the database exporter. Use the included snapshot. Read [AGENTS.md](AGENTS.md) before editing code.

Run this smoke test in the same PowerShell window in place of play.cmd. It opens the game, checks the opening room and exits.

```powershell
& $env:GODOT_MONO --path .\godot -- --chamber-qa --seed=7
if ($LASTEXITCODE -ne 0) { throw 'Opening room check failed' }
```

Look for **[chamber-qa] PASS** and a fresh `_work/chamber-qa/<run>/source-placement.json` with `pass: true`. Report the build receipt and test result. This fixture checks placement only.

- If restore fails, check NuGet connectivity, the .NET SDK and the presence of `vendor/SuperUI-ARPG/src` in this checkout. If Godot cannot load C#, check for the .NET edition and the adjacent GodotSharp directory.
- If assets are missing, verify the complete 1.12.1 Data folder. Rerun the same command after interruption. Add `-Force` after changing archives.
- If navigation fails, inspect `_work/navmesh-build.log` and `_work/navmesh-build.err`. Clear stale FPS_WORLD overrides when using the default output.
- Keep `_work` local and preserve `_work/profiles`. Before committing run `python tools/check-source.py --staged`.

See [build details](docs/BUILD.md), [verification notes](docs/VERIFICATION.md) and the [developer handoff](docs/HANDOFF.md).
