// Borrowed from SuperUI-ARPG: src/Arpg.Core/VanillaDayNight.cs (FPS-LAW PIPE-02).
using System.Numerics;
namespace Arpg.Core;
/// <summary>MSUIClient Parity112 sun law. The dnc.db intensity column travels with the light tables (ExteriorLightCatalog.DirectionalIntensity).</summary>
public static class VanillaDayNight
{
 public static Vector3 Direction(float hour){float t=((hour%24+24)%24)/6;float a=(int)t%2==0?2.2165682f:1.9198623f,b=(int)t%2==0?1.9198623f:2.2165682f;float phi=a+(b-a)*(t-MathF.Floor(t));const float theta=3.926991f;var wow=new Vector3(-MathF.Sin(phi)*MathF.Cos(theta),-MathF.Sin(phi)*MathF.Sin(theta),-MathF.Cos(phi));return Vector3.Normalize(new(-wow.Y,wow.Z,-wow.X));}
}
