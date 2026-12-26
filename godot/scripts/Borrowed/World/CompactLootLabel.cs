// Borrowed from SuperUI-ARPG: godot/scripts/World/CompactLootLabel.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using Godot;
namespace Arpg.Client.World;

/// <summary>A 26px visible plaque with an independent 44px pointer target.</summary>
public partial class CompactLootLabel : Button
{
    public string ItemName="";
    public Color Rarity=Colors.White;
    public bool Selected;
    public Rect2 VisiblePlaque => new(0,9,Size.X,26);
    public override void _Ready()
    {
        foreach(string state in new[]{"normal","hover","pressed","focus","disabled"})AddThemeStyleboxOverride(state,new StyleBoxEmpty());
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;
    }
    public void Refresh(string name,Color rarity,bool selected)
    {
        ItemName=name;Rarity=rarity;Selected=selected;TooltipText=name;
        var font=GetThemeFont("font");
        CustomMinimumSize=new Vector2(Math.Clamp(font.GetStringSize(name,fontSize:13).X+14,114,280),44);
        ResetSize();QueueRedraw();
    }
    public override void _Draw()
    {
        var rect=VisiblePlaque;
        DrawStyleBox(new StyleBoxFlat{BgColor=new Color(.018f,.022f,.028f,.86f),BorderColor=Selected||IsHovered()?Colors.White:new Color(Rarity,.65f),BorderWidthLeft=1,BorderWidthTop=1,BorderWidthRight=1,BorderWidthBottom=1,CornerRadiusTopLeft=2,CornerRadiusTopRight=2,CornerRadiusBottomLeft=2,CornerRadiusBottomRight=2},rect);
        var font=GetThemeFont("font");
        string displayed=ItemName;
        while(displayed.Length>1&&font.GetStringSize(displayed,fontSize:13).X>Size.X-14)displayed=displayed[..^2]+"…";
        DrawString(font,new Vector2(7,rect.Position.Y+(rect.Size.Y-font.GetHeight(13))*.5f+font.GetAscent(13)),displayed,HorizontalAlignment.Left,Size.X-14,13,Rarity);
    }
}
