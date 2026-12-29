using System.Text.Json.Nodes;
using Arpg.Client.World;
using Godot;

namespace Fps.Client.Hud;

/// <summary>
/// The fps-ui pack (FPS-LAW HUD-03, P4): FrameXML textures by role, the client's fonts, item and
/// spell icons. Everything the HUD draws comes through here; nothing is drawn from outside the MPQs.
/// </summary>
public sealed class UiArt
{
    private readonly RegionPack _pack;
    public RegionPack Pack => _pack;
    private readonly JsonObject _index;
    private readonly Dictionary<string, Texture2D> _textures = new();
    private readonly Dictionary<string, FontFile> _fonts = new();

    private UiArt(RegionPack pack)
    {
        _pack = pack;
        _index = pack.ReadJson("data/vanilla/ui");
    }

    public static UiArt? Open(string packRoot, out string? error)
    {
        RegionPack? pack = RegionPack.Open(packRoot, out error, verifyHashes: false);
        return pack is null ? null : new UiArt(pack);
    }

    public Texture2D? Texture(string role)
    {
        string id = $"textures/vanilla/ui/{role}";
        return Load(id);
    }

    public Texture2D? ItemIcon(int entry) => Load($"textures/vanilla/icons/item/{entry}");
    public Texture2D? SpellIcon(int spellId) => Load($"textures/vanilla/icons/spell/{spellId}");
    private readonly Dictionary<string,Texture2D> _portraits=new();
    public Texture2D? RacePortrait(string key)
    {
        if(_portraits.TryGetValue(key,out var known))return known;
        Texture2D? atlas=Texture("race-portraits");if(atlas is null)return null;
        string[] order={"human","dwarf","gnome","nightelf","tauren","scourge","troll","orc"};
        string[] parts=key.Split('-');int index=Math.Max(0,Array.IndexOf(order,parts[0]));
        int y=index/4+(parts.Length>1&&parts[1]=="female"?2:0);
        // Own 0..1 UVs: a circular portrait shader must not mask the whole race atlas.
        using var sheet=atlas.GetImage();using var face=sheet.GetRegion(new Rect2I(index%4*64,y*64,64,64));
        var result=ImageTexture.CreateFromImage(face);_portraits[key]=result;return result;
    }
    // The second source strip is blank stone. The first contains painted action slots;
    // stretching those under differently-sized buttons creates doubled, misaligned borders.
    public Texture2D? BarPlate()=>Texture("action-bar") is {} atlas?new AtlasTexture{Atlas=atlas,Region=new Rect2(32,76,192,52),FilterClip=true}:null;
    // DEC-060: only the inner grey stone, excluding the upper trim and curved left edge.
    public Texture2D? ArsenalBackdrop()=>Texture("action-bar") is {} atlas?new AtlasTexture{Atlas=atlas,Region=new Rect2(40,94,192,30),FilterClip=true}:null;

    public string ItemName(int entry) => _index["itemIcons"]?[entry.ToString()]?["name"]?.GetValue<string>() ?? entry.ToString();

    public FontFile? Font(string name)
    {
        if (_fonts.TryGetValue(name, out var font)) return font;
        string id = $"fonts/vanilla/ui/{name}";
        if (!_pack.Has(id)) return null;
        font = new FontFile { Data = _pack.ReadBytes(id) };
        _fonts[name] = font;
        return font;
    }

    /// <summary>The quickslot's 40×40 face inside its 64×64 sheet (UI-Quickslot2), as the ARPG crops it.</summary>
    public Texture2D? ActionSlotFace()
    {
        Texture2D? sheet = Texture("action-slot");
        return sheet is null ? null : new AtlasTexture { Atlas = sheet, Region = new Rect2(12, 12, 40, 40), FilterClip = true };
    }

    private Texture2D? Load(string id)
    {
        if (_textures.TryGetValue(id, out var t)) return t;
        if (!_pack.Has(id)) return null;
        t = _pack.LoadTexture(id, mipmaps: false);
        _textures[id] = t;
        return t;
    }
}
