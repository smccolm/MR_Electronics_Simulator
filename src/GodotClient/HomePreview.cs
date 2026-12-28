using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

internal sealed partial class HomeScreen
{
    private sealed class Tile
    {
        internal string? Title;
        internal string Info="Reading project…", Modified="";
        internal ImageTexture? Image;
        internal bool Done;
    }
    private readonly Dictionary<string,Tile> tiles=new(HomeProfile.Paths);
    private readonly Queue<string> waiting=new();
    private string current="";
    private Task<(Circuit? Board,string? Title,string Modified)>? loading;
    private SubViewport? render;
    private int delay;

    private Tile Preview(string path)
    {
        if(!tiles.TryGetValue(path,out var tile))
        {
            tiles.Add(path,tile=new Tile());
            waiting.Enqueue(path);
        }
        return tile;
    }

    // Read a snapshot without acquiring the project's write lease or opening
    // an automation endpoint. Only the rendered texture survives on Home.
    private static (Circuit?,string?,string) Snapshot(string path)
    {
        try
        {
            if(!File.Exists(path))return (null,null,"File missing");
            var f=new FileInfo(path);
            if(f.Length>16*1024*1024 || f.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return (null,null,"Preview unavailable");
            var data=ProjectFile.Read(path);
            var result=new Session(data).Dispatch(new(Operation.Inspect));
            return (result.Circuit,data.Title,"Modified "+f.LastWriteTime.ToString("d MMM yyyy   ·   HH:mm"));
        }
        catch(Exception){return (null,null,"Preview unavailable");}
    }

    internal bool ThumbnailsReady=>waiting.Count==0 && loading==null && render==null;
    private void Complete()
    {
        if(render!=null){render.QueueFree();render=null;}
        tiles[current].Done=true;
        foreach(var b in actions.Values)b.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if(!Visible)return;
        if(render!=null)
        {
            if(--delay>0)return;
            using var pixels=render.GetTexture().GetImage();
            if(pixels!=null && !pixels.IsEmpty())tiles[current].Image=ImageTexture.CreateFromImage(pixels);
            Complete();return;
        }
        if(loading==null)
        {
            if(waiting.Count==0)return;
            string path=current=waiting.Dequeue();
            loading=Task.Run(()=>Snapshot(path));
            return;
        }
        if(!loading.IsCompleted)return;
        var (c,title,modified)=loading.Result;
        loading=null;
        var tile=tiles[current];
        tile.Title=title;tile.Modified=modified;
        if(c==null){tile.Info=modified;Complete();return;}
        int parts=c.Board.Seats.Count;
        tile.Info=parts>0?$"{parts} placed item"+(parts==1?"":"s"):
            c.Computer!=null?"Computer   ·   F12":c.Firmware!=null?"Firmware   ·   F11":
            c.Drawing.Symbols.Count>0?"Schematic only":"Empty breadboard";
        if(DisplayServer.GetName()=="headless"){Complete();return;}
        render=new SubViewport {Size=new(640,344),OwnWorld3D=true,TransparentBg=true,
            Msaa3D=Viewport.Msaa.Msaa2X,RenderTargetUpdateMode=SubViewport.UpdateMode.Once};
        AddChild(render);
        var root=new Node3D();render.AddChild(root);
        try
        {
            var board=new Breadboard(root);
            board.MakeThumbnail(root,c);
            delay=2;
        }
        catch(Exception e){GD.PushWarning("Board preview unavailable. "+e.Message);Complete();}
    }
}

internal sealed partial class Breadboard
{
    internal void MakeThumbnail(Node3D scene,Circuit c)
    {
        EnableWorkbench(scene,null,c.Board.Layout);
        BuildPhysical(c);
        var basis=new Basis(Vector3.Up,Mathf.DegToRad(Station?-90:-13))*new Basis(Vector3.Right,Mathf.DegToRad(Station?-53:-38));
        camera.SetOrthogonal(Station?61:15.1f,1,100);
        camera.Transform=new(basis,Vector3.Up*.7f+basis.Z*50);
    }
}
