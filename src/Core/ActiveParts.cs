namespace Workshop.Core;

public sealed record Junction(double Ohms,double Reverse=0,double ReverseOhms=0)
{
    public static readonly Junction Standard=new(10);
    public double Amps(double voltage,double knee)=>Math.Max(0,voltage-knee)/Ohms-
        (Reverse>0?Math.Max(0,-voltage-Reverse)/ReverseOhms:0);
}

public sealed record GainStage(double Knee,double Gain,double Offset);
public sealed record ControlPins(string Positive,string Negative,string? Rail=null);

// Translate the numbered physical terminals and schematic terminals through
// one mapping. Optical control is informational, never an electrical short.
internal static class ActiveParts
{
    public static void Add(List<Device> devices,IDictionary<string,string> nets,string id,PackagePin package)
    {
        var part=PartCatalogue.Resolve(package.Number,package.Version);
        string Pin(int i)=>nets[id+"."+i];
        void Amplifier(int output,int plus,int minus,int supply,int ground)
        {
            devices.Add(new(id+"."+output,"opamp",Pin(output),Pin(ground),100000,Package:package)
                {Limit=part.Polarity=="RR"?.025m:null,Control=new(Pin(plus),Pin(minus),Pin(supply))});
        }
        string Lead(string name)=>Pin(Array.FindIndex(part.Pins.ToArray(),p=>p.Name==name)+1);
        void Bipolar(string key,string b,string c,string e,bool pnp,double knee,double beta,double rb,double offset,double r)
        {
            var (u,v)=pnp?(e,b):(b,e);
            devices.Add(new(key+".BE","diode",u,v,(decimal)knee,Package:package){Curve=new(rb)});
            devices.Add(new(key,"bjt",pnp?e:c,pnp?c:e,(decimal)beta,Package:package)
            {Control=new(u,v),Curve=new(r),Stage=new(knee,beta/rb,offset)});
        }
        // The control pin is the tap of the three-resistor divider. Loading
        // this pin shifts both thresholds. No RC period is prescribed here.
        void Timer(int trigger,int threshold,int output,int reset,int control,int discharge,int vcc,int gnd)
        {
            string key=id+"."+output;
            bool cmos=part.Polarity=="CMOS";
            decimal r=cmos?100000:5000;
            void Resistance(int first,int last,decimal ohms,string name)=>
                devices.Add(new(key+"."+name,"resistor",Pin(first),Pin(last),ohms));
            Resistance(vcc,control,r,"upper");
            Resistance(control,gnd,2*r,"lower");
            // High impedance inputs and off-state discharge leakage. Give
            // a capacitor-only node a datum, with RESET low if unconnected.
            Resistance(reset,gnd,1000000000,"reset");
            Resistance(trigger,vcc,1000000000,"trigger");
            Resistance(threshold,gnd,1000000000,"threshold");
            Resistance(discharge,gnd,1000000000,"off");
            devices.Add(new(key,"timer",Pin(output),Pin(gnd),0,Package:package)
            {
                Control=new(Pin(reset),Pin(gnd),Pin(vcc)),
                Timer=new(Pin(trigger),Pin(threshold),Pin(control),Pin(discharge),
                    part.MinVolts,part.Volts,cmos?0:1.3,cmos?100:35,cmos?60:12)
            });
        }
        switch(part.Model)
        {
            case "layout":
                devices.Add(new(id,"layout",Pin(1),Pin(2),0,Package:package));
                break;
            case "display":
                for(int i=1;i<=part.Pins.Length;i++)
                {
                    string segment=part.Pins[i-1].Name;
                    if(segment.EndsWith(part.Polarity!,StringComparison.Ordinal))continue;
                    string shared=Pin(part.SingleDigit?3:segment[0]=='1'?14:13);
                    bool ca=part.Polarity=="CA";
                    devices.Add(new(id+"."+segment,"diode",ca?shared:Pin(i),ca?Pin(i):shared,
                        (decimal)part.Threshold,Package:package));
                }
                break;
            case "sequence":
                if(part.Group=="Displays")
                {
                    DisplayLogic.Connect(devices,part,id,package,Pin);
                    break;
                }
                int count=part.Pins.Length;
                var bus=new ClockBus(id,part.Number,[..Enumerable.Range(1,count).Select(Pin)]);
                for(int j=1;j<=count;j++)
                {
                    string label=part.Pins[j-1].Name.TrimStart('/');
                    if(label=="NC" || j==count/2)continue;
                    if(label.StartsWith("Q",StringComparison.Ordinal) || label is "CO" or "TC" or "SEROUT")
                        devices.Add(new(id+"."+j,"digital",Pin(j),Pin(count/2),j,Package:package)
                            {Control=new(Pin(count),Pin(count/2),Pin(count)),Bus=bus,Curve=new(part.OutputOhms)});
                    else devices.Add(new(id+"."+j,"resistor",Pin(j),Pin(count/2),1000000000));
                }
                break;
            case "timer":
                if(part.Pins.Length==8)Timer(2,6,3,4,5,7,8,1);
                else
                {
                    Timer(6,2,5,4,3,1,14,7);
                    Timer(8,12,9,10,11,13,14,7);
                }
                break;
            case "bjt":
                bool pair=part.Threshold>1;
                Bipolar(id,Lead("B"),Lead("C"),Lead("E"),part.Polarity=="PNP",part.Threshold,
                    (double)part.Value,pair?470:part.Package=="TO-220"?10:100,pair?.7:.06,part.Resistance);
                break;
            case "driver":
                int common=part.Pins.Length/2;
                for(int i=1;i<common;i++)
                {
                    string key=id+"."+i;
                    Bipolar(key,Pin(i),Pin(2*common+1-i),Pin(common),false,1.2,1000,(double)part.Value,.7,1);
                    devices.Add(new(key+".flyback","diode",Pin(2*common+1-i),Pin(common+1),.8m,Package:package){Curve=new(1)});
                }
                break;
            case "mosfet":
                bool p=part.Polarity=="P";
                string drain=Lead("D"),gate=Lead("G"),source=Lead("S");
                var (a,b)=p?(source,drain):(drain,source);
                devices.Add(new(id,"mosfet",a,b,part.Value,Package:package)
                {Control=p?new(source,gate):new(gate,source),Curve=new(part.Resistance)});
                devices.Add(new(id+".body","diode",b,a,.65m,Package:package){Curve=new(.2)});
                break;
            case "regulator":
                bool negative=part.Value<0;
                string input=Lead("IN"),output=Lead("OUT"),gnd=Lead(part.Pins.Any(p=>p.Name=="ADJ")?"ADJ":"GND");
                devices.Add(new(id,"regulator",negative?gnd:output,negative?output:gnd,Math.Abs(part.Value),Limit:part.Threshold>0?(decimal)part.Threshold:null,Package:package)
                {Control=negative?new(gnd,input):new(input,gnd),Curve=new(.05)});
                break;
            case "comparator":
                void Compare(int y,int plus,int minus,int low,int high,int emitter=0)
                {
                    if(emitter>0 && Pin(emitter)!=Pin(low))return;
                    devices.Add(new(id+"."+y,"comparator",Pin(y),Pin(low),part.Polarity=="push"?1:0,Package:package)
                        {Control=new(Pin(plus),Pin(minus),Pin(high))});
                }
                switch(part.Number)
                {
                    case "LM339N":
                        Compare(2,5,4,12,3);Compare(1,7,6,12,3);
                        Compare(14,9,8,12,3);Compare(13,11,10,12,3);break;
                    case "LM311P":Compare(7,2,3,4,8,1);break;
                    case "LM319N":Compare(7,4,5,6,11,3);Compare(12,9,10,6,11,8);break;
                    default:Compare(1,3,2,4,8);Compare(7,5,6,4,8);break;
                }
                break;
            case "opamp":
                if(part.Pins[0].Name is "OFF1" or "BAL1" or "COMP1" or "NC")
                {
                    Amplifier(6,3,2,7,4);
                    break;
                }
                bool dual=part.Pins.Length==8;
                Amplifier(1,3,2,dual?8:4,dual?4:11);
                Amplifier(7,5,6,dual?8:4,dual?4:11);
                if(!dual){Amplifier(8,10,9,4,11);Amplifier(14,12,13,4,11);}
                break;
            case "opto":case "slot":
                bool slot=part.Model=="slot";
                devices.Add(new(id+".1","diode",Pin(1),Pin(2),1.05m,Package:package){Curve=new(5)});
                devices.Add(new(id, "photo",Pin(slot?3:part.Pins.Length==6?5:4),Pin(slot?4:part.Pins.Length==6?4:3),package.Pressed?0:part.Value,Package:package)
                    {Control=new(Pin(1),Pin(2))});
                break;
            case "scr":
                devices.Add(new(id+".2","diode",Pin(2),Pin(1),.6m,Package:package){Curve=new(1000)});
                devices.Add(new(id,"scr",Pin(3),Pin(1),.85m,Package:package){Control=new(Pin(2),Pin(1))});
                break;
        }
    }

    // Never create a powered output for an unpowered amplifier. Include the
    // output's own feedback path when checking the two high-impedance inputs.
    public static void Bind(List<Device> devices)
    {
        if(!devices.Any(d=>d.Control!=null))return;
        var rails=new PowerFlow(devices.Where(d=>d.Model is not ("opamp" or "comparator")));
        devices.RemoveAll(d=>d.Model is ("opamp" or "comparator") && (rails.Domain(d.B)==null ||
            rails.Domain(d.B)!=rails.Domain(d.Control!.Rail) || d.Control.Rail==d.B));
        int count;
        do
        {
            count=devices.Count;
            var connected=new PowerFlow(devices);
            devices.RemoveAll(d=>d.Model is ("opamp" or "comparator") && (connected.Domain(d.Control!.Positive)!=connected.Domain(d.B) ||
                connected.Domain(d.Control.Negative)!=connected.Domain(d.B)));
        } while(count!=devices.Count);
    }
}
