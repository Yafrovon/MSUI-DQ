using Arpg.Client.World;
using Godot;
namespace Fps.Client;

public partial class FpsGame
{
    /// <summary>ENG-03/PRES-01: occlusion from the WMO's opaque render triangles.
    /// Cutouts, blended surfaces, doodads and moving doors never become solid occluders.</summary>
    private void BuildSourceOccluder(RegionScene region)
    {
        var vertices=new List<Vector3>();var indices=new List<int>();
        void Visit(Node node)
        {
            if(node.HasMeta("source_parent"))return;
            if(node is MeshInstance3D instance && instance.Mesh is {} mesh)
                for(int surface=0;surface<mesh.GetSurfaceCount();surface++)
                {
                    if(instance.GetActiveMaterial(surface) is not BaseMaterial3D {Transparency:BaseMaterial3D.TransparencyEnum.Disabled,BlendMode:BaseMaterial3D.BlendModeEnum.Mix})continue;
                    var arrays=mesh.SurfaceGetArrays(surface);var local=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();var faces=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    int offset=vertices.Count;vertices.AddRange(local.Select(v=>instance.GlobalTransform*v));
                    if(faces.Length>0)indices.AddRange(faces.Select(i=>i+offset));else indices.AddRange(Enumerable.Range(offset,local.Length));
                }
            foreach(var child in node.GetChildren())Visit(child);
        }
        Visit(region.Buildings);
        if(indices.Count==0){GD.PushError("No opaque source WMO triangles available for occlusion.");return;}
        var occluder=new ArrayOccluder3D();occluder.SetArrays(vertices.ToArray(),indices.ToArray());
        AddChild(new OccluderInstance3D{Name="SourceWmoOcclusion",Occluder=occluder});
        GetViewport().UseOcclusionCulling=true;
        GD.Print($"[occlusion] {indices.Count/3} opaque source WMO triangles; alpha surfaces excluded");
    }
}
