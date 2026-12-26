using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Fps.Client;

public partial class FpsGame
{
    // DEC-061: inspect the normal staged source group before AI changes its positions.
    private async void StartChamberQa()
    {
        string root=QaRoot("chamber-qa");
        try
        {
            foreach(var enemy in _enemies)enemy.ProcessMode=ProcessModeEnum.Disabled;
            _body!.Scripted=true;_rig!.Scripted=true;
            _body.ProcessMode=ProcessModeEnum.Disabled;
            var source=JsonNode.Parse(File.ReadAllText(Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","data","vmangos","brd","spawns.json")))!.AsArray();
            var records=new List<object>();bool pass=true;
            foreach(int guid in new[]{47250,47251,47252,47253,47254})
            {
                var spawn=source.First(n=>n!["guid"]!.GetValue<int>()==guid)!.AsObject();
                var expected=_stage!.Position(spawn)+Vector3.Up*.2f;
                var enemy=_enemies.FirstOrDefault(e=>e.Row.Entry==spawn["entry"]!.GetValue<int>()&&e.SpawnPoint.DistanceTo(expected)<.01f);
                bool matches=enemy is not null&&enemy.DisplayId==spawn["model"]!.GetValue<int>()&&Math.Abs(enemy.SpawnYaw-_stage.Yaw(spawn))<.001f;
                pass&=matches;
                records.Add(new{guid,entry=spawn["entry"]!.GetValue<int>(),matches,expectedFeet=expected.ToString(),actualFeet=enemy?.GlobalPosition.ToString(),display=enemy?.DisplayId,facing=enemy?.SpawnYaw,equipment=enemy?.EquipmentCount});
            }
            int doors=DoorsFor("gerstahn").Count();pass&=doors==0;
            async Task Capture(string name,float[] at,float[] look)
            {
                _body.Place(_stage!.WorldToRegion(at),0);_body.AimAt(_stage.WorldToRegion(look));
                for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(root,name+".png"));
            }
            await Capture("source-chamber",new[]{321f,-154f,-70.1f},new[]{311f,-154f,-68.8f});
            await Capture("open-approach",new[]{325f,-135f,-68.8f},new[]{309f,-151f,-69f});
            File.WriteAllText(Path.Combine(root,"source-placement.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,inputSource="normal episode staging, frozen before AI; injected inspection camera; feet include 0.2 yd collision-settle allowance",gerstahnDoors=doors,spawns=records},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[chamber-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
