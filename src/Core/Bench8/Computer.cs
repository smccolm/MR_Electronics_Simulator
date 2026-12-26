namespace Workshop.Core.Bench8;

public record Blueprint(Wiring Hardware,Rom Program,ByteInfo? Compiled=null,OsImage? Os=null)
{
    public string SourceText()=>Compiled?.Source??Program.Source;
}
public record RunState(Blueprint Board,int Edge=0,int Cursor=0,string Keys="",string Stop="RESET",Delivery[]? Arrivals=null);
public record Slot(int Number,RunState Run);
public record Workspace(string Source,RunState Live,Diagnostic? Error,string Language,string Profile);
public record Page(string Source,RunState Live,Slot[] Slots,Diagnostic? Error=null,string Language="asm",string Profile="learn",
    Workspace? Suspended=null)
{
    public Workspace Suspend()=>Suspended??new(Source,Live,Error,Language,Profile);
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
        return new Clock(run.Board,run.Keys,run.Arrivals).Read(run,bit,outputBit??bit);
    }

    private static Page Enqueue(Page page,string? text)
    {
        var run=page.Live;
        if(text is not {Length:>0 and <=64} || run.Keys.Length+text.Length>256 ||
           text.Any(ch=>ch>126 || ch<32 && ch!='\n'))throw new DomainError("KEY_LIMIT");
        Delivery[]? arrivals=run.Board.Program.Revision==2?
            [..run.Arrivals??[],new(run.Edge,run.Keys.Length+text.Length)]:null;
        return page with {Live=run with {Keys=run.Keys+text,Arrivals=arrivals,
            Stop=run.Stop=="WAIT_KEY"?"PAUSED":run.Stop}};
    }

    private static Page Start(Page page)
    {
        var run=page.Live;
        var sim=new Clock(run.Board,run.Keys,run.Arrivals);
        sim.Advance(MaxEdges);
        return page with {Live=run with {Edge=sim.Edge,Cursor=sim.Edge,Stop=sim.Stop}};
    }

    public static Page Apply(Circuit circuit,Command command)
    {
        var page=circuit.Computer??New(circuit);
        var run=page.Live;
        var board=run.Board;
        Page WithBoard(Blueprint next)=>page with {Live=new(next)};
        if(board.Os!=null && command.Action is "save" or "build" or "compile" or "example" or "boot")
            throw new DomainError("OS_ACTIVE","Recover the suspended workspace first.");
        switch(command.Action)
        {
            case "boot":
            {
                string? client=command.Source??(page.Language=="byte"?page.Source:null);
                var link=BenchOs.Link(client,command.Profile??page.Profile);
                if(link.Error is {} problem)throw new DomainError(problem.Code,$"Line {problem.Line}, column {problem.Column}. {problem.Detail}");
                var os=new Blueprint(board.Hardware,link.Program!,Os:link.Image);
                return Start(new Page(os.Program.Source,new(os),page.Slots,Language:"os",Suspended:page.Suspend()));
            }
            case "recover":
                var previous=page.Suspended??throw new DomainError("OS_INACTIVE");
                return new(previous.Source,previous.Live,page.Slots,previous.Error,previous.Language,previous.Profile);
            case "reboot":
                if(board.Os==null)throw new DomainError("OS_INACTIVE");
                return Start(WithBoard(board));
            case "launch":
            {
                var os=board.Os??throw new DomainError("OS_INACTIVE");
                var program=os.Programs.FirstOrDefault(p=>p.Name==command.Name)??throw new DomainError("OS_PROGRAM");
                if(Inspect(page).System?.Prompt!=true)throw new DomainError("OS_BUSY","Return to the prompt or reboot.");
                return Start(Enqueue(page,program.Key+(command.Text??"")));
            }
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
                var mapping=board.Os?.Client??board.Compiled;
                if(page.Dirty || mapping==null)throw new DomainError("COMPILE_FIRST");
                int address=mapping.Resolve(command.Line??0,command.Column);
                return page with {Live=new Clock(board,run.Keys,run.Arrivals).Seek(run,address)};
            case "reset":return WithBoard(board);
            case "adder":
                return WithBoard(board with {Hardware=Wiring.Bind(circuit,command.Name,board.Hardware.Open)});
            case "wire":
                return WithBoard(board with {Hardware=board.Hardware.Connect(command.Bit??0,command.Enabled)});
            case "keys":return Enqueue(page,command.Text);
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
                if(saved.Run.Board.Os!=null)
                    return new(saved.Run.Board.Program.Source,saved.Run,page.Slots,Language:"os",Suspended:page.Suspend());
                if(board.Os!=null)throw new DomainError("OS_ACTIVE","Recover before loading an assembly or Byte slot.");
                var compiled=saved.Run.Board.Compiled;
                return new(saved.Run.Board.SourceText(),saved.Run,page.Slots,null,
                    compiled==null?"asm":"byte",compiled?.Profile??"learn");
            case "clock":case "cycle":case "step":case "run":
                int count=command.Count??(command.Action=="run"?128:1);
                if(count is <1 or >MaxInstructions || run.Edge>=MaxEdges)throw new DomainError("STEP_RANGE");
                int stride=command.Action switch{"clock"=>1,"cycle"=>2,_=>4};
                int target=Math.Min(MaxEdges,(run.Edge/stride+count)*stride);
                var sim=new Clock(board,run.Keys,run.Arrivals);
                sim.Advance(target);
                return page with {Live=run with {Edge=sim.Edge,Cursor=sim.Edge,Stop=sim.Stop}};
            default:throw new DomainError("COMPUTER_ACTION");
        }
    }
}
