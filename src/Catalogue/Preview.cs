using Workshop.Core;
using Workshop.Instruments;

namespace Workshop.Catalogue;

// A 256 by 112 vector sketch for the CLI, MCP and Godot. Generated for
// visible entries only. These cues are deliberately separate from net data.
public record Mark(float X,float Y,float X2,float Y2,string Ink,string? Caption=null);
public static class Preview
{
    public static Mark[] Draw(Manifest entry)
    {
        var m=entry.Model;
        var marks=new List<Mark>();
        void Line(float x,float y,float u,float v,string ink="wire")=>marks.Add(new(x,y,u,v,ink));
        void Caption(float x,float y,string title,string ink="text")=>marks.Add(new(x,y,x,y,ink,title));
        void Node(float x,float y)=>Line(x,y,x,y,"node");
        void Device(Passive d,float x,float y,bool vertical)
        {
            void Stroke(float a,float b,float c,float e,string ink="part")=>
                Line(x+(vertical?b:a),y+(vertical?a:b),x+(vertical?e:c),y+(vertical?c:e),ink);
            bool cap=d.Model=="capacitor";
            float edge=cap?4:16;
            Stroke(-29,0,-edge,0,"wire");Stroke(edge,0,29,0,"wire");
            if(cap){Stroke(-4,-11,-4,11);Stroke(4,-11,4,11);}
            else for(int i=0;i<8;i++)Stroke(i*4-16,i==0?0:i%2==1?-6:6,i*4-12,i==7?0:i%2==1?6:-6);
            string rating=d.Unit=="ohm"?(d.Value>=1000?$"{d.Value/1000:0.##}k":$"{d.Value:0.##}Ω"):$"{d.Value:0.###}µ";
            Caption(x+(vertical?14:-17),y+(vertical?0:-14),d.Id);
            Caption(x+(vertical?14:-17),y+(vertical?15:23),rating,"value");
        }

        if(m.Devices is {Length:>0} devices)
        {
            bool Joins(Passive p,string a,string b)=>(p.A==a && p.B==b)||(p.A==b && p.B==a);
            var top=devices.FirstOrDefault(p=>Joins(p,"IN","OUT"));
            var rest=devices.Where(p=>Joins(p,"OUT","GND")).ToArray();
            if(top!=null && rest.Length is 1 or 2 && devices.Length==rest.Length+1)
            {
                Node(15,31);Line(15,31,33,31);Device(top,62,31,false);
                Line(91,31,235,31);Node(235,31);Caption(211,21,"OUT");Caption(9,21,"IN");
                int last=109+(rest.Length-1)*66;
                for(int i=0;i<rest.Length;i++)
                {
                    int x=109+66*i;Node(x,31);Device(rest[i],x,60,true);Node(x,89);
                }
                Line(85,89,last,89);Line(85,89,85,96);Line(75,96,95,96);Line(79,101,91,101);
            }
            else
            {
                for(int i=0;i<Math.Min(3,devices.Length);i++)
                {
                    int x=42+86*i;Device(devices[i],x,49,false);Node(x-29,49);Node(x+29,49);
                }
                Caption(12,100,devices.Length+" devices   /   "+(m.Ports?.Length??0)+" ports");
            }
        }
        else if(m.Logic is {} logic)
        {
            if(m.Truth!=null)
            {
                int count=m.Truth.Length/logic.Outputs.Length;
                var rows=logic.Inputs.Concat(logic.Outputs).ToArray();
                for(int r=0;r<rows.Length;r++)
                {
                    bool input=r<logic.Inputs.Length;
                    string ink=input?"wire":"part";
                    float y=12+88f/rows.Length*r;
                    Caption(7,y+12,rows[r],ink);
                    float previous=-1;
                    for(int i=0;i<count;i++)
                    {
                        bool high=input?(i&(1<<(logic.Inputs.Length-r-1)))!=0:
                            m.Truth[i*logic.Outputs.Length+r-logic.Inputs.Length]=='1';
                        float x=38+204f*i/count,t=y+(high?0:11);
                        if(previous>=0 && previous!=t)Line(x,previous,x,t,ink);
                        Line(x,t,x+204f/count,t,ink);previous=t;
                    }
                }
                Caption(38,107,logic.Cells.Length+" cells    /    "+count+" vectors","value");
            }
            else
            {
                var lab=Circuit.LabA();
                var run=DigitalEngine.Run(lab,LogicDesign.Demo(lab,logic.Name));
                var samples=run.Samples;
                var signals=logic.Inputs.TakeLast(Math.Min(2,5-logic.Outputs.Length)).Concat(logic.Outputs).ToArray();
                for(int r=0;r<signals.Length;r++)
                {
                    int bit=Array.IndexOf(logic.Inputs,signals[r]);
                    int output=Array.IndexOf(logic.Outputs,signals[r]);
                    string ink=bit>=0?"wire":"part";
                    float y=10+88f/signals.Length*r;
                    Caption(7,y+12,signals[r],ink);
                    float previous=-1;
                    for(int i=0;i<samples.Length;i++)
                    {
                        char level=bit>=0?samples[i].Bits[bit]:samples[i].Outputs[output];
                        float x=38+204f*i/samples.Length,t=y+(level=='1'?0:11);
                        if(previous>=0 && previous!=t)Line(x,previous,x,t,ink);
                        Line(x,t,x+204f/samples.Length,t,ink);previous=t;
                    }
                }
                Caption(38,107,logic.Cells.Length+" cells    /    "+samples.Length+" samples","value");
            }
        }
        else if(m.Layout!=null)
        {
            foreach(var edit in m.Layout.Where(e=>e.Second!=null))
            {
                var a=BoardMap.Get(edit.First);var b=BoardMap.Get(edit.Second);
                float x=9+a.X*7.6f,y=56+a.Z2*2.6f,u=9+b.X*7.6f,v=56+b.Z2*2.6f;
                Node(x,y);Line(x,y,u,v,edit.Kind==Change.Jumper?"part":"wire");Node(u,v);
            }
        }
        else if(m.Experiment is {} setup)
        {
            var source=setup.Resolve().Drive!;
            float Wave(int i)
            {
                double t=i/200d;
                double v=source.Shape switch
                {
                    ShapeKind.Sine=>Math.Sin(4*Math.PI*t),ShapeKind.Square=>t%.5<source.Duty/200?1:-1,
                    ShapeKind.Triangle=>4*Math.Abs(t*2%1-.5)-1,ShapeKind.Step=>t>.25?1:-1,_=>1
                };
                return 51-26*(float)v;
            }
            for(int i=0;i<200;i++)Line(i+28,Wave(i),i+29,Wave(i+1));
            Caption(26,100,source.Shape+"   /   "+setup.Count+" samples","value");
        }
        else if(m.Board?.Pads is {Length:>0} pads)
        {
            long x=pads.Min(p=>p.X),y=pads.Min(p=>p.Y);
            double scale=Math.Min(206d/Math.Max(1,pads.Max(p=>p.X)-x),80d/Math.Max(1,pads.Max(p=>p.Y)-y));
            foreach(var p in pads.Take(512))Node(25+(float)((p.X-x)*scale),16+(float)((p.Y-y)*scale));
        }
        else Caption(34,59,"Reference only");
        return [..marks];
    }
}
