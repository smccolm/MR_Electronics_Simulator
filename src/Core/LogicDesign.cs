using System.Collections.Immutable;

namespace Workshop.Core;

// Ports are positional, inputs first. All internal names are local to one
// instance. A drive vector changes the entire input word at one simulation tick.
public record LogicCell(string Id,string Type,string[] Pins);
public record LogicBlock(string Name,string[] Inputs,string[] Outputs,LogicCell[] Cells,string? Formula=null);
public record LogicVector(long Ns,string Bits,string? Expect=null);
public record LogicPage(string Module="Xor",LogicVector[]? Vectors=null,bool Timed=true,int DelayNs=2,
    string? Initial=null,string? Probe=null);
public record LogicGate(string Path,string Type,string[] Inputs,string Output);
public record LogicNetlist(LogicBlock Root,LogicGate[] Gates,string[] Nets,string[] Memory,string[] Ports,
    SortedDictionary<string,string[]> PinMap);

public static class LogicDesign
{
    private static readonly Dictionary<string,int> Arity=new(StringComparer.Ordinal)
    {
        ["Not"]=1,["Buf"]=1,["And"]=2,["Or"]=2,["Nand"]=2,["Nor"]=2,["Xor2"]=2,
        ["Tri"]=2,["Dff"]=2,["Dlatch"]=2,["Mux"]=3
    };
    public static readonly string[] Kits=["Xor","Half","Full","Latch","FlipFlop","Counter","Register","Drivers","Floating","Loop"];
    public const int MaxVectors=256;
    private static LogicCell C(string id,string type,params string[] pins)=>new(id,type,pins);

    private static LogicBlock Storage(string name)
    {
        bool counter=name=="Counter";
        var list=new List<LogicCell>();
        for(int n=3;n>=0;n--)
        {
            string q="Q"+n;
            if(counter)
            {
                string carry="EN";
                for(int bit=0;bit<n;bit++)
                {
                    string next=$"C{n}_{bit}";
                    list.Add(C("G"+next,"And",carry,"Q"+bit,next));carry=next;
                }
                list.Add(C("T"+n,"Xor2",q,carry,"N"+n));
            }
            else list.Add(C("L"+n,"Mux",q,"D"+n,"EN","N"+n));
            list.Add(C("F"+n,"Dff","N"+n,"CLK",q));
        }
        return new(name,counter?["EN","CLK"]:["D3","D2","D1","D0","EN","CLK"],["Q3","Q2","Q1","Q0"],[..list]);
    }

    public static LogicBlock Module(Circuit c,string name)
    {
        Circuit.Key(name);
        if(c.LogicLibrary.TryGetValue(name,out var user))return user;
        return name switch
        {
            "Xor"=>new(name,["A","B"],["Y"],[
                C("U1A","Nand","A","B","P"), C("U1B","Nand","A","P","Q"),
                C("U1C","Nand","P","B","R"), C("U1D","Nand","Q","R","Y")],"A ^ B"),
            "Half"=>new(name,["A","B"],["S","C"],[
                C("X","Xor","A","B","S"), C("Carry","And","A","B","C")]),
            "Full"=>new(name,["A","B","Cin"],["S","Cout"],[
                C("H1","Half","A","B","T","C1"), C("H2","Half","T","Cin","S","C2"),
                C("Merge","Or","C1","C2","Cout")]),
            "Latch"=>new(name,["D","EN"],["Q"],[C("L","Dlatch","D","EN","Q")]),
            "FlipFlop"=>new(name,["D","CLK"],["Q"],[C("F","Dff","D","CLK","Q")]),
            "Counter" or "Register"=>Storage(name),
            "Drivers"=>new(name,["A","EA","B","EB"],["Y"],[
                C("T1","Tri","A","EA","Y"),C("T2","Tri","B","EB","Y")]),
            "Floating"=>new(name,["A"],["Y"],[C("U","And","A","Loose","Y")]),
            "Loop"=>new(name,["EN"],["Y"],[C("Ring","Nand","EN","Y","Y")]),
            _=>throw new DomainError("LOGIC_MODULE",name)
        };
    }

    public static LogicNetlist Flatten(Circuit c,string name)
    {
        var root=Module(c,name);
        var nets=new SortedSet<string>(StringComparer.Ordinal);
        var memory=new List<string>();
        var gates=new List<LogicGate>();
        var stack=new HashSet<string>(StringComparer.Ordinal);
        int instances=0;
        void Expand(LogicBlock block,string prefix,Dictionary<string,string> ports)
        {
            if(!stack.Add(block.Name))throw new DomainError("LOGIC_RECURSION",block.Name);
            if(++instances>256 || stack.Count>12 || prefix.Length>240)throw new DomainError("LOGIC_DEPTH");
            var ids=new HashSet<string>();
            string Net(string x)=>x is "0" or "1"?x:ports.GetValueOrDefault(Circuit.Key(x),prefix+x);
            foreach(var cell in block.Cells)
            {
                if(cell==null || cell.Pins==null || cell.Pins.Length>24 || !ids.Add(Circuit.Key(cell.Id)))
                    throw new DomainError("INVALID_CELL",block.Name);
                Circuit.Key(cell.Type);
                string path=prefix+cell.Id;
                var pins=cell.Pins.Select(Net).ToArray();
                if(Arity.TryGetValue(cell.Type,out int count))
                {
                    if(pins.Length!=count+1)throw new DomainError("PIN_COUNT",path);
                    string output=pins[^1];
                    if(output is "0" or "1" || root.Inputs.Contains(output))throw new DomainError("OUTPUT_BINDING",path);
                    gates.Add(new(path,cell.Type,pins[..^1],output));
                    if(gates.Count>128)throw new DomainError("GATE_LIMIT");
                    if(cell.Type is "Dff" or "Dlatch")memory.Add(path);
                    nets.UnionWith(pins);
                }
                else
                {
                    var child=Module(c,cell.Type);
                    string[] names=[..child.Inputs,..child.Outputs];
                    if(pins.Length!=names.Length)throw new DomainError("PIN_COUNT",path);
                    Expand(child,path+"/",names.Zip(pins).ToDictionary(p=>p.First,p=>p.Second));
                }
            }
            stack.Remove(block.Name);
        }
        string[] ports=[..root.Inputs,..root.Outputs];
        nets.UnionWith(ports);
        Expand(root,"",ports.ToDictionary(p=>p));
        if(memory.Count>16 || nets.Count>256)throw new DomainError("LOGIC_SIZE");
        var map=new SortedDictionary<string,string[]>(StringComparer.Ordinal);
        if(name=="Xor")
        {
            map["A"]=["1","4"];map["B"]=["2","10"];map["P"]=["3","5","9"];
            map["Q"]=["6","12"];map["R"]=["8","13"];map["Y"]=["11"];
        }
        return new(root,[..gates],[..nets],[..memory],ports,map);
    }

    public static string Binary(int n,int width)=>width==0?"":Convert.ToString(n,2).PadLeft(width,'0');
    public static LogicPage Demo(Circuit c,string module)
    {
        var net=Flatten(c,module);int w=net.Root.Inputs.Length;
        string[] patterns=module switch
        {
            "Xor"=>["00","01","11","10","00","11"],
            "Latch"=>["00","10","11","10","00","01"],
            "FlipFlop"=>["00","10","11","01","00","01","00"],
            "Drivers"=>["0000","0100","0111","0011","0000"],
            "Floating"=>["0","1"],"Loop"=>["0","1"],
            "Counter"=>Enumerable.Range(0,17).Select(i=>i%2==0?"10":"11").ToArray(),
            "Register"=>["000000","101010","101011","101010","001100","001101","001100","001110","001111","001110"],
            _=>Enumerable.Range(0,Math.Min(16,1<<w)).Select(i=>Binary(i,w)).ToArray()
        };
        return new(module,patterns.Select((p,i)=>new LogicVector(i*40,p)).ToArray(),module!="Loop",2,
            net.Memory.Length==0?null:new string('0',net.Memory.Length),net.Root.Outputs[0]);
    }

    public static LogicPage Validate(Circuit c,LogicPage page)
    {
        var net=Flatten(c,page.Module);
        var vectors=page.Vectors??Demo(c,page.Module).Vectors!;
        if(vectors.Length is <1 or >MaxVectors || page.DelayNs is <1 or >1000)throw new DomainError("LOGIC_LIMIT");
        static bool Word(string? value,int count)=>value?.Length==count && value.All(x=>x is '0' or '1' or 'X' or 'Z');
        long previous=-1;
        foreach(var row in vectors)
        {
            if(row==null || row.Ns<=previous || row.Ns>1000000000000 || previous<0 && row.Ns!=0 ||
                !Word(row.Bits,net.Root.Inputs.Length) || row.Expect!=null && !Word(row.Expect,net.Root.Outputs.Length))
                throw new DomainError("INVALID_VECTOR","Start at 0 ns, increase times and supply one 0, 1, X or Z per pin.");
            previous=row.Ns;
        }
        var initial=page.Initial??new string(page.Vectors==null?'0':'X',net.Memory.Length);
        if(!Word(initial,net.Memory.Length) || initial.Contains('Z'))throw new DomainError("INITIAL_STATE");
        if(page.Probe!=null && !net.Nets.Contains(page.Probe))throw new DomainError("LOGIC_PROBE",page.Probe);
        return page with {Vectors=vectors,Initial=initial};
    }

    public static Circuit Apply(Circuit c,Edit e)
    {
        if(e.Kind==Change.Logic)return c with {Digital=Validate(c,e.Logic??throw new DomainError("LOGIC_REQUIRED"))};
        if(Kits.Contains(e.Target) || Arity.ContainsKey(e.Target) || c.LogicLibrary.ContainsKey(e.Target))
            throw new DomainError("ID_TAKEN",e.Target);
        var b=e.Block??Expression(e.Target,e.Text??"");
        if(b.Name!=e.Target || b.Inputs is not {Length:>=1 and <=12} || b.Outputs is not {Length:>=1 and <=12} ||
            b.Cells is not {Length:>=1 and <=128} || c.LogicLibrary.Count>=64)
            throw new DomainError("BLOCK_LIMIT");
        var fields=b.Inputs.Concat(b.Outputs).Select(p=>Circuit.Key(p)).ToArray();
        if(fields.Distinct().Count()!=fields.Length)throw new DomainError("DUPLICATE_PORT");
        if(e.Block!=null)b=b with {Formula=null};
        var result=c with {LogicLibrary=c.LogicLibrary.Add(e.Target,b)};
        Flatten(result,b.Name);
        return result;
    }

    // Compile a small Boolean grammar to the same primitive gates as hand-wired cells.
    public static LogicBlock Expression(string name,string text)
    {
        Circuit.Key(name);
        if(text.Length is <1 or >240 || text.Any(char.IsControl))throw new DomainError("INVALID_EXPRESSION");
        var inputs=new List<string>();var cells=new List<LogicCell>();
        int pos=0;
        char Peek(){while(pos<text.Length && text[pos]==' ')pos++;return pos==text.Length?'\0':text[pos];}
        string Gate(string type,params string[] args)
        {
            string wire="Tmp_"+cells.Count;
            cells.Add(new("G"+cells.Count,type,[..args,wire]));return wire;
        }
        string Parse(int priority)
        {
            string a;char ch=Peek();int first=pos;
            if(ch=='('){pos++;a=Parse(1);if(Peek()!=')')throw new DomainError("MISSING_PAREN");pos++;}
            else if(ch is '!' or '~'){pos++;a=Gate("Not",Parse(4));}
            else if(ch is '0' or '1'){pos++;a=ch.ToString();}
            else if(char.IsAsciiLetter(ch))
            {
                while(pos<text.Length && (char.IsAsciiLetterOrDigit(text[pos]) || text[pos]=='_'))pos++;
                a=Circuit.Key(text[first..pos]);
                if(a=="Y" || a.StartsWith("Tmp_",StringComparison.Ordinal))throw new DomainError("RESERVED_NET",a);
                if(!inputs.Contains(a))inputs.Add(a);
            }
            else throw new DomainError("INVALID_EXPRESSION","Expected a signal at "+pos);
            while(true)
            {
                char op=Peek();
                int rank=op switch{'&'=>3,'^'=>2,'|'=>1,_=>0};
                if(rank<priority)break;
                pos++;
                a=Gate(op=='&'?"And":op=='^'?"Xor2":"Or",a,Parse(rank+1));
            }
            return a;
        }
        string result=Parse(1);
        if(Peek()!='\0' || inputs.Count is <1 or >12)throw new DomainError("INVALID_EXPRESSION");
        if(cells.Count==0)cells.Add(new("G0","Buf",[result,"Y"]));
        else cells[^1].Pins[^1]="Y";
        return new(name,[..inputs],["Y"],[..cells],text);
    }
}
