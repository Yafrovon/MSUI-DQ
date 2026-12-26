using Arpg.Client.World;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-073 static artwork inspection only: no attacks, route, damage or play input.
    private async void StartBossArtQa()
    {
        foreach(var enemy in _enemies)enemy.ProcessMode=ProcessModeEnum.Disabled;
        _body!.InputEnabled=false;_body.ProcessMode=ProcessModeEnum.Disabled;
        Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
        Vector3 at=_body.GlobalPosition+forward*12;
        var query=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*8,at-Vector3.Up*15,RegionScene.WorldLayer|RegionScene.TerrainLayer);
        var floor=GetWorld3D().DirectSpaceState.IntersectRay(query);
        if(floor.Count>0)at=(Vector3)floor["position"];
        var model=_creatures!.Instantiate(5781);AddChild(model);model.GlobalPosition=at;model.Scale=Vector3.One*_creatures.Scale(5781);VanillaWorldMaterials.Apply(model);
        _body.GlobalPosition+=Vector3.Up*5;_body.AimAt(at+Vector3.Up);
        var attack=_encounters["roccor"].Pattern("charge-detonation")!.Attack.AfterDash!;
        var cast=new FpsBossComposition();AddChild(cast);cast.GlobalPosition=at;cast.Build(attack,"cast");
        string root=QaRoot("boss-art-qa");
        await ToSignal(GetTree().CreateTimer(.55),SceneTreeTimer.SignalName.Timeout);
        SaveScreenshot(Path.Combine(root,"roccor-blast-warning.png"));
        await ToSignal(GetTree().CreateTimer(.75),SceneTreeTimer.SignalName.Timeout);
        var impact=new FpsBossComposition();AddChild(impact);impact.GlobalPosition=at;impact.Build(attack,"impact");
        await ToSignal(GetTree().CreateTimer(.18),SceneTreeTimer.SignalName.Timeout);
        SaveScreenshot(Path.Combine(root,"roccor-blast-impact.png"));
        GD.Print($"[boss-art-qa] static source5781, radius{attack.Range}, actual tell{attack.TellSeconds}; no gameplay simulation/input. {root}");
        GetTree().Quit();
    }
}
