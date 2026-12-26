using Godot;
using System.Text.Json;
using Fps.Core.Weapons;
namespace Fps.Client;

public partial class FpsGame
{
    private async void StartFrameProfileQa()
    {
        string root=QaRoot("profile-qa");
        try
        {
            Fps.Client.Enemies.Enemy.ProfileTiming=true;
            _body!.Scripted=true;_rig!.Scripted=true;
            var viewports=new List<Rid>();
            void Visit(Node node){if(node is Viewport v){viewports.Add(v.GetViewportRid());RenderingServer.ViewportSetMeasureRenderTime(v.GetViewportRid(),true);}foreach(var child in node.GetChildren())Visit(child);}
            Visit(GetTree().Root);
            var records=new List<object>();
            foreach(string phase in new[]{"entrance-all","wand-fire","no-ai","no-npc-animation","no-npc-draw","no-pickups","no-doodads","no-world"})
            {
                if(phase=="wand-fire")_rig.ScriptedInput=new ArsenalInput(true,false,false);
                else _rig.ScriptedInput=ArsenalInput.None;
                if(phase=="no-ai")foreach(var e in _enemies)e.SetPhysicsProcess(false);
                if(phase=="no-npc-animation")foreach(var e in _enemies)e.ProcessMode=ProcessModeEnum.Disabled;
                if(phase=="no-npc-draw")foreach(var e in _enemies)e.Visible=false;
                if(phase=="no-pickups"){_pickupRoot!.ProcessMode=ProcessModeEnum.Disabled;_pickupRoot.Visible=false;}
                if(phase=="no-doodads")_region!.Doodads.Visible=false;
                if(phase=="no-world"){_region!.Visible=false;_liquids!.Visible=false;}
                Fps.Client.Enemies.Enemy.ProfileMilliseconds.Clear();
                var watch=System.Diagnostics.Stopwatch.StartNew();ulong previous=Time.GetTicksUsec();
                var frames=new List<double>();var gpu=new List<double>();var render=new List<double>();var physics=new List<double>();var process=new List<double>();var draws=new List<double>();
                while(watch.Elapsed.TotalSeconds<5)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    ulong now=Time.GetTicksUsec();double ms=(now-previous)/1000.0;previous=now;
                    if(watch.Elapsed.TotalSeconds<1)continue;
                    frames.Add(ms);gpu.Add(viewports.Sum(r=>RenderingServer.ViewportGetMeasuredRenderTimeGpu(r)));
                    render.Add(viewports.Sum(r=>RenderingServer.ViewportGetMeasuredRenderTimeCpu(r))+RenderingServer.GetFrameSetupTimeCpu());
                    physics.Add(Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess)*1000);process.Add(Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000);
                    draws.Add(RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame));
                }
                double P(List<double> v,double n)=>v.OrderBy(x=>x).ElementAt(Math.Min(v.Count-1,(int)(v.Count*n)));
                var result=new{enemyCpuMilliseconds=Fps.Client.Enemies.Enemy.ProfileMilliseconds.ToDictionary(x=>x.Key,x=>x.Value),phase,frames=frames.Count,medianMs=P(frames,.5),p99Ms=P(frames,.99),gpuMedianMs=P(gpu,.5),renderCpuMedianMs=P(render,.5),physicsMedianMs=P(physics,.5),processMedianMs=P(process,.5),drawCalls=P(draws,.5)};
                records.Add(result);GD.Print("[profile-qa] "+JsonSerializer.Serialize(result));
            }
            File.WriteAllText(Path.Combine(root,"frames.json"),JsonSerializer.Serialize(new{build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,resolution=GetViewport().GetVisibleRect().Size.ToString(),inputSource="diagnostic cumulative subsystem exclusions at entrance, 1s settle plus 4s samples each; ordinary scheduling, vsync off; no acceptance claim",records},new JsonSerializerOptions{WriteIndented=true}));
            GetTree().Quit();
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
