// Borrowed from SuperUI-ARPG: godot/scripts/World/PackGltfCache.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using Godot;
namespace Arpg.Client.World;
public static class PackGltfCache
{
    private sealed record Cached(Node3D Root,long Bytes);
    private static readonly object Gate=new();
    private static readonly Dictionary<string,Cached> Scenes=new();
    private static readonly Queue<string> Order=new();
    private static long _bytes;
    public static long Hits {get;private set;}
    public static Node3D Load(string path,string directory,Func<Node3D> import)
    {
        var file=new FileInfo(path);string key=path+":"+file.Length+":"+file.LastWriteTimeUtc.Ticks;
        lock(Gate)if(Scenes.TryGetValue(key,out var found)){Hits++;return (Node3D)found.Root.Duplicate();}
        var source=import();
        // Huge terrain is unique per tile and should not crowd out shared props and characters.
        if(file.Length>(OS.HasFeature("android")?8:64)*1024*1024)return source;
        lock(Gate){
            if(Scenes.TryGetValue(key,out var raced)){source.Free();return (Node3D)raced.Root.Duplicate();}
            Scenes[key]=new(source,file.Length);Order.Enqueue(key);_bytes+=file.Length;
            while((Order.Count>96||_bytes>(OS.HasFeature("android")?64L:192L)*1024*1024)&&Order.Count>1){var old=Order.Dequeue();var value=Scenes[old];Scenes.Remove(old);_bytes-=value.Bytes;value.Root.Free();}
            return (Node3D)source.Duplicate();
        }
    }
    public static void Clear(){lock(Gate){foreach(var value in Scenes.Values)value.Root.Free();Scenes.Clear();Order.Clear();_bytes=0;}}
}
