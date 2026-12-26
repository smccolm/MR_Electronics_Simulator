using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Workshop;

// Opt-in renderer microbenchmark. Run via -- --benchmark on a real display driver.
// Tests actual canvas and camera transforms using a deterministic grid of targets.
internal partial class RenderTrial : Node
{
    private readonly List<(int Count, bool Flat, bool Batched)> cases = new();
    private readonly List<double> intervals = new();
    private int test, frame, misses, run;
    private ulong last;
    private float maxError;
    private Node current = null!;
    // Hold the C# resource wrappers through the measured frames. Release them
    // after QueueFree has removed the last instance that uses them.
    private readonly List<Resource> resources = new();
    private bool retiring;
    private Camera3D camera = null!;
    private Node2D canvas = null!;
    private int width, rows;
    private const int Warmup = 6, Samples = 30;
    private static readonly Color Copper = new("63c3b8");

    public override void _Ready()
    {
        foreach (bool batched in new[] {false,true}) cases.Add((1000,true,batched));
        int[] counts = OS.GetCmdlineUserArgs().Contains("--large") ? [1000,10000,100000] : [1000,10000];
        foreach (int count in counts)
            foreach (bool batched in new[] {false,true}) cases.Add((count,false,batched));
        GD.Print("TRIAL device=" + RenderingServer.GetVideoAdapterName() +
                 " viewport=" + GetViewport().GetVisibleRect().Size);
        StartCase();
    }

    private void StartCase()
    {
        var (count,flat,batched) = cases[test];
        frame = misses = 0;
        maxError = 0;
        intervals.Clear();
        width = count switch { 1000 => 40, 10000 => 125, _ => 400 };
        rows = count / width;
        current = new Node();
        AddChild(current);
        ulong start = Time.GetTicksUsec();
        if (flat) MakeCanvas(count, batched);
        else MakePins(count, batched);
        GD.Print(FormattableString.Invariant($"BUILD case={test} ms={(Time.GetTicksUsec()-start)/1000.0:F2}"));
    }

    private void MakeCanvas(int count, bool batched)
    {
        canvas = new Node2D();
        current.AddChild(canvas);
        var lines = new List<Vector2>();
        var symbols = new List<Rect2>();
        for (int i=0; i<count; ++i)
        {
            var p = new Vector2(i%width * 32, i/width * 32);
            var symbol = new Rect2(p, new Vector2(9,9));
            symbols.Add(symbol);
            if (!batched)
            {
                var node = new Node2D();
                node.Draw += () => node.DrawRect(symbol,Copper);
                canvas.AddChild(node);
            }
            for (int j=0;j<10;j++)
            {
                var a = p + new Vector2(12,2*j);
                var b = a + new Vector2(15,0);
                lines.Add(a); lines.Add(b);
                if (batched) continue;
                var wire = new Node2D();
                wire.Draw += () => wire.DrawLine(a,b,Copper);
                canvas.AddChild(wire);
            }
        }
        if (batched)
        {
            var points = lines.ToArray();
            canvas.Draw += () =>
            {
                foreach (var s in symbols) canvas.DrawRect(s,Copper);
                canvas.DrawMultiline(points,Copper);
            };
        }
    }

    private void MakePins(int count, bool batched)
    {
        camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal,
            RotationDegrees = new(-90,0,0), Far = 2000 };
        current.AddChild(camera);
        camera.Current = true;
        var material = new StandardMaterial3D { AlbedoColor=Copper, ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded };
        var mesh = new BoxMesh { Size = new(.55f,.3f,.55f), Material = material };
        resources.Add(material);
        resources.Add(mesh);
        var groups = new Dictionary<(int,int),List<Transform3D>>();
        for (int i=0;i<count;i++)
        {
            int x=i%width, z=i/width;
            var pose = new Transform3D(Basis.Identity,new Vector3(x,.0f,z));
            if (!batched)
            {
                current.AddChild(new MeshInstance3D { Mesh=mesh,Transform=pose });
                continue;
            }
            var key=(x/20,z/20);
            if (!groups.TryGetValue(key,out var tile)) groups[key] = tile = new();
            tile.Add(pose);
        }
        foreach (var tile in groups.Values)
        {
            var mm = new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                Mesh=mesh,InstanceCount=tile.Count };
            for (int i=0;i<tile.Count;i++) mm.SetInstanceTransform(i,tile[i]);
            current.AddChild(new MultiMeshInstance3D { Multimesh=mm });
            resources.Add(mm);
        }
    }

    private void CheckPicks(bool flat, float t)
    {
        float zoom=1 + .06f*Mathf.Sin(t);
        if (flat)
        {
            canvas.Position = new(40+30*Mathf.Sin(t),30+16*Mathf.Cos(t));
            canvas.Scale = Vector2.One*zoom;
        }
        else
        {
            camera.Position = new(width*(.5f+.025f*Mathf.Sin(t)),500,rows*.5f);
            camera.Size=rows*1.16f/zoom;
        }
        for (int j=0;j<20;j++)
        {
            int x=2+(frame*7+j*17)%(width-4), z=2+(frame*13+j*3)%(rows-4);
            var xy = new Vector2(x,z);
            Vector2 back;
            if (flat)
            {
                var pos = canvas.ToGlobal(xy*32+Vector2.One*4);
                back=(canvas.ToLocal(pos.Round())-Vector2.One*4)/32;
            }
            else
            {
                var pos=camera.UnprojectPosition(new(x,0,z));
                var point=camera.ProjectPosition(pos.Round(),500);
                back=new(point.X,point.Z);
            }
            maxError=Math.Max(maxError,back.DistanceTo(xy));
            if (back.Round()!=xy) misses++;
        }
    }

    public override void _Process(double delta)
    {
        if (retiring)
        {
            retiring=false;
            for (int i=resources.Count-1;i>=0;i--) resources[i].Dispose();
            resources.Clear();
            FinishCase();
            return;
        }
        ulong now=Time.GetTicksUsec();
        var (count,flat,batched)=cases[test];
        if (frame>=Warmup) intervals.Add((now-last)/1000.0);
        last=now;
        CheckPicks(flat,frame*.21f);
        if (++frame<Warmup+Samples) return;
        intervals.Sort();
        double p95=intervals[(int)Math.Ceiling(Samples*.95)-1];
        GD.Print(FormattableString.Invariant(
            $"RESULT run={run+1} case={test} flat={flat} batched={batched} count={count} median={intervals[Samples/2]:F2} p95={p95:F2} maxCellError={maxError:F5} misses={misses}"));
        current.QueueFree();
        retiring=true;
    }

    private void FinishCase()
    {
        if (misses>0) { SetProcess(false); GetTree().Quit(1); return; }
        if (++test>=cases.Count)
        {
            test=0;
            if (++run==3)
            {
                GD.Print("BENCH_TRIAL_OK");
                SetProcess(false);
                GetTree().Quit();
                return;
            }
        }
        StartCase();
    }
}
