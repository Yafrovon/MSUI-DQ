using Fps.Core.Episode;
using Fps.Core.Weapons;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    public void PrepareLegFixture(Room[] previous,Room start)
    {
        // QA only: explicit injected preceding completion, never included as a full-run receipt.
        foreach(var room in previous.Where(r=>r.Encounter is not null))
        {
            var boss=BossFor(room.Encounter);if(boss is not null && GodotObject.IsInstanceValid(boss))RemoveEnemy(boss);
            _arenas.RemoveAll(a=>a.room.Id==room.Id);
            _run!.CountKill("boss:"+room.Encounter);
            string? drop=_run.BossDefeated();if(drop is not null)_rig!.Arsenal.Give(drop);
            foreach(var door in _stage!.Doors.Values.Where(d=>previous.SelectMany(r=>r.Doors).Any(rule=>rule.Guid>0?rule.Guid==d.Guid:rule.Name==d.DisplayName))) {door.Locked=false;door.OpenDoor();}
        }
        _run!.GiveKey("prison-cell-key");
        _rig!.Arsenal.AddAmmo(AmmoKind.Shot,50);_rig.Arsenal.AddAmmo(AmmoKind.Arrows,100);_rig.Arsenal.AddAmmo(AmmoKind.Mana,75);
        var startAt=_stage!.WorldToRegion(start.Waypoint);
        _body!.Place(startAt+Vector3.Up*.2f,0);
        _stage.Populate(startAt, SpawnEnemyAt);
        SaveCheckpoint();
        GD.Print($"[route] ISOLATED LEG at {start.Id}; preceding boss completion and loadout injected, not a full episode");
    }
}
