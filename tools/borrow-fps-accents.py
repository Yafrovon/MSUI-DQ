"""PIPE-02 / DEC-049: reuse only the requested ARPG orb and lightning accents."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
source=(root.parent/'SuperUI-ARPG/godot/scripts/World/AttackAccent.cs').read_text(encoding='utf-8-sig')
def part(start,end): return source[source.index(start):source.index(end)]
header=part('using Godot;','    public void Sweep')
orb=part('    private static Shader? _volumeShader;','    public void Lightning')
orb=orb.replace('_projectile=true;_start=start;_end=end;Position=start;', 'Position=start;')
orb=orb.replace('_duration=(float)(Math.Clamp(start.DistanceTo(end)/32,.18f,1)/Arpg.Core.SpellMotionSettings.ClampSpeed(speed));','_duration=float.PositiveInfinity; // follows the FPS projectile owner; collision retires it')
lightning=part('    public void Lightning','    public void Ward')
lightning=lightning.replace('_duration=.18f+rank*.045f;', '_duration=.12f;')
process=source[source.index('    public override void _Process'):]
impact='''    public void OrbImpact(float radius)
    {
        _duration=.5f; _arc=new Node3D(); AddChild(_arc);
        _arc.AddChild(Band(radius*.7f,.3f,Mathf.Tau,new Color(.88f,.93f,1f,.9f)));
        GlowMesh(new SphereMesh { Radius=radius*.3f,Height=radius*.6f,RadialSegments=20,Rings=10 },Vector3.Zero,Colors.White,_arc);
    }
'''
result='// Source: SuperUI-ARPG/godot/scripts/World/AttackAccent.cs; orb/chain subset adapted for FPS ownership (DEC-049, PIPE-02).\n'+header+orb+lightning+impact+process
result=result.replace('partial class AttackAccent','partial class FpsSpellAccent')
(root/'godot/scripts/Borrowed/World/FpsSpellAccent.cs').write_text(result,encoding='utf-8')
