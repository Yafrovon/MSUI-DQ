# SuperUI-ARPG compiler subset

MSUI-DQ includes the required C# sources from SuperUI-ARPG revision `62913628fd7d08ca18af6470d75dc4d9a40f1868` under [GNU GPL version 2](LICENSE). See the [upstream notices](THIRD_PARTY_NOTICES.md) for attribution and third-party terms. This directory is part of a normal clone or ZIP. It requires no submodule or private package feed.

## Scope and changes on 2026-12-26

- Arpg.Formats contains the format readers, mesh, collision and GLB code used by the BRD build.
- Arpg.PackBuilder includes packaging and its validation dependencies, texture handling, character bindings, creature baking and spell visuals.
- The PackBuilder project builds as a library. AssetDefinitions retains only spell recipes. VanillaRegionPackCompiler retains only asset ID normalization. The public [FPS entry point](../../src/Fps.PackBuilder/Program.cs) calls the two compilers directly.
- The ARPG application, data, tools, CLI and compiled packs are excluded. Player files stay local.

For updates, review the selected files against the upstream revision, preserve notices and keep the three adaptations above. Follow the [build guide](../../docs/BUILD.md) in a fresh archive. Compare pack manifests against the previous build with the same MPQs and run chamber and music QA.
