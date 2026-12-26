using System.Text.Json;

namespace Workshop.Core.Bench8;

public record Row(int Sum,int Carry,string Nodes);
public record Slice(string Name,string[] Inputs,string[] Outputs,LogicGate[] Gates,Row[] Rows);
public record GateValue(string Path,string Type,string[] Inputs,string Output,string Levels,int Value);
public record Probe(int Bit,int Left,int Right,int Cin,int Sum,int Cout,bool Connected,GateValue[] Gates);
public record Arithmetic(int Sum,int Carries,int Generated);
public record Wiring(Slice Adder,int Open,string Hash)
{
    // Freeze a two-state evaluation of the actual M5 cells, including internal
    // nets. Reusing the eight possible rows avoids running an event queue per bit.
    private static Slice Compile(LogicNetlist net)
    {
        var root=net.Root;
        if(root.Inputs.Length!=3 || root.Outputs.Length!=2 || net.Memory.Length!=0 ||
           net.Gates.Any(g=>g.Type=="Tri") || net.Gates.Select(g=>g.Output).Distinct().Count()!=net.Gates.Length)
            throw new DomainError("ADDER_INTERFACE","Use three inputs, sum and carry outputs and single-driver combinational cells.");
        var order=new List<LogicGate>();
        var remaining=net.Gates.ToList();
        var defined=new HashSet<string>(root.Inputs){"0","1"};
        while(remaining.Count>0)
        {
            int index=remaining.FindIndex(g=>g.Inputs.All(defined.Contains));
            if(index<0)throw new DomainError("ADDER_UNDRIVEN_OR_LOOP");
            var gate=remaining[index];
            order.Add(gate);defined.Add(gate.Output);remaining.RemoveAt(index);
        }
        if(!root.Outputs.All(defined.Contains))throw new DomainError("ADDER_OUTPUT");
        Row Evaluate(int n)
        {
            var values=new Dictionary<string,char>{{"0",'0'},{"1",'1'}};
            for(int i=0;i<3;i++)values[root.Inputs[i]]=(char)('0'+((n>>(2-i))&1));
            foreach(var g in order)
            {
                char Pin(int i)=>i<g.Inputs.Length?values[g.Inputs[i]]:'X';
                values[g.Output]=DigitalEngine.Evaluate(g.Type,Pin(0),Pin(1),Pin(2));
            }
            return new(values[root.Outputs[0]]-'0',values[root.Outputs[1]]-'0',
                new string(order.Select(g=>values[g.Output]).ToArray()));
        }
        return new(root.Name,root.Inputs,root.Outputs,[..order],Enumerable.Range(0,8).Select(Evaluate).ToArray());
    }

    private static Slice Direct()
    {
        var cell=new LogicBlock("Direct",["A","B","Cin"],["S","Cout"],[
            new("Prop","Xor2",["A","B","T"]),new("Sum","Xor2",["T","Cin","S"]),
            new("Gen","And",["A","B","G"]),new("Pass","And",["T","Cin","P"]),
            new("Merge","Or",["G","P","Cout"])]);
        var c=Circuit.LabA().Apply(new(Change.DefineLogic,cell.Name,Block:cell));
        return Compile(LogicDesign.Flatten(c,cell.Name));
    }
    private static readonly Lazy<Slice> Standard=new(()=>Compile(LogicDesign.Flatten(Circuit.LabA(),"Full")));
    private static readonly Lazy<Slice> Compact=new(Direct);
    public static Wiring Bind(Circuit c,string? name,int open=0)=>Make(name switch
    {
        "Full"=>Standard.Value,
        "Direct"=>Compact.Value,
        null=>throw new DomainError("ADDER_REQUIRED"),
        _=>Compile(LogicDesign.Flatten(c,name))
    },open);

    private static Wiring Make(Slice adder,int open)=>new(adder,open,
        Assembler.Hash(JsonSerializer.SerializeToUtf8Bytes(new{Version="Bench-8/1",adder,open})));

    public Wiring Connect(int bit,bool? enabled)
    {
        if(bit is <1 or >7)throw new DomainError("CARRY_PIN");
        int mask=1<<bit;
        return Make(Adder,(enabled??(Open&mask)!=0)?Open&~mask:Open|mask);
    }

    public Arithmetic Add(int a,int b,int seed)
    {
        int sum=0,carries=seed,generated=0;
        for(int i=0;i<8;i++)
        {
            int select=4*((a>>i)&1)+2*((b>>i)&1)+((carries>>i)&1);
            var row=Adder.Rows[select];
            sum|=row.Sum<<i;
            int next=row.Carry<<(i+1);
            generated|=next;
            carries|=next&~Open;
        }
        return new(sum,carries,generated);
    }

    public Probe Inspect(int bit,int a,int b,int carries)
    {
        if(bit is <0 or >7)throw new DomainError("BIT_RANGE");
        int x=(a>>bit)&1,y=(b>>bit)&1,cin=(carries>>bit)&1;
        var row=Adder.Rows[4*x+2*y+cin];
        var names=new Dictionary<string,char>{{"0",'0'},{"1",'1'},
            {Adder.Inputs[0],(char)(48+x)},{Adder.Inputs[1],(char)(48+y)},{Adder.Inputs[2],(char)(48+cin)}};
        var signals=new List<GateValue>();
        for(int i=0;i<Adder.Gates.Length;i++)
        {
            var g=Adder.Gates[i];
            names[g.Output]=row.Nodes[i];
            signals.Add(new($"ALU/B{bit}/{g.Path}",g.Type,g.Inputs,g.Output,
                new string(g.Inputs.Select(pin=>names[pin]).ToArray()),row.Nodes[i]-'0'));
        }
        return new(bit,x,y,cin,row.Sum,row.Carry,(Open&(1<<bit))==0,[..signals]);
    }
}
