using System.Numerics;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Packaging;
using SkiaSharp;
namespace Fps.PackBuilder;

/// <summary>PIPE-03/PRES-01: global-WMO adaptation of ARPG tools/MenuAssets/LiquidArtwork.cs.
/// Uses the shared MLIQ reader; includes only source-visible tiles. Coordinates converted once at bake.</summary>
public static class MliqBake
{
    public static int Add(WmoModel wmo, Matrix4x4 placement, Vector3 origin, Func<string, byte[]?> read,
        string temporaryRoot, List<RecipeAsset> assets)
    {
        var surfaces = new JsonArray();
        var kinds = new HashSet<int>();
        int quads = 0;
        var transform = WorldPlacement.WmoBasis * placement;
        foreach (var group in wmo.Groups)
        {
            if (group?.Liquid is not { } liquid) continue;
            for (int y = 0; y < liquid.YTiles; y++) for (int x = 0; x < liquid.XTiles; x++)
            {
                if (liquid.IsHidden(x,y)) continue;
                int kind = liquid.BasicType(x,y);
                kinds.Add(kind);
                int[] xs = [x,x+1,x+1,x], ys = [y,y,y+1,y+1];
                var vertices = new JsonArray();
                for (int i=0; i<4; i++)
                {
                    var p = Vector3.Transform(new(liquid.CornerX+xs[i]*WmoLiquid.TileUnit, liquid.CornerY+ys[i]*WmoLiquid.TileUnit, liquid.HeightAt(xs[i],ys[i])), transform)-origin;
                    vertices.Add(p.X); vertices.Add(p.Y); vertices.Add(p.Z);
                }
                surfaces.Add(new JsonObject { ["kind"]=kind, ["vertices"]=vertices }); quads++;
            }
        }
        string[] patterns = [@"XTextures\river\lake_a.{0}.blp",@"XTextures\ocean\ocean_h.{0}.blp",@"XTextures\lava\lava.{0}.blp",@"XTextures\slime\slime.{0}.blp"];
        var textures = new JsonArray();
        foreach (int kind in kinds.Order())
        {
            using var atlas = new SKBitmap(768,640);
            using var canvas = new SKCanvas(atlas);
            canvas.Clear(SKColors.Transparent);
            int frames=0;
            for(int frame=1;frame<=30;frame++)
            {
                byte[]? bytes=read(string.Format(patterns[kind],frame));
                if(bytes is null) break;
                byte[] png=TextureDecoding.TryDecodePng(bytes) ?? throw new InvalidDataException("Invalid MLIQ animation");
                using var bitmap=SKBitmap.Decode(png);
                canvas.DrawBitmap(bitmap,new SKRect(frames%6*128,frames/6*128,(frames%6+1)*128,(frames/6+1)*128)); frames++;
            }
            if(frames==0) throw new InvalidDataException("Missing liquid sequence "+patterns[kind]);
            string file=$"liquid-{kind}.png", id=$"textures/vanilla/liquids/{kind}";
            using var encoded=atlas.Encode(SKEncodedImageFormat.Png,100);
            File.WriteAllBytes(Path.Combine(temporaryRoot,file),encoded.ToArray());
            assets.Add(new RecipeAsset {Id=id,Kind="texture",Source=file,MediaType=MediaTypes.Png});
            textures.Add(new JsonObject { ["kind"]=kind,["frames"]=frames,["asset"]=id });
        }
        var index=new JsonObject { ["schemaVersion"]=1,["quads"]=quads,["surfaces"]=surfaces,["textures"]=textures,["source"]="MLIQ visible tiles; BasicType 2 = lava" };
        File.WriteAllText(Path.Combine(temporaryRoot,"liquids.json"),index.ToJsonString());
        assets.Add(new RecipeAsset {Id="data/vanilla/liquids",Kind="data",Source="liquids.json",MediaType="application/json"});
        return quads;
    }
}
