using Arpg.Core;
using Fps.Client.Enemies;
using Fps.Client.Weapons;
using Fps.Core.Player;
using Fps.Core.Enemies;
using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    // ENG-03: Ring-size workload and at least sixty real colliding, rendered enemy projectiles.
    // Fixture-only durable actors keep the workload present for the entire sample.
    private async void StartPerformanceQa()
    {
        string root=QaRoot("performance-qa");
        try
        {
            foreach(var enemy in _enemies.ToArray())RemoveEnemy(enemy);
            _body!.Scripted=true;_rig!.Scripted=true;_body.ProcessMode=ProcessModeEnum.Disabled;
            var center=_coords!.FromWorld(596.3f,-188.7f,-54.1f);
            _body.Place(center+new Vector3(0,.2f,21),0);_body.AimAt(center+Vector3.Up*1.5f);
            var actors=new List<Enemy>();
            var entries=_encounters["ring-of-law"].SummonEntries;
            for(int i=0;i<8;i++)
            {
                var row=_roster!.ByEntry(entries[i%entries.Length])!;
                float angle=i*Mathf.Tau/8;
                actors.Add(SpawnEnemy(row with{Health=100000,SpeedFactor=.01f},center+new Vector3(Mathf.Sin(angle)*8,.2f,Mathf.Cos(angle)*8),9000+i));
            }
            // Champion health is fixture-only; normal encounter tables are untouched.
            var champion=_encounters["ring-of-law"].Champions[0];
            actors.Add(SpawnEnemy(new EnemyRow{Id="performance-champion",Name=champion.Name,Entry=champion.PrimaryEntry,DisplayIds=champion.DisplayIds,Archetype=EnemyArchetype.Boss,Health=100000,SpeedFactor=.01f,DetectionRange=35,Attack=champion.Melee},center+Vector3.Up*.2f,9010));
            var attack=new EnemyAttack{Archetype="Bolt",SpellId=14033,Damage=1,ProjectileSpeed=12,Range=40,TellSeconds=.8f};
            var recipe=new SpellPresentationVariant{SourceSpellId=attack.SpellId};
            _spellVisuals?.PrepareAssets(recipe,"travel");_spellVisuals?.PrepareAssets(recipe,"impact");
            var watch=System.Diagnostics.Stopwatch.StartNew();var samples=new List<double>();int serial=0,minProjectiles=int.MaxValue;ulong previous=Time.GetTicksUsec();
            // DEC-102. --spells keeps six boss windups of solid shapes in the air and fires a gun's rune circle twice a second.
            bool spells=OS.GetCmdlineUserArgs().Contains("--spells");var forms=new[]{Fps.Core.Enemies.SpellForm.Orrery,Fps.Core.Enemies.SpellForm.Fangs,Fps.Core.Enemies.SpellForm.Solar,Fps.Core.Enemies.SpellForm.Kiln,Fps.Core.Enemies.SpellForm.Shackles,Fps.Core.Enemies.SpellForm.Glacier};
            double nextCast=0,nextShot=0;int casts=0;
            while(watch.Elapsed.TotalSeconds<35)
            {
                if(spells&&watch.Elapsed.TotalSeconds>nextCast)
                {
                    nextCast+=.25;var actor=actors[casts%actors.Count];
                    Conjuration.Cast(actor,attack with{Signature=forms[casts++%forms.Length],TellSeconds=1.5f,AccentColor="#ff8a3a"},actor.GlobalPosition,Vector3.Back,1.8f,true);
                }
                if(spells&&watch.Elapsed.TotalSeconds>nextShot){nextShot+=.5;var eye=_body.Camera;MagicBullet.Muzzle(_fxRoot!,Fps.Core.Weapons.ShotLook.Starforge,new Color("ff7a1a"),eye.GlobalPosition-eye.GlobalBasis.Z*.6f,-eye.GlobalBasis.Z);}
                _vitals.ResetToCheckpoint(200,200,ArmorTier.Heavy);
                int live=_fxRoot!.GetChildren().OfType<EnemyProjectile>().Count(p=>!p.IsQueuedForDeletion());
                for(int i=live;i<64;i++)
                {
                    int n=serial++;float lane=(n%10-4.5f)*1.6f;
                    var start=center+new Vector3(n%2==0?-10:10,2+(n%3)*.7f,lane);
                    var velocity=new Vector3((n%2==0?1:-1)*(8+n%9),0,0);
                    var projectile=new EnemyProjectile(actors[n%actors.Count],attack,start,velocity);_fxRoot.AddChild(projectile);
                    if(_spellVisuals?.Instantiate(recipe,"travel",playSound:false) is {} visual){projectile.AddChild(visual);WeaponRig.OrientMissile(visual);}
                }
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                ulong now=Time.GetTicksUsec();double ms=(now-previous)/1000.0;previous=now;
                if(watch.Elapsed.TotalSeconds>5){samples.Add(ms);minProjectiles=Math.Min(minProjectiles,_fxRoot.GetChildren().OfType<EnemyProjectile>().Count(p=>!p.IsQueuedForDeletion()));}
                if(watch.Elapsed.TotalSeconds>3&&watch.Elapsed.TotalSeconds<5&&!File.Exists(Path.Combine(root,"ring-workload.png")))GetViewport().GetTexture().GetImage().SavePng(Path.Combine(root,"ring-workload.png"));
            }
            var sorted=samples.OrderBy(x=>x).ToArray();double Percent(double p)=>sorted[Math.Min(sorted.Length-1,(int)(sorted.Length*p))];
            bool pass=GetViewport().GetVisibleRect().Size.Y>=1440&&minProjectiles>=60&&Percent(.99)<=8;
            File.WriteAllText(Path.Combine(root,"frames.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,inputSource="injected Ring stress workload; eight source wave types plus one champion, fixture durability; 64 replenished colliding source-kit projectiles; 5s warmup then 30s sample; ordinary process scheduling",resolution=GetViewport().GetVisibleRect().Size.ToString(),actors=actors.Count,projectileTarget=64,minProjectilesObservedAfterFrame=minProjectiles,frames=sorted.Length,medianMs=Percent(.5),p95Ms=Percent(.95),p99Ms=Percent(.99),hitchesOver16=samples.Count(x=>x>16),maximumMs=sorted[^1],renderer=RenderingServer.GetCurrentRenderingMethod()},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[performance-qa] {(pass?"PASS":"FAIL")} p99={Percent(.99):F2} ms {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
