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
                {Control=new(Pin(plus),Pin(minus),Pin(supply))});
        }
        string Lead(string name)=>Pin(Array.FindIndex(part.Pins.ToArray(),p=>p.Name==name)+1);
        void Bipolar(string key,string b,string c,string e,bool pnp,double knee,double beta,double rb,double offset,double r)
        {
            var (u,v)=pnp?(e,b):(b,e);
            devices.Add(new(key+".BE","diode",u,v,(decimal)knee,Package:package){Curve=new(rb)});
            devices.Add(new(key,"bjt",pnp?e:c,pnp?c:e,(decimal)beta,Package:package)
            {Control=new(u,v),Curve=new(r),Stage=new(knee,beta/rb,offset)});
        }
        switch(part.Model)
        {
            case "bjt":
                bool pair=part.Threshold>1;
                Bipolar(id,Lead("B"),Lead("C"),Lead("E"),part.Polarity=="PNP",part.Threshold,
                    (double)part.Value,pair?470:part.Package=="TO-220"?10:100,pair?.7:.06,part.Resistance);
                break;
            case "driver":
                for(int i=1;i<=7;i++)
                {
                    string key=id+"."+i;
                    Bipolar(key,Pin(i),Pin(17-i),Pin(8),false,1.2,1000,(double)part.Value,.7,1);
                    devices.Add(new(key+".flyback","diode",Pin(17-i),Pin(9),.8m,Package:package){Curve=new(1)});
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
                string input=Lead("IN"),output=Lead("OUT"),gnd=Lead("GND");
                devices.Add(new(id,"regulator",negative?gnd:output,negative?output:gnd,Math.Abs(part.Value),Package:package)
                {Control=negative?new(gnd,input):new(input,gnd),Curve=new(.05)});
                break;
            case "opamp":
                bool dual=part.Pins.Length==8;
                Amplifier(1,3,2,dual?8:4,dual?4:11);
                Amplifier(7,5,6,dual?8:4,dual?4:11);
                if(!dual){Amplifier(8,10,9,4,11);Amplifier(14,12,13,4,11);}
                break;
            case "opto":case "slot":
                bool slot=part.Model=="slot";
                devices.Add(new(id+".1","diode",Pin(1),Pin(2),1.05m,Package:package){Curve=new(5)});
                devices.Add(new(id, "photo",Pin(slot?3:4),Pin(slot?4:3),package.Pressed?0:part.Value,Package:package)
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
        var rails=new PowerFlow(devices.Where(d=>d.Model!="opamp"));
        devices.RemoveAll(d=>d.Model=="opamp" && (rails.Domain(d.B)==null ||
            rails.Domain(d.B)!=rails.Domain(d.Control!.Rail) || d.Control.Rail==d.B));
        int count;
        do
        {
            count=devices.Count;
            var connected=new PowerFlow(devices);
            devices.RemoveAll(d=>d.Model=="opamp" && (connected.Domain(d.Control!.Positive)!=connected.Domain(d.B) ||
                connected.Domain(d.Control.Negative)!=connected.Domain(d.B)));
        } while(count!=devices.Count);
    }
}
