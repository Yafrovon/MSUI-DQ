# MSUI-DQ · Blackrock Depths

My MangosSuperUI Quake/Doom project turns the full Blackrock Depths map into a single-player FPS. Start in the Detention Block, fight through 29 encounters and reach the Imperial Seat. The weapon is your class.

> **Bring your own complete World of Warcraft 1.12.1 client files.** You need the original MPQ archives in the client's Data folder. This repository contains source and gameplay definitions. It includes no client, extracted assets or playable build.
>
> **A private dependency is required.** You also need read access to [Yafrovon/SuperUI-ARPG](https://github.com/Yafrovon/SuperUI-ARPG) for its asset readers and pack compiler. A GitHub 404 can mean you lack access. Without that source you cannot build this version, even with the MPQs.

## Soundtrack

The clone includes **Frag Pulse**, **Cellblock Overdrive**, **Piston Choir** and **Crown of Cinders**. The game loads them from `data/audio`. Adjust Action music in Options. In-game client sounds still require your own MPQs.

## Quickstart for players and AI agents

Use Windows, Git, PowerShell, the .NET 9 SDK and [Godot 4.6.3 .NET for Windows x86_64](https://godotengine.org/download/archive/4.6.3-stable/). Extract the entire Godot archive. Keep the console executable together with GodotSharp. Allow NuGet access for the first restore.

1. From a writable parent directory, clone the two repositories side by side. Skip clones you already have. Keep the sibling named exactly **SuperUI-ARPG**. For a fresh clone the tested dependency revision is shown below. Leave existing working copies and their branches intact.

```powershell
git clone https://github.com/Yafrovon/MSUI-DQ.git
git clone https://github.com/Yafrovon/SuperUI-ARPG.git
git -C SuperUI-ARPG checkout --detach 62913628fd7d08ca18af6470d75dc4d9a40f1868
Set-Location MSUI-DQ
```

2. From the MSUI-DQ root, set the two paths when prompted. Paste full paths without surrounding quotes. Point to the directory containing the MPQs directly and to the Godot executable ending in _console.exe. Keep the client outside both repos.

```powershell
$ClientData = Read-Host '1.12.1 Data directory'
$env:GODOT_MONO = Read-Host 'Godot 4.6.3 .NET console executable'
dotnet --list-sdks
dotnet --list-runtimes
& $env:GODOT_MONO --version
if (!(Test-Path ../SuperUI-ARPG/src/Arpg.PackBuilder/Arpg.PackBuilder.csproj)) { throw 'Missing private sibling source' }
if (!(Get-ChildItem -LiteralPath $ClientData -Filter *.MPQ -File)) { throw 'No MPQs found in Data' }
.\tools\compile-data.ps1 -ClientData $ClientData -Godot $env:GODOT_MONO
```

3. Expect a Godot version containing **mono**, Microsoft.NETCore.App 9.x and a build receipt with **completed** set to **true**. The script builds both compilers, tests the simulation, builds the game and generates the local world, packs and navigation mesh. No separate ARPG data build, database, SSH, server or music download is needed.

```powershell
if (!(Get-Content .\_work\compile-receipt.json -Raw | ConvertFrom-Json).completed) { throw 'Build incomplete' }
.\play.cmd
```

Choose **Enter Blackrock Depths**. Move with WASD, jump with Space, use switches with E and change weapons with the wheel or number keys. Try all three mouse buttons. Esc pauses. See the [campaign guide](docs/CAMPAIGN.md) for weapons and progression. On later launches set GODOT_MONO again if you opened a new shell, then run play.cmd.

## Agent verification and recovery

For an unattended setup, assign the two path variables directly using the player's supplied locations. If either input or access is missing, report exactly what is missing. Never download client files, request credentials in chat or run the database exporter. Use the included snapshot. Read [AGENTS.md](AGENTS.md) before editing code.

Run this smoke test in place of play.cmd. It opens the game, checks the opening room and exits.

```powershell
& $env:GODOT_MONO --path .\godot -- --chamber-qa --seed=7
if ($LASTEXITCODE -ne 0) { throw 'Opening room check failed' }
```

Look for **[chamber-qa] PASS** and a fresh `_work/chamber-qa/<run>/source-placement.json` with `pass: true`. Report the build receipt and test result. This fixture checks placement only.

- If restore fails, check NuGet connectivity, the .NET SDK and the sibling path. If Godot cannot load C#, check for the .NET edition and the adjacent GodotSharp directory.
- If assets are missing, verify the complete 1.12.1 Data folder. Rerun the same command after interruption. Add `-Force` after changing archives.
- If navigation fails, inspect `_work/navmesh-build.log` and `_work/navmesh-build.err`. Clear stale FPS_WORLD overrides when using the default output.
- Keep `_work` local and preserve `_work/profiles`. Before committing run `python tools/check-source.py --staged`.

See [build details](docs/BUILD.md), [verification notes](docs/VERIFICATION.md) and the [developer handoff](docs/HANDOFF.md).
