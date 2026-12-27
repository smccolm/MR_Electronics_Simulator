using System.Globalization;
using Workshop.Core;

namespace Workshop.Ngspice;

public sealed record Plan(string OperatingPoint,string Transient,
    SortedDictionary<string,string> Symbols,SortedDictionary<string,string> Nodes);

public sealed record Trace(double[] Ms,double[] A,double[] B,double DcA,double DcB)
{
    public double At(double ms,bool first=false)
    {
        var channel=first?A:B;
        if (ms<=Ms[0]) return channel[0];
        if (ms>=Ms[^1]) return channel[^1];
        int i=Array.BinarySearch(Ms,ms);
        if (i>=0) return channel[i];
        i=~i;
        return channel[i-1]+(channel[i]-channel[i-1])*(ms-Ms[i-1])/(Ms[i]-Ms[i-1]);
    }

    public double? Crossing(bool first,double level,bool rising=true)
    {
        var v=first?A:B;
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
    public decimal? StepVolts {get;init;}
    public bool? LinkedBoards {get;init;}
    public object Summary() => new { StepVolts,LinkedBoards,ProjectId,Revision,Engine,Target,ChannelA,ChannelB,Reference,
        Raw.DcA,Raw.DcB,Power,TriggerMs,Threshold,T63Ms,Frame,points=Raw.Ms.Length,
        samples=new[]{5,10,50}.Select(t=>new{ms=t,a=Raw.At(t,true),b=Raw.At(t)}),Plan };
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
            var type=d.Model switch { "step" or "supply"=>"V","diode"=>"B","capacitor"=>"C","resistor"=>"R",_=>throw new DomainError("MODEL_MISSING",d.Id) };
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
                value=$"I={v}*1e-9+max(0,{v}-{value})/10";
            }
            dc.Add(start+value);
            if(d.Model=="step")
                value=repeatHz==0?$"PULSE(0 {value} 0 1u 1u 100m 200m)":
                    $"PULSE(0 {value} 0 1u 1u {500000/repeatHz-1}u {1000000/repeatHz}u)";
            tr.Add(start+value);
        }
        string V(string pin) => nodes[pin]=="0" ? $"(0*v({vin}))" : $"v({nodes[pin]})";
        string Finish(List<string> lines,string run) => string.Join('\n',
            lines.Concat([".control","set wr_singlescale","set numdgt=15",run,
                $"let chan_a = {V(n.A!)} - {V(n.Reference!)}",
                $"let chan_b = {V(n.B!)} - {V(n.Reference!)}",
                "wrdata samples.txt chan_a chan_b","quit",".endc",".end",""]));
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
        if(spice && regulated && stimulus!=null)
            throw new DomainError("SPICE_COMPLIANCE","F6 checks a steady supply operating point. Use F5 for a combined DC and step run.");
        if(spice && plan.Nodes.Count<2)
            throw new DomainError("SPICE_NO_NODE","Separate shorted terminals to verify with ngspice.");
        var board=physical?c.Board:null;
        Trace? solved=null;
        if(!spice || n.Rated!=null || board?.Seats.Values.Any(p=>p.Package!=null)==true)
            solved=await Task.Run(()=>Linear.Solve(n,cancel,board),cancel).ConfigureAwait(false);
        var trace=spice ? await Independent(plan,cancel).ConfigureAwait(false) : solved!;
        var gate=threshold ?? (stimulus!=null?(double)stimulus.Value:trace.DcA)/2;
        var trigger=trace.Crossing(true,gate);
        var t63=trace.Crossing(false,trace.B[0]+(trace.DcB-trace.B[0])*(1-Math.Exp(-1)),trace.DcB>=trace.B[0]);
        var s=c.Drawing;
        return new(project,revision,spice?repeatHz==0?"ngspice":$"ngspice {repeatHz} Hz":regulated?stimulus==null?"DC":"DC+step":"RC",
            physical?LinkedCircuit.Label(c,"A")!:s.ChannelA!,physical?LinkedCircuit.Label(c,"B")!:s.ChannelB!,
            physical?LinkedCircuit.Label(c,"Ref")!:s.Reference!,plan,trace,gate,trigger,
            t63>=trigger ? t63-trigger : null,physical?"assembly":"drawing",n.Power){StepVolts=stimulus?.Value,LinkedBoards=physical && c.Boards?.Linked==true};
    }

    private static async Task<Trace> Independent(Plan plan,CancellationToken token)
    {
        async Task<double[][]> Read(string deck)
        {
            var result=await Transient.Execute(deck,TimeSpan.FromSeconds(12),token,"ngspice").ConfigureAwait(false);
            if (result.Data==null) throw new InvalidDataException(result.Log);
            var rows=result.Data.Split('\n',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line=>line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)
                    .Select(t=>double.Parse(t,CultureInfo.InvariantCulture)).ToArray()).ToArray();
            if (rows.Length==0 || rows.Any(r=>r.Length!=3 || r.Any(x=>!double.IsFinite(x))))
                throw new InvalidDataException(result.Log);
            return rows;
        }
        try
        {
            var dc=(await Read(plan.OperatingPoint))[0];
            var data=await Read(plan.Transient);
            if (data.Length<2 || data[^1][0]<.050) throw new InvalidDataException("Incomplete transient");
            return new(data.Select(r=>r[0]*1000).ToArray(),data.Select(r=>r[1]).ToArray(),
                data.Select(r=>r[2]).ToArray(),dc[1],dc[2]);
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
