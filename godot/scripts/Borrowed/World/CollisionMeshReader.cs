// Borrowed from SuperUI-ARPG: godot/scripts/World/CollisionMeshReader.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using System.Buffers.Binary;
using System.Text.Json.Nodes;
using Godot;
namespace Arpg.Client.World;
/// <summary>Reads baked collision GLBs as CPU triangles, without allocating invisible render meshes or textures.</summary>
public static class CollisionMeshReader
{
    public static Vector3[] Read(string path)
    {
        byte[] file=File.ReadAllBytes(path);
        if(file.Length<20||BinaryPrimitives.ReadUInt32LittleEndian(file)!=0x46546c67||BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4))!=2)throw new InvalidDataException("Invalid collision GLB.");
        JsonObject? json=null;byte[]? bin=null;
        for(int at=12;at+8<=file.Length;){int length=BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));uint type=BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at+4));at+=8;if(length<0||length>file.Length-at)throw new InvalidDataException("Truncated collision GLB.");if(type==0x4e4f534a)json=JsonNode.Parse(file.AsSpan(at,length))!.AsObject();if(type==0x004e4942)bin=file.AsSpan(at,length).ToArray();at+=length;}
        if(json is null||bin is null)throw new InvalidDataException("Collision GLB lacks JSON or binary data.");
        var accessors=json["accessors"]!.AsArray();var views=json["bufferViews"]!.AsArray();var nodes=json["nodes"]!.AsArray();var meshes=json["meshes"]!.AsArray();var faces=new List<Vector3>();
        (int Offset,int Stride,int Count,int Component) Access(int index,int components)
        {
            var a=accessors[index]!;var v=views[a["bufferView"]!.GetValue<int>()]!;int component=a["componentType"]!.GetValue<int>();int size=component is 5121?1:component is 5123?2:4;
            int stride=v["byteStride"]?.GetValue<int>()??size*components,count=a["count"]!.GetValue<int>(),offset=(v["byteOffset"]?.GetValue<int>()??0)+(a["byteOffset"]?.GetValue<int>()??0);
            if(stride<size*components||count<0||offset<0||(long)offset+Math.Max(0,count-1)*(long)stride+size*components>bin.Length)throw new InvalidDataException("Collision accessor outside buffer.");
            return(offset,stride,count,component);
        }
        var visiting=new HashSet<int>();
        void Visit(int index,Transform3D parent)
        {
            if(!visiting.Add(index))throw new InvalidDataException("Collision node cycle.");var n=nodes[index]!;Transform3D local=Transform3D.Identity;
            float F(JsonNode? x)=>x?.GetValue<float>()??0;
            Vector3 V(JsonNode? x,Vector3 fallback)=>x is JsonArray a?new(F(a[0]),F(a[1]),F(a[2])):fallback;
            if(n["matrix"] is JsonArray m)local=new Transform3D(new Basis(new Vector3(F(m[0]),F(m[1]),F(m[2])),new Vector3(F(m[4]),F(m[5]),F(m[6])),new Vector3(F(m[8]),F(m[9]),F(m[10]))),new Vector3(F(m[12]),F(m[13]),F(m[14])));
            else{var r=n["rotation"] as JsonArray;var q=r is null?Quaternion.Identity:new Quaternion(F(r[0]),F(r[1]),F(r[2]),F(r[3]));local=new Transform3D(new Basis(q).Scaled(V(n["scale"],Vector3.One)),V(n["translation"],Vector3.Zero));}
            var transform=parent*local;
            if(n["mesh"] is {} meshIndex)foreach(var primitive in meshes[meshIndex.GetValue<int>()]!["primitives"]!.AsArray()){
                if((primitive!["mode"]?.GetValue<int>()??4)!=4)throw new InvalidDataException("Collision primitive is not triangles.");
                var pos=Access(primitive["attributes"]!["POSITION"]!.GetValue<int>(),3);if(pos.Component!=5126)throw new InvalidDataException("Collision positions must be float32.");
                var indices=primitive["indices"] is {} idx?Access(idx.GetValue<int>(),1):default;int count=primitive["indices"] is null?pos.Count:indices.Count;if(count%3!=0)throw new InvalidDataException("Incomplete collision triangle.");
                for(int i=0;i<count;i++){
                    int vertex=i;if(primitive["indices"] is not null){int at=indices.Offset+i*indices.Stride;vertex=indices.Component switch{5121=>bin[at],5123=>BinaryPrimitives.ReadUInt16LittleEndian(bin.AsSpan(at)),5125=>checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bin.AsSpan(at))),_=>throw new InvalidDataException("Unsupported collision index.")};}
                    if(vertex<0||vertex>=pos.Count)throw new InvalidDataException("Collision index outside positions.");int p=pos.Offset+vertex*pos.Stride;faces.Add(transform*new Vector3(BitConverter.ToSingle(bin,p),BitConverter.ToSingle(bin,p+4),BitConverter.ToSingle(bin,p+8)));
                }
            }
            foreach(var child in n["children"]?.AsArray()??new JsonArray())Visit(child!.GetValue<int>(),transform);visiting.Remove(index);
        }
        foreach(var node in json["scenes"]![json["scene"]?.GetValue<int>()??0]!["nodes"]!.AsArray())Visit(node!.GetValue<int>(),Transform3D.Identity);
        // glTF triangles are counterclockwise; Godot collision faces use clockwise winding.
        for(int i=0;i<faces.Count;i+=3)(faces[i+1],faces[i+2])=(faces[i+2],faces[i+1]);
        return faces.ToArray();
    }
}
