using Arpg.Client.World;
using Arpg.Core;
using Fps.Client.Weapons;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-074: frozen artwork fixture, no combat, route or player input injection.
    private async void StartSpellArtQa()
    {
        foreach(var enemy in _enemies)enemy.ProcessMode=ProcessModeEnum.Disabled;
        _body!.InputEnabled=false;_body.ProcessMode=ProcessModeEnum.Disabled;
        Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
        Vector3 right=_body.Camera.GlobalBasis.X;
        Vector3 at=_body.GlobalPosition+forward*8;
        var query=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*8,at-Vector3.Up*15,RegionScene.WorldLayer|RegionScene.TerrainLayer);
        var floor=GetWorld3D().DirectSpaceState.IntersectRay(query);
        if(floor.Count>0)at=(Vector3)floor["position"];
        _body.GlobalPosition+=Vector3.Up*2;_body.AimAt(at+Vector3.Up);
        int additive=0,alpha=0;
        foreach(int kit in new[]{14032,14030})
        {
            var holder=new Node3D();AddChild(holder);holder.GlobalPosition=at+right*(kit==14032?-1.5f:1.5f)+Vector3.Up*1.6f;
            holder.LookAt(holder.GlobalPosition-right+forward*.3f);
            var source=_spellVisuals!.Instantiate(new SpellPresentationVariant{SourceSpellId=kit},"travel",playSound:false);
            if(source is not null)
            {
                WeaponRig.OrientMissile(source);holder.AddChild(source);
                foreach(var mesh in PackGltf.FindNodes<MeshInstance3D>(source))
                    for(int i=0;i<(mesh.Mesh?.GetSurfaceCount()??0);i++)
                        if(mesh.GetActiveMaterial(i) is ShaderMaterial m)
                        {string code=m.Shader.Code;if(code.Contains("blend_add"))additive++;if(code.Contains("ALPHA="))alpha++;GD.Print($"[spell-art-qa] kit{kit} surface{i}: {code.Split('\n')[0]}");}
            }
            if(kit==14032){var accent=new FpsSpellAccent();holder.AddChild(accent);accent.Bolt(new Color("#969dff"));}
        }
        var front=new FpsSpellAccent();AddChild(front);front.GlobalPosition=at+Vector3.Up*.16f;
        front.GroundFront(360,new Color("#969dff"));front.Scale=new Vector3(3,1,3);
        string root=QaRoot("spell-art-qa");
        await ToSignal(GetTree().CreateTimer(.35),SceneTreeTimer.SignalName.Timeout);
        SaveScreenshot(Path.Combine(root,"caster-net-ground-wave.png"));
        GD.Print($"[spell-art-qa] static source14032 layered bolt + source14030 net + shared ground front; source additive surfaces={additive}, alpha surfaces={alpha}; no gameplay simulation/input. {root}");
        GetTree().Quit();
    }
}
