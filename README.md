# MSUI-DQ · Alliance campaign and Blackrock Depths

MSUI-DQ is a single-player first-person shooter. Start the five-chapter Alliance campaign in Northshire and fight your way to Stormwind, or take on all 29 encounters in Blackrock Depths in a single run. The weapon is your class.

> **Bring your own complete World of Warcraft 1.12.1 client files.** You need the original MPQ archives in the client's Data folder. This repository contains source and gameplay definitions. It includes no client, extracted assets or playable build.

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

3. Check for **mono** in the Godot version and Microsoft.NETCore.App 9.x in the runtime list. The script builds the compiler and client, runs the simulation tests and generates the local packs and maps. The first build can take several minutes. Wait for navigation to finish for Blackrock Depths and all five campaign chapters.

```powershell
if (!(Get-Content .\_work\compile-receipt.json -Raw | ConvertFrom-Json).completed) { throw 'Build incomplete' }
.\play.cmd
```

Choose **Begin: Alliance** for the campaign from Northshire to Stormwind, or **Blackrock Depths** for the dungeon alone. Move with WASD, jump with Space, use switches with E and change weapons with the wheel or number keys. Try all three mouse buttons. Esc pauses. See the [campaign guide](docs/CAMPAIGN.md) for weapons and progression. For later launches, double-click `play.cmd`. Setup remembers Godot in the ignored `_work/godot-path.txt`. Set `GODOT_MONO` to override it if you move Godot.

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
- For navigation errors, inspect `_work/navmesh-build.log` and `_work/navmesh-build.err` for Blackrock Depths or the corresponding `navmesh-<chapter>` files for the campaign. Clear stale FPS_WORLD overrides when using the default output.
- Keep `_work` local and preserve `_work/profiles`. Before committing run `python tools/check-source.py --staged`.

See [build details](docs/BUILD.md), [verification notes](docs/VERIFICATION.md) and the [developer handoff](docs/HANDOFF.md).

## License

MSUI-DQ source code is licensed under the [GNU General Public License v2.0](LICENSE). See the [third-party notices](vendor/SuperUI-ARPG/THIRD_PARTY_NOTICES.md) for the included compiler libraries. Players supply their own client files.
