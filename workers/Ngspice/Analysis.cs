using System.Globalization;
using Workshop.Core;

namespace Workshop.Ngspice;

public sealed record Plan(string OperatingPoint,string Transient,
    SortedDictionary<string,string> Symbols,SortedDictionary<string,string> Nodes);

public sealed record Trace(double[] Ms,double[] A,double[] B,double DcA,double DcB)
{
    public double[] C {get;init;}=[];
    public double? DcC {get;init;}
    public double[] Values(string name)=>name switch {"A"=>A,"B"=>B,"C"=>C,_=>throw new DomainError("INVALID_PROBE")};
    public double? Dc(string name)=>Values(name).Length==0?null:name switch {"A"=>DcA,"B"=>DcB,_=>DcC};
    public double? Sample(double ms,string name)=>Values(name).Length==0?null:At(ms,name);
    public double At(double ms,bool first=false)=>At(ms,first?"A":"B");
    public double At(double ms,string name)
    {
        var channel=Values(name);
        if(channel.Length==0)throw new DomainError("PROBE_UNBOUND",name);
        if (ms<=Ms[0]) return channel[0];
        if (ms>=Ms[^1]) return channel[^1];
        int i=Array.BinarySearch(Ms,ms);
        if (i>=0) return channel[i];
        i=~i;
        return channel[i-1]+(channel[i]-channel[i-1])*(ms-Ms[i-1])/(Ms[i]-Ms[i-1]);
    }

    public double? Crossing(bool first,double level,bool rising=true)=>Crossing(first?"A":"B",level,rising);
    public double? Crossing(string name,double level,bool rising=true)
    {
        var v=Values(name);
        for(int i=1;i<v.Length;i++)
            if (rising ? v[i-1]<level && v[i]>=level : v[i-1]>level && v[i]<=level)
                return Ms[i-1]+(level-v[i-1])*(Ms[i]-Ms[i-1])/(v[i]-v[i-1]);
        return null;
    }
}

public sealed record Measurement(Guid ProjectId,long Revision,string Engine,string ChannelA,string ChannelB,
    string Reference,Plan Plan,Trace Raw,double Threshold,double? TriggerMs,double? T63Ms,string Target="drawing",OutputReading[]? Power=null,
    ScopeFrame? Frame=null)
{
    public string? ChannelC {get;init;}
    public Issue[] ProbeIssues {get;init;}=[];
    public string? Label(string channel)=>channel switch {"A"=>ChannelA,"B"=>ChannelB,"C"=>ChannelC,_=>Reference};
    public decimal? StepVolts {get;init;}
    public bool? LinkedBoards {get;init;}
    public object Summary() => new { StepVolts,LinkedBoards,ProjectId,Revision,Engine,Target,ChannelA,ChannelB,ChannelC,Reference,ProbeIssues,
        DcA=Raw.Dc("A"),DcB=Raw.Dc("B"),DcC=Raw.Dc("C"),Power,TriggerMs,Threshold,T63Ms,Frame,points=Raw.Ms.Length,
        samples=new[]{5,10,50}.Select(t=>new{ms=t,a=Raw.Sample(t,"A"),b=Raw.Sample(t,"B"),c=Raw.Sample(t,"C")}),Plan };
}

public static class Analysis
{
    public static Plan Compile(Network n,int repeatHz=0)
    {
        LiveScope.CheckFrequency(repeatHz);
        if (n.Issues.Length>0) throw new DomainError(n.Issues[0].Code,n.Issues[0].Target+" · "+n.Issues[0].Advice);
        var nodes=new SortedDictionary<string,string>(StringComparer.Ordinal) { [n.Ground!]="0" };
        // Each island gets its own voltage datum. These ideal zero-volt
        // references set the gauge in SPICE only. Probe isolation was checked above.
        var grounds=n.Power==null?[]:new PowerFlow(n.Devices).Grounds;
        var symbols=new SortedDictionary<string,string>(StringComparer.Ordinal);
        var dc=new List<string>{"MR schematic / DC"};
        var tr=new List<string>{"MR schematic / step"};
        foreach(var net in n.Devices.SelectMany(d=>new[]{d.A,d.B}).Distinct().Order(StringComparer.Ordinal))
            if (!nodes.ContainsKey(net)) nodes[net]="n"+nodes.Count;
        if (nodes.Count>66 || n.Devices.Length>256) throw new DomainError("MODEL_LIMIT","Maximum 64 unknown nodes and 256 devices.");
        foreach(string g in grounds.Where(g=>g!=n.Ground))
        {
            string datum=$"Vref{nodes[g]} {nodes[g]} 0 0";
            dc.Add(datum);tr.Add(datum);
        }
        string vin=nodes.Values.FirstOrDefault(name=>name!="0")??"0";
        foreach(var d in n.Devices)
        {
            var type=d.Model switch { "step" or "supply"=>"V","bjt" or "mosfet" or "regulator" or "diode" or "photo" or "opamp" or "comparator" or "scr" or "timer" or "digital"=>"B","capacitor"=>"C","resistor"=>"R",_=>throw new DomainError("MODEL_MISSING",d.Id) };
            bool cc=d.Model=="supply" && n.Power!.Any(r=>r.Id==d.Id && r.Mode=="CC");
            if(cc)type="I";
            var name=type+(symbols.Count+1);
            symbols.Add(name,d.Id);
            string value=d.Value.ToString(CultureInfo.InvariantCulture)+(type=="C" ? "u":"");
            string start=$"{name} {nodes[d.A]} {nodes[d.B]} ";
            if(cc)
            {
                start=$"{name} {nodes[d.B]} {nodes[d.A]} ";
                value=d.Limit!.Value.ToString(CultureInfo.InvariantCulture);
            }
            if(type=="B")
            {
                string v=$"v({nodes[d.A]},{nodes[d.B]})";
                string F(double x)=>x.ToString("G12",CultureInfo.InvariantCulture);
                var curve=d.Law();
                if(d.Control is {} control)
                {
                    string? neg=null;
                    string input=nodes.TryGetValue(control.Positive,out var pos) && nodes.TryGetValue(control.Negative,out neg)?
                        $"v({pos},{neg})":"0";
                    string rail=control.Rail!=null?$"v({nodes[control.Rail]},{nodes[d.B]})":"0";
                    string over=$"max(0,{input}-{value})",x=$"min({v},{over})";
                    string sat=$"max(0,{x})";
                    if(d.Model=="regulator" && input!="0")
                        start=control.Positive==d.A?$"{name} {neg} {nodes[d.B]} ":$"{name} {nodes[d.A]} {pos} ";
                    value=d.Model switch
                    {
                        "regulator"=>$"I=({input}>{F((double)(d.Limit??2))} ? ({v}-min({value},{input}-{F((double)(d.Limit??2))}))/{F(curve.Ohms)} : {v}*1e-9)",
                        "bjt"=>$"I={v}*1e-9+max(0,min(({v}-{F(d.Stage!.Offset)})/{F(curve.Ohms)},{F(d.Stage.Gain)}*({input}-{F(d.Stage.Knee)})))",
                        "mosfet"=>$"I={v}*1e-9+({over}*{x}-0.5*{sat}*{sat})/{F(curve.Ohms*(10-(double)d.Value))}",
                        "photo"=>$"I={v}*1e-9+min({v}/50,{value}*max(0,{input}-1.05)/5)",
                        "comparator"=>$"I=({rail}<1.5 ? {v}*1e-9 : ({input}<0 ? {v}*0.08 : {(d.Value>0?"("+v+"-"+rail+")/50":v+"*1e-9")}))",
                        "opamp"=>$"I=({rail}>1.505 ? ({v}-min({rail}-{F((double)(d.Limit??1.5m))},max(0.005,{input}*{value})))/50 : {v}*1e-9)",
                        _=>"* Stateful SCR requires the built-in solver"
                    };
                    if(d.Model=="opamp" || d.Model=="comparator" && d.Value>0)
                    {
                        string drain=$"{name}rail {nodes[control.Rail!]} {nodes[d.B]} I=max(0,-({value[2..]}))";
                        dc.Add(drain);tr.Add(drain);
                    }
                    if(d.Model is "timer" or "digital"){dc.Add("* Timer requires the built-in transient solver");tr.Add(dc[^1]);continue;}
                    if(d.Model=="scr"){dc.Add(value);tr.Add(value);continue;}
                }
                else
                {
                    value=$"I={v}*1e-9+max(0,{v}-{value})/{F(curve.Ohms)}";
                    if(curve.Reverse>0)value+=$"-max(0,-{v}-{F(curve.Reverse)})/{F(curve.ReverseOhms)}";
                }
            }
            dc.Add(start+value);
            if(d.Model=="step")
                value=repeatHz==0?$"PULSE(0 {value} 0 1u 1u 100m 200m)":
                    $"PULSE(0 {value} 0 1u 1u {500000/repeatHz-1}u {1000000/repeatHz}u)";
            tr.Add(start+value);
        }
        string V(string pin) => nodes[pin]=="0" ? $"(0*v({vin}))" : $"v({nodes[pin]})";
        string Finish(List<string> lines,string run)
        {
            var active=Network.Channels.Where(ch=>n.Signal(ch)!=null).ToArray();
            string Column(string name)=>"chan_"+name.ToLowerInvariant();
            lines.AddRange([".control","set wr_singlescale","set numdgt=15",run]);
            foreach(var ch in active)lines.Add($"let {Column(ch)} = {V(n.Signal(ch)!)} - {V(n.Reference!)}");
            lines.AddRange(["wrdata samples.txt "+string.Join(" ",active.Select(Column)),"quit",".endc",".end",""]);
            return string.Join('\n',lines);
        }
        return new(Finish(dc,"op"),Finish(tr,repeatHz==0?"tran 10u 50.01m 0 10u":"tran 10u 200m 0 10u"),symbols,nodes);
    }

    public static async Task<Measurement> RunAsync(Guid project,long revision,Circuit c,bool spice=false,
        double? threshold=null,CancellationToken cancel=default,bool physical=false,int repeatHz=0)
    {
        cancel.ThrowIfCancellationRequested();
        var n=physical?LinkedCircuit.Physical(c):Network.Resolve(c);
        var plan=Compile(n,repeatHz);
        if(repeatHz!=0 && !spice)throw new DomainError("USE_LIVE_SCOPE");
        bool regulated=n.Devices.Any(d=>d.Model=="supply");
        var stimulus=n.Devices.FirstOrDefault(d=>d.Model=="step");
        bool timed=n.Devices.Any(d=>d.Timer!=null || d.Bus!=null);
        if(spice && timed)throw new DomainError("SPICE_TIMER","Use Live or F5 for the timer and clocked logic models.");
        if(spice && n.Devices.Any(d=>d.Model=="scr"))
            throw new DomainError("SPICE_SCR","Use F5 or Live for the SCR holding-current model.");
        if(spice && regulated && stimulus!=null)
            throw new DomainError("SPICE_COMPLIANCE","F6 checks a steady supply operating point. Use F5 for a combined DC and step run.");
        if(spice && plan.Nodes.Count<2)
            throw new DomainError("SPICE_NO_NODE","Separate shorted terminals to verify with ngspice.");
        var board=physical?c.Board:null;
        Trace? solved=null;
        if(!spice || n.Rated!=null || board?.Seats.Values.Any(p=>p.Package!=null)==true)
            solved=await Task.Run(()=>Linear.Solve(n,cancel,board),cancel).ConfigureAwait(false);
        var trace=spice ? await Independent(plan,n,cancel).ConfigureAwait(false) : solved!;
        var first=Network.Channels.First(ch=>trace.Values(ch).Length>0);
        var gate=threshold ?? (stimulus!=null?(double)stimulus.Value:trace.Dc(first)!.Value)/2;
        var trigger=trace.Crossing(first,gate);
        var t63=timed || trace.B.Length==0?null:trace.Crossing(false,trace.B[0]+(trace.DcB-trace.B[0])*(1-Math.Exp(-1)),trace.DcB>=trace.B[0]);
        var s=c.Drawing;
        return new(project,revision,spice?repeatHz==0?"ngspice":$"ngspice {repeatHz} Hz":timed?"Timer":regulated?stimulus==null?"DC":"DC+step":"RC",
            (physical?LinkedCircuit.Label(c,"A"):s.ChannelA)??"",(physical?LinkedCircuit.Label(c,"B"):s.ChannelB)??"",
            physical?LinkedCircuit.Label(c,"Ref")!:s.Reference!,plan,trace,gate,trigger,
            t63>=trigger ? t63-trigger : null,physical?"assembly":"drawing",n.Power){ChannelC=physical?LinkedCircuit.Label(c,"C"):s.ChannelC,ProbeIssues=n.ProbeIssues,StepVolts=stimulus?.Value,LinkedBoards=physical && c.Boards?.Linked==true};
    }

    private static async Task<Trace> Independent(Plan plan,Network network,CancellationToken token)
    {
        var active=Network.Channels.Where(ch=>network.Signal(ch)!=null).ToArray();
        async Task<double[][]> Read(string deck)
        {
            var result=await Transient.Execute(deck,TimeSpan.FromSeconds(12),token,"ngspice").ConfigureAwait(false);
            if (result.Data==null) throw new InvalidDataException(result.Log);
            var rows=result.Data.Split('\n',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line=>line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)
                    .Select(t=>double.Parse(t,CultureInfo.InvariantCulture)).ToArray()).ToArray();
            if (rows.Length==0 || rows.Any(r=>r.Length!=active.Length+1 || r.Any(x=>!double.IsFinite(x))))
                throw new InvalidDataException(result.Log);
            return rows;
        }
        try
        {
            var dc=(await Read(plan.OperatingPoint))[0];
            var data=await Read(plan.Transient);
            if (data.Length<2 || data[^1][0]<.050) throw new InvalidDataException("Incomplete transient");
            int Column(string name)=>Array.IndexOf(active,name)+1;
            double[] Samples(string name)=>Column(name)==0?[]:data.Select(row=>row[Column(name)]).ToArray();
            double? Dc(string name)=>Column(name)==0?null:dc[Column(name)];
            return new(data.Select(r=>r[0]*1000).ToArray(),Samples("A"),Samples("B"),Dc("A")??0,Dc("B")??0)
                {C=Samples("C"),DcC=Dc("C")};
        }
        catch (System.ComponentModel.Win32Exception) { throw new DomainError("SPICE_UNAVAILABLE","Install ngspice on PATH or use RC."); }
        catch (Exception e) when (e is InvalidDataException or FormatException or IOException or TimeoutException)
        {
            var targets=plan.Symbols.Where(p=>e.Message.Contains(p.Key,StringComparison.OrdinalIgnoreCase)).Select(p=>p.Value).ToArray();
            throw new DomainError("SOLVER_FAILED",string.Join(", ",targets.Length>0 ? targets : plan.Symbols.Values.ToArray())+
                " · Check component values, grounding and the solver installation.");
        }
    }
}
