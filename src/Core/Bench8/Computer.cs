namespace Workshop.Core.Bench8;

public record Blueprint(Wiring Hardware,Rom Program,ByteInfo? Compiled=null)
{
    public string SourceText()=>Compiled?.Source??Program.Source;
}
public record RunState(Blueprint Board,int Edge=0,int Cursor=0,string Keys="",string Stop="RESET");
public record Slot(int Number,RunState Run);
public record Page(string Source,RunState Live,Slot[] Slots,Diagnostic? Error=null,string Language="asm",string Profile="learn")
{
    public bool Dirty=>Source!=Live.Board.SourceText() || (Language=="byte")!=(Live.Board.Compiled!=null)
        || Profile!=(Live.Board.Compiled?.Profile??"learn");
}
public record Command(string Action,string? Source=null,string? Name=null,int? Count=null,int? Bit=null,
    bool? Enabled=null,int? Edge=null,string? Text=null,int? Slot=null,
    string? Language=null,string? Profile=null,int? Line=null,int? Column=null);

public static class Computer
{
    public const int MaxInstructions=4096,MaxEdges=MaxInstructions*4;
    public static Page New(Circuit c)
    {
        var source=Programs.Get("Carry");
        return new(source,new(new(Wiring.Bind(c,"Full"),Assembler.Build(source).Image!)),[]);
    }

    public static Capture Inspect(Page page,int bit=4,int? outputBit=null)
    {
        if(bit is <0 or >7 || outputBit is <0 or >7)throw new DomainError("BIT_RANGE");
        var run=page.Live;
        return new Clock(run.Board,run.Keys).Read(run,bit,outputBit??bit);
    }

    public static Page Apply(Circuit circuit,Command command)
    {
        var page=circuit.Computer??New(circuit);
        var run=page.Live;
        var board=run.Board;
        Page WithBoard(Blueprint next)=>page with {Live=new(next)};
        switch(command.Action)
        {
            case "save":case "example":case "build":case "compile":
                string language=command.Action=="compile"?"byte":command.Language??(command.Action=="example"?"asm":page.Language);
                if(language is not ("asm" or "byte"))throw new DomainError("COMPUTER_LANGUAGE");
                string profile=language=="byte"?ByteCompiler.Profile(command.Profile??page.Profile):"learn";
                var source=command.Action=="example"?
                    (language=="byte"?ByteCompiler.Example(command.Name):Programs.Get(command.Name)):
                    Assembler.Check(command.Source??(command.Action=="save"?null:page.Source));
                var draft=page with {Source=source,Language=language,Profile=profile,Error=null};
                if(command.Action=="save")return draft;
                if(language=="byte")
                {
                    var built=ByteCompiler.Compile(source,profile);
                    return built.Program==null?draft with {Error=built.Error}:
                        draft with {Live=new(new(board.Hardware,built.Program,built.Info))};
                }
                var result=Assembler.Build(source);
                return result.Image==null?draft with {Error=result.Error}:
                    draft with {Live=new(new(board.Hardware,result.Image))};
            case "seek":
                if(page.Dirty || board.Compiled==null)throw new DomainError("COMPILE_FIRST");
                int address=board.Compiled.Resolve(command.Line??0,command.Column);
                return page with {Live=new Clock(board,run.Keys).Seek(run,address)};
            case "reset":return WithBoard(board);
            case "adder":
                return WithBoard(board with {Hardware=Wiring.Bind(circuit,command.Name,board.Hardware.Open)});
            case "wire":
                return WithBoard(board with {Hardware=board.Hardware.Connect(command.Bit??0,command.Enabled)});
            case "keys":
                if(command.Text is not {Length:>0 and <=64} text || run.Keys.Length+text.Length>256 ||
                   text.Any(ch=>ch>126 || ch<32 && ch!='\n'))throw new DomainError("KEY_LIMIT");
                return page with {Live=run with {Keys=run.Keys+text,
                    Stop=run.Stop=="WAIT_KEY"?"PAUSED":run.Stop}};
            case "cursor":
                if(command.Edge is not int at || at<0 || at>run.Edge)throw new DomainError("EDGE_RANGE");
                return page with {Live=run with {Cursor=at}};
            case "store":case "recall":
                if(command.Slot is not (>=1 and <=3))throw new DomainError("SLOT_RANGE");
                int number=command.Slot.Value;
                if(command.Action=="store")
                {
                    if(page.Dirty)throw new DomainError("BUILD_FIRST");
                    var slots=page.Slots.Where(s=>s.Number!=number).Append(new(number,run)).OrderBy(s=>s.Number);
                    return page with {Slots=[..slots]};
                }
                var saved=page.Slots.FirstOrDefault(s=>s.Number==number)??throw new DomainError("EMPTY_SLOT");
                var compiled=saved.Run.Board.Compiled;
                return new(saved.Run.Board.SourceText(),saved.Run,page.Slots,null,
                    compiled==null?"asm":"byte",compiled?.Profile??"learn");
            case "clock":case "cycle":case "step":case "run":
                int count=command.Count??(command.Action=="run"?128:1);
                if(count is <1 or >MaxInstructions || run.Edge>=MaxEdges)throw new DomainError("STEP_RANGE");
                int stride=command.Action switch{"clock"=>1,"cycle"=>2,_=>4};
                int target=Math.Min(MaxEdges,(run.Edge/stride+count)*stride);
                var sim=new Clock(board,run.Keys);
                sim.Advance(target);
                return page with {Live=run with {Edge=sim.Edge,Cursor=sim.Edge,Stop=sim.Stop}};
            default:throw new DomainError("COMPUTER_ACTION");
        }
    }
}
