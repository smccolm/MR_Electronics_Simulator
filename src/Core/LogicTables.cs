namespace Workshop.Core;

public record LogicRow(string Inputs,string Before,string Outputs,string After,string? Probe,string? Intermediate);
public record LogicTable(string[] Inputs,string[] Outputs,string[] Memory,string? Clock,string? Probe,
    int Total,int Start,LogicRow[] Rows);
public static class LogicTables
{
    public static LogicTable Generate(Circuit c,string module,string? probe=null,int start=0,int length=64,
        CancellationToken token=default)
    {
        var net=LogicDesign.Flatten(c,module);
        if(probe!=null && !net.Nets.Contains(probe))throw new DomainError("LOGIC_PROBE",probe);
        var memory=net.Memory;
        bool edge=net.Gates.Any(g=>g.Type=="Dff");
        if(edge && net.Gates.Any(g=>g.Type=="Dff" && g.Inputs[1]!="CLK"))
            throw new DomainError("TABLE_CLOCK","Use a single CLK port or supply explicit vectors.");
        string? clock=edge?"CLK":null;
        var ports=net.Root.Inputs.Where(p=>p!=clock).ToArray();
        if((edge && !net.Root.Inputs.Contains("CLK")) || ports.Length+memory.Length>10)
            throw new DomainError("TABLE_LIMIT","At most ten variable and state bits. Use test vectors instead.");
        int total=1<<(ports.Length+memory.Length);
        if(start<0 || start>=total || length is <1 or >256)throw new DomainError("TABLE_PAGE");
        var rows=new List<LogicRow>();
        for(int i=start;i<Math.Min(start+length,total);i++)
        {
            string word=LogicDesign.Binary(i,ports.Length+memory.Length);
            string state=word[..memory.Length],inputs=word[memory.Length..];
            string Bits(char level)=>new(net.Root.Inputs.Select(p=>p==clock?level:inputs[Array.IndexOf(ports,p)]).ToArray());
            LogicVector[] vectors=edge?[new(0,Bits('0')),new(10,Bits('1'))]:[new(0,inputs)];
            var trace=DigitalEngine.Simulate(net,new(module,vectors,false,2,state),token);
            if(!trace.Complete)throw new DomainError("UNSTABLE_TABLE","Use the event trace to examine feedback.");
            var end=trace.Samples[^1];
            string? intermediate=module=="Xor"?new string("PQR".Select(p=>trace.Final[p.ToString()]).ToArray()):null;
            rows.Add(new(inputs,state,end.Outputs,end.State,probe==null?null:trace.Final[probe].ToString(),intermediate));
        }
        return new(ports,net.Root.Outputs,memory,clock,probe,total,start,[..rows]);
    }

    public static string[] Equations(LogicNetlist net)=>net.Gates.Select(g=>
    {
        string a=g.Inputs[0],b=g.Inputs.Length<2?"":g.Inputs[1];
        string expression=g.Type switch
        {
            "And"=>a+" & "+b,"Or"=>a+" | "+b,"Nand"=>"!("+a+" & "+b+")",
            "Nor"=>"!("+a+" | "+b+")","Not"=>"!"+a,"Xor2"=>a+" ^ "+b,"Buf"=>a,
            "Mux"=>g.Inputs[2]+" ? "+b+" : "+a,"Tri"=>b+" ? "+a+" : Z",
            "Dff"=>a+" on rising "+b,"Dlatch"=>a+" while "+b+" = 1",_=>g.Type
        };
        return g.Output+" = "+expression;
    }).ToArray();
}
