using System.Globalization;
using System.Text;
using Workshop.Core;

namespace Workshop.Instruments;

// Restricted, self-contained board exchange. No footprint library, plug-in,
// script, external model or path is resolved from an incoming document.
public static partial class Kicad
{
    private static string Mm(long n)=>(n/1000000m).ToString("0.######",CultureInfo.InvariantCulture);
    private static string XY(PcbPoint p)=>Mm(p.X)+" "+Mm(p.Y);
    public static string Export(PcbLayout layout)
    {
        var b=Pcb.Build(layout);
        if(layout.Package!=layout.Footprint)throw new DomainError("FOOTPRINT_MISMATCH");
        var output=new StringBuilder();
        void Line(string value)=>output.Append(value).Append('\n');
        int Net(string name)=>Array.IndexOf(Pcb.Nets,name)+1;
        string Side(int n)=>n==4?"B":"F";
        Line("(kicad_pcb (version 20221018) (generator mrlab)");
        Line("(general (thickness 1.6)) (paper \"A4\") (layers");
        foreach(var f in b.Stack)Line($"({(f.Layer==4?31:f.Layer-1)} \"{f.Name}\" signal)");
        Line("(34 \"B.Paste\" user) (35 \"F.Paste\" user) (36 \"B.SilkS\" user \"B.Silkscreen\") (37 \"F.SilkS\" user \"F.Silkscreen\")");
        Line("(38 \"B.Mask\" user) (39 \"F.Mask\" user) (44 \"Edge.Cuts\" user))");
        Line("(setup (pad_to_mask_clearance 0)) (net 0 \"\")");
        foreach(var n in Pcb.Nets)Line($"(net {Net(n)} \"{n}\")");
        Line($"(gr_rect (start 0 0) (end {Mm(b.Width)} {Mm(b.Height)}) (layer \"Edge.Cuts\") (width 0.05) (fill none))");
        void Start(string id,string type,PcbPoint at,int layer)
        {
            string side=Side(layer);
            Line($"(footprint \"MRLab:{type}\" (layer \"{side}.Cu\") (at {XY(at)})");
            Line($"(fp_text reference \"{id}\" (at 0 0) (layer \"{side}.SilkS\") hide (effects (font (size 1 1) (thickness 0.15))))");
            Line($"(fp_text value \"{type}\" (at 0 0) (layer \"{side}.SilkS\") hide (effects (font (size 1 1) (thickness 0.15))))");
        }
        foreach(var g in b.Pads.GroupBy(p=>p.Id.Split('.')[0]))
        {
            var center=g.Key=="U1"?b.Center:g.First().At;
            Start(g.Key,g.Key=="U1"?b.Land.Part:"TestPoint",center,g.First().Side);
            foreach(var p in g)
            {
                string number=g.Key=="U1"?p.Id[3..]:"1",side=Side(p.Side);
                string kind=p.Drill>0?"thru_hole":"smd",shape=p.Round?"circle":"rect";
                string layers=p.Drill>0?$"(drill {Mm(p.Drill)}) (layers \"*.Cu\" \"*.Mask\")":
                    $"(layers \"{side}.Cu\" \"{side}.Mask\""+(g.Key=="U1"?" \"F.Paste\"":"")+")";
                Line($"(pad \"{number}\" {kind} {shape} (at {Mm(p.At.X-center.X)} {Mm(p.At.Y-center.Y)}) (size {Mm(p.Width)} {Mm(p.Height)}) {layers} (net {Net(p.Net)} \"{p.Net}\"))");
            }
            Line(")");
        }
        for(int i=0;i<b.Holes.Length;i++)
        {
            var h=b.Holes[i];string d=Mm(h.Diameter);
            Start("H"+(i+1),"Hole",h.At,1);
            Line($"(pad \"\" np_thru_hole circle (at 0 0) (size {d} {d}) (drill {d}) (layers \"*.Cu\" \"*.Mask\")))");
        }
        foreach(var t in b.Tracks)
            Line($"(segment (start {XY(t.Start)}) (end {XY(t.End)}) (width {Mm(t.Width)}) (layer \"{Side(t.Layer)}.Cu\") (net {Net(t.Net)}))");
        foreach(var via in b.Vias)
            Line($"(via (at {XY(via.At)}) (size {Mm(via.Diameter)}) (drill {Mm(via.Drill)}) (layers \"F.Cu\" \"B.Cu\") (net {Net(via.Net)}))");
        foreach(var f in b.Stack.Where(f=>f.Plane!=null))
        {
            string w=Mm(b.Width-500000);
            Line($"(zone (net {Net(f.Plane!)}) (net_name \"{f.Plane}\") (layer \"{f.Name}\") (hatch edge 0.5)");
            Line("(connect_pads yes (clearance 0.3)) (min_thickness 0.2) (fill yes (thermal_gap 0.3) (thermal_bridge_width 0.3))");
            Line($"(polygon (pts (xy 0.5 0.5) (xy {w} 0.5) (xy {w} 25.5) (xy 0.5 25.5))))");
            // Anchor the deliberate bridge at a supply pad. A floating stub at the
            // barrel center acquires Y during KiCad connectivity reconstruction.
            if(f.Layer==2 && layout.Fault=="Ground" || f.Layer==3 && layout.Fault=="Power")
            {
                var v=b.Vias.Single(a=>a.Id=="VY");
                var supply=b.Pads.Single(p=>p.Id==(f.Layer==2?"TPG":"TPV"));
                var elbow=new PcbPoint(v.At.X,supply.At.Y);
                var end=v.At with {Y=v.At.Y+(f.Layer==2?-1:1)*Pcb.Mm};
                Line($"(segment (start {XY(supply.At)}) (end {XY(elbow)}) (width 0.2) (layer \"{f.Name}\") (net {Net(f.Plane!)}))");
                Line($"(segment (start {XY(elbow)}) (end {XY(end)}) (width 0.2) (layer \"{f.Name}\") (net {Net(f.Plane!)}))");
            }
        }
        Line(")");return output.ToString();
    }
}
