using System;
using System.Collections.Generic;
using Godot;
using Workshop.Core;

namespace Workshop;

// The coordinate frame is presentation-only. Row contacts are defined by Build.
internal sealed partial class Breadboard
{
    private readonly Node3D deck = new(), strips = new(), jumper = new();
    private readonly Dictionary<string, StandardMaterial3D> finishes = new();
    private readonly Camera3D camera = new() { Projection = Camera3D.ProjectionType.Orthogonal };
    private const float Pitch = .74f;
    private const string Silver = "b2bdc0", Brass = "db9d46", Jacket = "f69532";
    public float Separation { get; private set; }
    public float Tilt { get; private set; } = 53;
    public float Yaw { get; private set; } = -12;

    private readonly DirectionalLight3D keyLight=new(),fillLight=new();
            private readonly Godot.Environment daylight;
            public Breadboard(Node3D scene)
    {
        scene.AddChild(camera);
        scene.AddChild(deck);
        scene.AddChild(strips);
        deck.AddChild(jumper);
        var world = new WorldEnvironment { Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("0d191f"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("dae6ec"),
            AmbientLightEnergy = .44f
        }};
        daylight=world.Environment;
        scene.AddChild(world);
        keyLight.RotationDegrees = new Vector3(-58, -28, 0);
        keyLight.LightEnergy=.79f;keyLight.ShadowEnabled=true;
        keyLight.ShadowBias=.025f;keyLight.ShadowNormalBias=.4f;
        scene.AddChild(keyLight);
        fillLight.RotationDegrees=new Vector3(20,130,5);
        fillLight.LightEnergy=.29f;
        scene.AddChild(fillLight);
        MakeBoard();
        SetView(Yaw, Tilt, 0);
    }

    public static Vector3 Hole(string id)
    {
        float x = (Build.Strip(id) - 10.5f) * Pitch;
        return new Vector3(x, .045f, (id[0] - 'C') * Pitch);
    }

    public WorkspaceLayout Layout { get; private set; } = new(WorkspaceLayout.Reference);
    public void Resize(WorkspaceLayout layout)
    {
        Layout=layout;
        if(IsWorkbench) Frame(Orientation);
        else SetView(Yaw,Tilt,Separation);
    }

    private Vector2 Project(Vector3 world) => camera.UnprojectPosition(world)-Layout.Offset;
    public Vector2 Screen(Vector3 local) => Project(deck.ToGlobal(local));
    public Vector2 Screen(string id) => Screen(Hole(id));
    public Vector2 Contact(string id)
    {
        Vector3 h = Hole(id);
        return Project(strips.ToGlobal(new Vector3(h.X, -.67f, h.Z)));
    }

    public Socket? Pick(Vector2 screen)
    {
        var a = Screen("B10").DistanceTo(screen);
        var b = Screen("B11").DistanceTo(screen);
        if (Math.Min(a, b) > 17) return null;
        return a <= b ? Socket.B10 : Socket.B11;
    }

    public void SetView(float yaw, float tilt, float separation)
    {
        Yaw = yaw;
        Tilt = Math.Clamp(tilt, -90f, 90f);
        Separation = Math.Clamp(separation, 0f, 1f);
        deck.Position = Vector3.Up * Separation * 1.65f;
        strips.Position = Vector3.Down * Separation * 1.65f;
        var axes = new Basis(Vector3.Up, Mathf.DegToRad(yaw))
                 * new Basis(Vector3.Right, Mathf.DegToRad(-Tilt));
        // Fit the projected extents to the left viewport at every orientation.
        float Span(Vector3 axis) => Mathf.Abs(axis.X) * 16.6f
            + Mathf.Abs(axis.Y) * (3.4f + 3.3f * Separation) + Mathf.Abs(axis.Z) * 7.8f;
        float unitsPerPixel = Mathf.Max(Span(axes.X) / 795, Span(axes.Y) / 415);
        camera.Size = unitsPerPixel * Layout.Size.Y;
        var center = Vector3.Up * .4f + axes.Z * 45;
        center += (axes.X * (720 - 451) + axes.Y * (346 - 450)) * unitsPerPixel;
        camera.Transform = new Transform3D(axes, center);
    }

    private StandardMaterial3D Finish(string hex)
    {
        if (finishes.TryGetValue(hex, out var value)) return value;
        var color = new Color(hex);
        var metal = hex is Silver or Brass;
        value = new StandardMaterial3D
        {
            AlbedoColor = color, Roughness = metal ? .27f : .61f,
            Metallic = metal ? .55f : 0
        };
        finishes.Add(hex, value);
        return value;
    }

    private readonly List<MeshInstance3D> bands = new();
    private MeshInstance3D Part(Node3D owner, Mesh mesh, Vector3 where, string color, Basis? frame = null)
    {
        var node = new MeshInstance3D
        {
            Mesh = mesh, Transform = new Transform3D(frame ?? Basis.Identity, where),
            MaterialOverride = Finish(color)
        };
        owner.AddChild(node);
        return node;
    }

    private void Box(Node3D owner, Vector3 center, Vector3 size, string color) =>
        Part(owner, new BoxMesh { Size = size }, center, color);

    private MeshInstance3D Rod(Node3D owner, Vector3 a, Vector3 b, float r, string color)
    {
        var axis = (b - a).Normalized();
        var tangent = (Mathf.Abs(axis.Y) < .95f ? Vector3.Up : Vector3.Right).Cross(axis).Normalized();
        return Part(owner, new CylinderMesh
        {
            TopRadius = r, BottomRadius = r, Height = a.DistanceTo(b), RadialSegments = 24, Rings = 1
        }, (a + b) / 2, color, new Basis(tangent, axis, tangent.Cross(axis)));
    }

    private void Cable(Node3D owner, Vector3[] path, float radius, string hex)
    {
        for (int i = 1; i < path.Length; i++)
        {
            Rod(owner, path[i-1], path[i], radius, hex);
            if (i < path.Length - 1)
                Part(owner, new SphereMesh { Radius = radius, Height = 2 * radius,
                    RadialSegments = 12, Rings = 6 }, path[i], hex);
        }
    }

    private void RepeatedBox(Node3D parent, List<Vector3> centers, Vector3 size, string hex)
    {
        var mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = size, Material = Finish(hex) },
            InstanceCount = centers.Count
        };
        for (int i = 0; i < centers.Count; i++)
            mesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, centers[i]));
        parent.AddChild(new MultiMeshInstance3D { Multimesh = mesh });
    }

    private void MakeBoard()
    {
        Box(deck, new(0, -.3f, 0), new(16, .54f, 7.12f), "b3b7b1");
        Box(deck, new(0, -.07f, 0), new(15.94f, .14f, 4.22f), "ced4ca");
        var rims = new List<Vector3>();
        var contacts = new List<Vector3>();
        for (int i = 1; i <= 20; i++)
        {
            float x = (i - 10.5f) * Pitch;
            contacts.Add(new(x, -.67f, 0));
            for (int bank = -3; bank <= 3; bank++)
                rims.Add(new(x, .007f, Math.Abs(bank) == 3 ? Math.Sign(bank)*2.76f : bank*Pitch));
        }
        foreach (int side in new[] { -1, 1 })
        {
            Box(deck, new(0,-.07f,2.89f*side), new(15.94f,.14f,1.2f), "bfcac8");
            Box(deck, new(0,.007f,3.21f*side), new(14.95f,.015f,.065f), side<0 ? "d54731" : "287ab4");
            Box(strips, new(0,-.67f,2.76f*side), new(14.7f,.12f,.26f), Brass);
        }
        RepeatedBox(deck, rims, new(.36f,.022f,.36f), "939d9d");
        RepeatedBox(deck, rims.ConvertAll(p => p + Vector3.Up*.015f), new(.226f,.025f,.226f), "18252c");
        RepeatedBox(strips, contacts, new(.29f,.14f,3.42f), Brass);
        RepeatedBox(strips, rims.ConvertAll(p => new Vector3(p.X,-.675f,p.Z)), new(.37f,.21f,.37f), "ba7a32");

        Resistor(new(-4.81f,.04f,-2.76f), Hole("A10"));
        Resistor(Hole("D12"), new(5.55f,.04f,2.76f));
        var cap = new Vector3(-2.52f,.44f,1.13f);
        Cable(deck, [Hole("C10"), Hole("C10")+Vector3.Up*.22f, cap+new Vector3(.19f,0,-.18f)], .038f, Silver);
        Cable(deck, [new(-2.59f,0,2.76f),new(-2.59f,.2f,2.76f),cap+new Vector3(-.16f,0,.21f)],.038f, Silver);
        Rod(deck, cap, cap + Vector3.Up * 1.39f, .54f, "186ca6");
        Rod(deck, cap + Vector3.Up*1.39f, cap + Vector3.Up*1.42f, .49f, Silver);
        Rod(deck, cap + Vector3.Up*.06f, cap + Vector3.Up*.15f, .55f, "132d41");
        for (int i = -1; i <= 1; i+=2)
            Rod(deck, cap+new Vector3(-.28f,1.42f,i*.28f), cap+new Vector3(.28f,1.42f,-i*.28f), .014f,"4c5558");
    }

    private void Resistor(Vector3 a, Vector3 b)
    {
        var c = (a+b)/2 + Vector3.Up*.42f;
        var x = (b-a).Normalized();
        Cable(deck,[a,a+Vector3.Up*.42f,b+Vector3.Up*.42f,b],.04f,Silver);
        Rod(deck, c-x*1.02f,c+x*1.02f,.212f,"e0c793");
        foreach (int sign in new[] {-1,1})
            Rod(deck,c+sign*x*.72f,c+sign*x*1.01f,.238f,"dfbf87");
        foreach (var (offset,color) in new[] {(-.66f,"794121"),(-.35f,"1d2126"),(-.04f,"c73327"),(.57f,Brass)})
            bands.Add(Rod(deck,c+x*offset,c+x*(offset+.116f),.222f,color));
    }

    public void SetValues(Build state)
    {
        // All kit resistors have a red x100 multiplier and gold tolerance.
        string[] colors = ["1d2126","794121","c73327","e07d25","eac433","308751","3356b5","863c95"];
        void Digits(int index,int ohms)
        {
            bands[index].MaterialOverride=Finish(colors[ohms/1000]);
            bands[index+1].MaterialOverride=Finish(colors[ohms/100%10]);
        }
        Digits(0,state.R1Ohm);
        Digits(4,state.R2Ohm);
    }

    public void SetLead(Socket lead)
    {
        foreach (var old in jumper.GetChildren()) old.QueueFree();
        var a = Hole(lead.ToString());
        var b = Hole(Build.FixedLead);
        var up = Vector3.Up;
        var span = b-a;
        Cable(jumper,[a,a+up*.86f,a+up*1.08f+span*.16f,b+up*1.08f-span*.16f,
            b+up*.86f,b],.078f,Jacket);
        foreach (var p in new[] {a,b})
            Rod(jumper,p,p+up*.29f,.106f,"373c3f");
    }
}
