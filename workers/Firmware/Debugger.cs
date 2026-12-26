namespace Workshop.Firmware;

public record Stimulus(int Tick,bool? Button=null,string? Text=null);
public record Controls(int Tick,int Cursor,string Stop,uint[] Breakpoints,Stimulus[] Inputs,
    bool Loopback=true,string Module="Xor",string Truth="0110")
{
    public static Controls Reset()=>new(0,0,"RESET",[],[]);
}
public record ProgramPage(SourceFiles Files,Binary? Active,BuildResult? Failed,Controls Control)
{
    public static ProgramPage New()=>new(Lessons.Example("Blink"),null,null,Controls.Reset());
    public bool Dirty=>Active?.Source.Hash!=Files.Hash;
    public string? ActiveHash=>Active?.Hash;
}

public record Command(string Action,SourceFiles? Files=null,string? Name=null,string? File=null,int? Line=null,
    uint? Address=null,int? Count=null,int? Tick=null,bool? Enabled=null,string? Text=null);

public static class Debugger
{
    public const int MaxTicks=8192;
    public const int MaxInputs=128;
    public static Capture Inspect(ProgramPage page,uint address=Board.Ram,int length=64)
    {
        var c=page.Control;
        var run=new Board(page.Active??throw new FirmwareError("BUILD_REQUIRED"),c);
        var result=run.Replay(c.Tick,false,c.Cursor,address,length);
        return result with {Stop=c.Stop};
    }

    private static ProgramPage Compile(ProgramPage page,SourceFiles source)
    {
        var result=Assembler.Build(source);
        if(result.Image==null)return page with {Files=source,Failed=result};
        var c=page.Control;
        var breaks=result.Image.Hash==page.Active?.Hash && result.Image.Source.Hash==page.Active.Source.Hash?
            c.Breakpoints:Array.Empty<uint>();
        return new(source,result.Image,null,Controls.Reset() with {Loopback=c.Loopback,
            Module=c.Module,Truth=c.Truth,Breakpoints=breaks});
    }

    public static ProgramPage Apply(ProgramPage page,Command command,string? truth=null)
    {
        var c=page.Control;
        ProgramPage Update(Controls next)=>page with {Control=next};
        Controls Rewind()=>c with {Tick=0,Cursor=0,Stop="RESET",Inputs=[]};
        switch(command.Action)
        {
            case "example":return page with {Files=Lessons.Example(command.Name??""),Failed=null};
            case "save":return page with {Files=(command.Files??throw new FirmwareError("FILES_REQUIRED")).Validate(),Failed=null};
            case "build":return Compile(page,command.Files??page.Files);
            case "reset":return Update(Rewind());
            case "loopback":return Update(Rewind() with {Loopback=command.Enabled??!c.Loopback});
            case "bind":
                if(truth==null || truth.Length!=4 || truth.Any(ch=>ch!='0' && ch!='1') || command.Name==null)
                    throw new FirmwareError("LOGIC_INTERFACE");
                return Update(Rewind() with {Module=command.Name,Truth=truth});
        }
        var image=page.Active??throw new FirmwareError("BUILD_REQUIRED");
        switch(command.Action)
        {
            case "step":case "run":
                int count=command.Action=="step"?1:command.Count??128;
                if(count is <1 or >MaxTicks || c.Tick==MaxTicks)throw new FirmwareError("TICK_RANGE");
                int to=Math.Min(MaxTicks,c.Tick+count);
                var capture=new Board(image,c).Replay(to,command.Action=="run",to,Board.Ram,1);
                return Update(c with {Tick=capture.Current.Tick,Cursor=capture.Current.Tick,Stop=capture.Stop});
            case "cursor":
                if(command.Tick==null || command.Tick<0 || command.Tick>c.Tick)throw new FirmwareError("TICK_RANGE");
                return Update(c with {Cursor=command.Tick.Value});
            case "break":
                uint address;
                if(command.Address is uint pc)
                {
                    if(pc<Assembler.Flash || pc-Assembler.Flash>=image.Code.Length || pc%4!=0)
                        throw new FirmwareError("BREAK_ADDRESS");
                    address=pc;
                }
                else
                {
                    int i=Array.FindIndex(image.Map,s=>s.File==(command.File??"main.s") && s.Line==command.Line);
                    if(i<0)throw new FirmwareError("NO_INSTRUCTION");
                    address=Assembler.Flash+(uint)i*4;
                }
                var stops=c.Breakpoints.ToHashSet();
                if(command.Enabled??!stops.Contains(address))stops.Add(address);else stops.Remove(address);
                if(stops.Count>64)throw new FirmwareError("BREAK_LIMIT");
                return Update(c with {Breakpoints=[..stops.Order()]});
            case "button":case "rx":
                if(c.Inputs.Length>=MaxInputs)throw new FirmwareError("INPUT_LIMIT");
                int when=command.Tick??c.Tick;
                if(when<c.Tick || when>MaxTicks || c.Inputs.Any(i=>i.Tick>when))throw new FirmwareError("INPUT_ORDER");
                Stimulus item;
                if(command.Action=="button")item=new(when,command.Enabled??throw new FirmwareError("BUTTON_LEVEL"));
                else
                {
                    if(command.Text is not {Length:>=1 and <=64} || command.Text.Any(ch=>ch>127))
                        throw new FirmwareError("SERIAL_INPUT");
                    item=new(when,Text:command.Text);
                }
                return Update(c with {Inputs=[..c.Inputs,item],Cursor=c.Tick});
            default:throw new FirmwareError("FIRMWARE_ACTION");
        }
    }
}
