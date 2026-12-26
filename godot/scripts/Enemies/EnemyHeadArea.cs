using Fps.Client.Weapons;
using Godot;
namespace Fps.Client.Enemies;

/// <summary>DEC-077: animated query-only head coverage, independent of the locomotion capsule.</summary>
public partial class EnemyHeadArea : Area3D, IHittable
{
    public const uint HeadLayer=1u<<6;
    private readonly Enemy _enemy;
    public Enemy Target=>_enemy;
    public EnemyHeadArea(Enemy enemy,float radius)
    {
        _enemy=enemy;Name="HeadHitRegion";CollisionLayer=HeadLayer;CollisionMask=0;Monitoring=false;Monitorable=false;
        AddChild(new CollisionShape3D{Shape=new SphereShape3D{Radius=radius}});
    }
    public void Hit(in HitInfo hit)=>_enemy.Hit(hit with {HeadContact=true});
}
