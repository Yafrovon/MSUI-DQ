# MSUI-DQ

MSUI-DQ is a single-player first-person shooter for Windows. Fight through five Alliance chapters from Northshire to Stormwind or face all 29 encounters in Blackrock Depths in one run. Built with Godot and C#. Requires your own WoW 1.12.1 MPQ archives.

**The weapon is your class.** Switch between nine weapon slots, from a shotgun and a bow to elemental staves and a great axe. Each weapon has its own attacks. Boss victories can replace a weapon with a stronger one in the same slot.

- **Begin: Alliance** takes you through Northshire, Elwynn Forest, Westfall and the Deadmines before you defend Stormwind. Northshire opens with a shotgun and a bow. Follow the gold arrow through one objective at a time. The pace clock counts overtime without ending your run. Each chapter ends with a boss fight. The campaign saves between sessions. Choose **Continue** to pick up where you left off.
- **Blackrock Depths** starts in the Detention Block and ends at the Imperial Seat. Checkpoints last until you restart or close the game.

## Build and play on Windows

Use the original `Data` folder from your complete **World of Warcraft 1.12.1** installation. Setup reads the archives locally and writes the generated files under `_work/`. The repository includes the compiler and gameplay data. You can build and play without a server, database or other checkout.

Use Windows, PowerShell, the .NET 9 SDK and [Godot 4.6.3 .NET for Windows x86_64](https://godotengine.org/download/archive/4.6.3-stable/). Extract the entire Godot archive. Keep the console executable together with GodotSharp. Allow NuGet access for the first restore. Git is optional if you download the ZIP.

1. Clone this repository from a writable directory. You can also use GitHub’s **Code → Download ZIP**, extract it and open PowerShell in the directory containing `play.cmd`. Skip this step if you already have the source.

```powershell
git clone https://github.com/Yafrovon/MSUI-DQ.git
Set-Location MSUI-DQ
```

2. From the MSUI-DQ root, set the two paths when prompted. Paste full paths without surrounding quotes. Point to the directory containing the MPQs directly and to the Godot executable ending in `_console.exe`. Keep the client outside the repository.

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

For later launches, double-click `play.cmd`. Setup remembers Godot in the ignored `_work/godot-path.txt`. Set `GODOT_MONO` to override it if you move Godot.

## Controls

Move with **WASD**, jump with **Space**, use switches with **E** and select weapons with **1–9** or the mouse wheel. The three mouse buttons fire the attacks shown at the bottom of the screen. **Esc** pauses and **F9** restores the latest checkpoint. See the [campaign guide](docs/CAMPAIGN.md) for weapons, upgrades and routes.

## Soundtrack

The game includes **Frag Pulse**, **Cellblock Overdrive**, **Piston Choir** and **Crown of Cinders** in `data/audio`. Adjust **Action music** in Options. To add your own area, combat and boss playlists, put numbered MP3 or Ogg Vorbis files in `_work/music/` and restart. See [the ten slots and Suno prompts](docs/MUSIC.md). In-game client sounds come from your MPQs.

## Agent verification and recovery

[Standalone verification](docs/VERIFICATION.md) covers the compiler, tests, campaign maps, opening room and soundtrack.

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
