using System.Globalization;
using System.Text;
using Workshop.Core;

namespace Workshop.Instruments;

public record ExchangePad(string Pin,string Net,long X,long Y,string Layers);
public record BoardMapData(string[] Layers,ExchangePad[] Pads,string[] Tracks,string[] Vias,string[] Planes,
    string[] Unsupported,string[] Losses);

public static partial class Kicad
{
    private sealed class Form
    {
        public List<string> Items {get;}=[];
        public List<Form> Children {get;}=[];
        public string At(int n)=>n<Items.Count?Items[n]:throw new DomainError("KICAD_DATA");
        public string Name=>At(0);
        public IEnumerable<Form> All(string name)=>Children.Where(c=>c.Name==name);
        public Form One(string name)=>All(name).FirstOrDefault()??throw new DomainError("KICAD_MISSING",name);
        public long Nm(int index)
        {
            if(!decimal.TryParse(At(index),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var d)
                || Math.Abs(d)>100000 || decimal.Truncate(d*Pcb.Mm)!=d*Pcb.Mm)throw new DomainError("KICAD_UNITS");
            return (long)(d*Pcb.Mm);
        }
        public string Point()=>$"{Nm(1)},{Nm(2)}";
    }

    private static Form Parse(string document)
    {
        if(string.IsNullOrWhiteSpace(document) || document.Length>1000000)throw new DomainError("KICAD_SIZE");
        var root=new Form();var stack=new Stack<Form>();stack.Push(root);
        int i=0,n=0;
        while(i<document.Length)
        {
            char c=document[i++];
            if(char.IsWhiteSpace(c))continue;
            if(++n>150000 || stack.Count>48)throw new DomainError("KICAD_LIMIT");
            if(c=='('){var f=new Form();stack.Peek().Children.Add(f);stack.Push(f);continue;}
            if(c==')')
            {
                if(stack.Count==1 || stack.Pop().Items.Count==0)throw new DomainError("KICAD_SYNTAX");
                continue;
            }
            if(c=='"')
            {
                var s=new StringBuilder();
                while(i<document.Length && document[i]!='"')
                {
                    if(document[i]=='\\')i++;
                    if(i>=document.Length || s.Length>=2048)throw new DomainError("KICAD_STRING");
                    s.Append(document[i++]);
                }
                if(i++>=document.Length)throw new DomainError("KICAD_STRING");
                stack.Peek().Items.Add(s.ToString());continue;
            }
            int start=i-1;
            while(i<document.Length && !char.IsWhiteSpace(document[i]) && document[i] is not ('(' or ')'))i++;
            if(i-start>2048)throw new DomainError("KICAD_STRING");
            stack.Peek().Items.Add(document[start..i]);
        }
        if(stack.Count!=1 || root.Children.Count!=1 || root.Items.Count>0 || root.Children[0].Name!="kicad_pcb")
            throw new DomainError("KICAD_SYNTAX");
        return root.Children[0];
    }

    // Incoming boards are inspected as data. This prototype never replaces a
    // project with an incomplete reconstruction of an unknown design.
    public static BoardMapData Read(string document)
    {
        var root=Parse(document);
        var skipped=new SortedSet<string>(StringComparer.Ordinal);
        void Check(Form f,params string[] supported)
        {
            foreach(var t in f.Children)if(!supported.Contains(t.Name))skipped.Add(f.Name+"/"+t.Name);
        }
        Check(root,"version","generator","general","paper","layers","setup","net","footprint","segment","via","zone","gr_rect");
        string[] layers=root.One("layers").Children.Where(l=>l.At(1).EndsWith(".Cu",StringComparison.Ordinal))
            .OrderBy(l=>int.TryParse(l.Name,out int id)?id:999).Select(l=>l.At(1)).ToArray();
        var nets=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var n in root.All("net"))if(!nets.TryAdd(n.At(1),n.At(2)))throw new DomainError("KICAD_NET");
        string Net(Form f)
        {
            var pin=f.One("net");
            if(!nets.TryGetValue(pin.At(1),out string? name) || pin.Items.Count>2 && pin.At(2)!=name)
                throw new DomainError("KICAD_NET");
            return name;
        }
        var pads=new List<ExchangePad>();
        foreach(var part in root.All("footprint"))
        {
            Check(part,"pad","layer","at","fp_text","attr","tstamp","tedit");
            var at=part.One("at");
            if(at.Items.Count>3 && at.At(3)!="0")skipped.Add("rotated footprint");
            string id=part.All("fp_text").FirstOrDefault(s=>s.At(1)=="reference")?.At(2)??throw new DomainError("KICAD_REFERENCE");
            foreach(var pad in part.All("pad"))
            {
                Check(pad,"at","size","drill","layers","net","tstamp");
                if(pad.At(2)=="np_thru_hole")continue;
                if(pad.At(2) is not ("smd" or "thru_hole") || pad.At(3) is not ("circle" or "rect"))skipped.Add("pad shape");
                var p=pad.One("at");
                string copper=string.Join(",",pad.One("layers").Items.Skip(1).Where(l=>l.EndsWith(".Cu",StringComparison.Ordinal)).Order());
                pads.Add(new(id+"."+pad.At(1),Net(pad),at.Nm(1)+p.Nm(1),at.Nm(2)+p.Nm(2),copper));
            }
        }
        var segments=root.All("segment").Select(s=>
        {
            string a=s.One("start").Point(),b=s.One("end").Point();
            if(string.CompareOrdinal(a,b)>0)(a,b)=(b,a);
            return $"{Net(s)} {s.One("layer").At(1)} {a} {b} {s.One("width").Nm(1)}";
        }).Order(StringComparer.Ordinal).ToArray();
        var vias=root.All("via").Select(v=>
        {
            if(v.Items.Count>1 || v.One("layers").At(1)!="F.Cu" || v.One("layers").At(2)!="B.Cu")skipped.Add("via span");
            return $"{Net(v)} {v.One("at").Point()} {v.One("size").Nm(1)} {v.One("drill").Nm(1)}";
        }).Order(StringComparer.Ordinal).ToArray();
        var zones=root.All("zone").Select(z=>
        {
            if(z.All("keepout").Any())skipped.Add("keepout");
            return Net(z)+" "+z.One("layer").At(1);
        }).Order(StringComparer.Ordinal).ToArray();
        return new(layers,pads.OrderBy(p=>p.Pin,StringComparer.Ordinal).ToArray(),segments,vias,zones,[..skipped],
            ["Inspection only","Excludes drills on pads, pad dimensions, plane fill contours, mechanical outlines, rules, text, mask and models"]);
    }
    public static bool Same(BoardMapData a,BoardMapData b)=>a.Unsupported.Length==0 && b.Unsupported.Length==0 &&
        a.Layers.SequenceEqual(b.Layers) && a.Pads.SequenceEqual(b.Pads) && a.Tracks.SequenceEqual(b.Tracks) &&
        a.Vias.SequenceEqual(b.Vias) && a.Planes.SequenceEqual(b.Planes);
}
