namespace Workshop.Core;

public sealed partial class BoardDrawing
{
    // Signal names depend on the wiring, never on which probe is attached.
    private void NameConnections()
    {
        var assigned=new HashSet<string>();
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Name(string? net,string role)
        {
            if(net==null || !names.ContainsKey(net) || !assigned.Add(net))return;
            string name=role;
            for(int suffix=2;!used.Add(name);suffix++)name=role+"_"+suffix;
            names[net]=name;
        }
        Name(ground,"GND");Name(input,"VIN");
        foreach(var (id,s) in parts)
        {
            if(s.Shape!=Shape.Timer || s.Stock()!.Pins.Length!=8)continue;
            Name(Net(id,3),"OUT");
            if(Net(id,2)==Net(id,6))Name(Net(id,2),"TIMING");
            Name(Net(id,7),"DISCH");Name(Net(id,5),"CTRL");
            Name(Net(id,2),"TRIG");Name(Net(id,6),"THRESH");
            Name(Net(id,4),"RESET");Name(Net(id,8),"VCC");Name(Net(id,1),"RETURN");
        }
        foreach(var (id,s) in parts)
        {
            if(s.Stock() is not { } stock)continue;
            if(stock.IsLed){Name(Net(id,1),"LED_A");Name(Net(id,2),"LED_K");continue;}
            for(int i=0;i<stock.Pins.Length;i++)
            {
                string role=stock.Pins[i].Name;
                if(role is "CLK" or "CLOCK" or "RESET" or "VCC" or "VDD" or "VSS" or "OUT" or "EN" or "IN")
                    Name(Net(id,i+1),role);
                if(s.Shape is Shape.Display or Shape.Sequence && role is "a" or "b" or "c" or "d" or "e" or "f" or "g" or "dp")
                    Name(Net(id,i+1),(s.Shape==Shape.Display?"SEG_":"DRV_")+role.ToUpperInvariant());
            }
        }
        foreach(var (id,s) in parts)
        {
            if(s.Stock() is not { Rigid:true } stock)continue;
            for(int i=0;i<stock.Pins.Length;i++)
            {
                string role=stock.Pins[i].Name;
                if(role.Length is >0 and <=7 && role.All(char.IsAsciiLetterOrDigit))
                    Name(Net(id,i+1),"PIN_"+role);
            }
        }
        int index=0;
        foreach(string net in names.Keys.ToArray())
            if(!assigned.Contains(net))Name(net,"N"+(++index));
    }

    // Recognize the electrical topology, including reversed resistor leads.
    // No component IDs, socket numbers, values or probe locations are assumed.
    private bool Astable()
    {
        if(ground==null || input==null || parts.Count is <5 or >8)return false;
        var timers=parts.Keys.Where(id=>parts[id].Shape==Shape.Timer && parts[id].Stock()!.Pins.Length==8).ToArray();
        if(timers.Length!=1)return false;
        string u=timers[0], timing=Net(u,2), output=Net(u,3), control=Net(u,5), discharge=Net(u,7);
        if(Net(u,1)!=ground || Net(u,8)!=input || Net(u,4)!=input || Net(u,6)!=timing ||
            new HashSet<string>{ground,input,timing,output,control,discharge}.Count!=6)return false;
        var rest=parts.Keys.Where(id=>id!=u).ToList();
        string? Take(Shape shape,string a,string b)
        {
            string? id=rest.Find(k=>parts[k].Shape==shape &&
                (Net(k,1)==a && Net(k,2)==b || Net(k,1)==b && Net(k,2)==a));
            if(id!=null)rest.Remove(id);
            return id;
        }
        var source=Take(Shape.Supply,input,ground)??Take(Shape.Step,input,ground);
        var charge=Take(Shape.Resistor,input,discharge);
        var bleed=Take(Shape.Resistor,discharge,timing);
        var cap=Take(Shape.Capacitor,timing,ground);
        var bypass=Take(Shape.Capacitor,control,ground);
        if(source==null || charge==null || bleed==null || cap==null)return false;
        string? led=rest.Find(id=>parts[id].Stock()?.IsLed==true && Net(id,2)==ground);
        string? limit=null;
        if(led!=null)
        {
            rest.Remove(led);
            string anode=Net(led,1);
            if(anode==input || anode==ground || anode==timing || anode==discharge || anode==control || anode==output)return false;
            limit=Take(Shape.Resistor,output,anode);
            if(limit==null)return false;
        }
        if(rest.Count!=0)return false;

        void Column(string id,int x,int y,string topNet,string top,string bottom)
        {
            bool first=Net(id,1)==topNet;
            Place(id,parts[id] with {At=new(x,y),Turns=first?1:3});
            Route(top,id+(first?".1":".2"));
            Route(id+(first?".2":".1"),bottom);
        }
        Place(u,parts[u] with {TimerBlock=true});
        var vin=Label(input,-30,-14);
        var feed=Joint(-18,-14);
        var power=Joint(-3,-14);
        Route(vin,feed);Route(feed,power);Route(power,u+".8");Route(power,u+".4");
        var low=Joint(-30,14);
        var common=Joint(-18,14);
        var ret=Joint(0,14);
        Column(source,-30,0,input,vin,low);
        Route(low,common);Route(common,ret);Route(u+".1",ret);Route(ret,Label(ground,0,16));

        var dis=Label(discharge,-18,-4,true);
        var sense=Label(timing,-18,4,true);
        Column(charge,-18,-9,input,feed,dis);
        Column(bleed,-18,0,discharge,dis,sense);
        Column(cap,-18,9,timing,sense,common);
        Route(dis,u+".7");
        var fork=Joint(-11,4);
        Route(sense,fork);Route(fork,u+".6");Route(fork,u+".2",true);
        var ctrl=Label(control,10,3);
        Route(u+".5",ctrl);
        if(bypass!=null)
        {
            var tap=Joint(10,14);
            Column(bypass,10,9,control,ctrl,tap);
            Route(ret,tap);ret=tap;
        }
        int x=bypass==null?16:21;
        var drive=Label(output,x,-4);
        Route(u+".3",drive);
        if(led!=null)
        {
            var anode=Label(Net(led,1),x,4,true);
            var cathode=Joint(x,14);
            Column(limit!,x,0,output,drive,anode);
            Column(led,x,9,Net(led,1),anode,cathode);
            Route(ret,cathode);
        }
        return true;
    }
}
