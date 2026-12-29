# SuperUI-ARPG compiler subset

MSUI-DQ includes the required C# sources from SuperUI-ARPG revision `62913628fd7d08ca18af6470d75dc4d9a40f1868` under [GNU GPL version 2](LICENSE). See the [upstream notices](THIRD_PARTY_NOTICES.md) for attribution and third-party terms. This directory is part of a normal clone or ZIP. It requires no submodule or private package feed.

## Scope and changes on 2026-12-26

- Arpg.Formats contains the format readers, mesh, collision and GLB code used by the BRD build. On 2026-12-28 `M2/M2LoginRig.cs` was added unchanged from the same revision for the title screen.
- Arpg.PackBuilder includes packaging and its validation dependencies, texture handling, character bindings, creature baking and spell visuals.
- The PackBuilder project builds as a library. AssetDefinitions retains only spell recipes. VanillaRegionPackCompiler retains only asset ID normalization. The public [FPS entry point](../../src/Fps.PackBuilder/Program.cs) calls the two compilers directly.
- The ARPG application, data, tools, CLI and compiled packs are excluded. Player files stay local.

## Added on 2026-12-28 for the campaign (DEC-106, DEC-109)

- `VanillaRegionPackCompiler` is back in full from the same revision, with the lighting, terrain and liquid sources it needs.
- **Local change, worth offering upstream:** it leaves out the coarse far-away groups of large buildings (more than 50 groups; flags 0x2080 or 0x10000), which were drawn over the real ones.
- **Local change, worth offering upstream:** a region centred exactly on a tile line can lose its first chunk to rounding and shift by 33 yards. The caller here asks for a hair less than the tile.
- **Local change:** `VanillaSpellVisualPackCompiler` also compiles effects that stand in the world, from `data/build/effects.json`.

For updates, review the selected files against the upstream revision, preserve notices and keep the three adaptations above. Follow the [build guide](../../docs/BUILD.md) in a fresh archive. Compare pack manifests against the previous build with the same MPQs and run chamber and music QA.
