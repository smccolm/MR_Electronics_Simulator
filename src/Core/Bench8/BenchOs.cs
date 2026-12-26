namespace Workshop.Core.Bench8;

public record OsEntry(string Name,string Key,int Address);
public record ServiceEvent(int Edge,string Kind,string Name,int Pc,int Target,int Depth,int A);
public record SystemTrace(bool Prompt,string Program,string AtCursor,int Ready,int[] Frames,
    ServiceEvent[] Events,int EventCount,WordSource? Source);
public record LinkResult(Rom? Program,OsImage? Image,Diagnostic? Error);
public record OsImage(string Version,string Target,OsEntry[] Programs,string[] Vectors,
    int Dispatch,int ClientStart,ByteInfo Client)
{
    internal void Trace(List<ServiceEvent> log,int edge,Bus bus,Registers next)
    {
        int op=bus.Word>>8,depth=next.Sp??0;
        if(op==27 || op==13 && next.Pc==5)
        {
            int address=next.Pc;
            string name=address<Vectors.Length?Vectors[address]:"Recurse";
            log.Add(new(edge,op==27?"call":"exit",name,bus.Pc,address,depth,next.A));
        }
        else if(op==28)
        {
            // Services are entered via CALL. Recover the matching call by
            // depth, including a return from another service.
            string name=log.LastOrDefault(e=>e.Kind=="call" && e.Depth==depth+1)?.Name??"Return";
            log.Add(new(edge,"ret",name,bus.Pc,next.Pc,depth,next.A));
        }
        else if(op==14 && Programs.FirstOrDefault(p=>p.Address==next.Pc) is {} entry)
            log.Add(new(edge,"start",entry.Name,bus.Pc,next.Pc,depth,next.A));
    }

    private string Owner(Snapshot at)
    {
        int pc=at.ReturnStack is {Length:>0} frames?frames[0]-1:at.Registers.Pc;
        return Programs.LastOrDefault(p=>p.Address<=pc)?.Name??"Shell";
    }

    internal SystemTrace View(List<ServiceEvent> log,Snapshot live,Snapshot at,RunState state)
    {
        int index=log.FindLastIndex(e=>e.Edge<=at.Edge);
        int first=Math.Clamp(index-63,0,Math.Max(0,log.Count-128));
        int pc=(at.Bus?.Pc??at.Registers.Pc)-ClientStart;
        return new(state.Stop=="WAIT_KEY" && live.Registers.Sp==1 && live.Registers.Link==Dispatch,
            Owner(live),Owner(at),Keyboard.Available(state.Keys,state.Arrivals,at.Edge)-at.Registers.Consumed,
            at.ReturnStack?.Select(x=>(int)x).ToArray()??[],log.Skip(first).Take(128).ToArray(),log.Count,
            pc>=0 && pc<Client.Map.Length?Client.Map[pc]:null);
    }
}

// A static linker. The dispatcher, keyboard waits, application logic and
// device services are guest instructions. No host callback implements a trap.
public static class BenchOs
{
    public const string Version="Bench OS 1.0",Target="Bench-8/2";
    private static readonly string[] Services=["Boot","Read","Put","Clear","Lamps","Prompt","Ready","Publish","Newline"];

    // The first six addresses are also the ABI of the revision 1 leaf demo.
    public const string LeafTable="""
        JMP boot
        JMP readKey
        JMP putChar
        JMP clear
        JMP lamps
        JMP prompt
        """;
    public const string LeafCode="""
        readKey: IN 1
        RET
        putChar: OUT 1
        RET
        clear: LOADI 12
        OUT 1
        RET
        lamps: OUT 0
        RET
        """;
    private const string Extensions="""
        JMP ready
        JMP publish
        JMP newline
        """;
    private const string Kernel="""
        ready: IN 2
        RET
        publish: CALL 4
        CALL 2
        RET
        newline: LOADI 10
        CALL 2
        RET
        boot: CALL 3
        LOADI 66
        CALL 2
        LOADI 56
        CALL 2
        LOADI 47
        CALL 2
        LOADI 79
        CALL 2
        LOADI 83
        CALL 2
        prompt: CALL 8
        LOADI 62
        CALL 2
        CALL 6
        STORE 0xE1
        CALL 1
        dispatch: CMPI 69
        JZ echo
        CMPI 77
        JZ monitor
        CMPI 76
        JZ landing
        CMPI 66
        JZ client
        CMPI 79
        JZ overflow
        CMPI 85
        JZ underflow
        LOADI 63
        CALL 2
        JMP 5
        echo: CALL 1
        STORE 0xE0
        CALL 7
        JMP 5
        monitor: LDXI 0
        monKey: CALL 1
        CMPI 81
        JZ quit
        CMPI 87
        JZ write
        CMPI 80
        JZ peek
        CMPI 62
        JZ advance
        CMPI 60
        JZ back
        CMPI 67
        JNZ monKey
        CALL 3
        JMP monKey
        write: CALL 1
        STOREX
        peek: LOADX
        CALL 7
        JMP monKey
        advance: TXA
        CMPI 191
        JZ addr
        INCX
        JMP addr
        back: TXA
        CMPI 0
        JZ addr
        DECX
        addr: TXA
        CALL 4
        JMP monKey
        quit: JMP 5
        landing: CALL 3
        LOADI 52
        CALL 2
        LOADI 1
        move: CALL 4
        STORE 0xE2
        CMPI 16
        JZ dock
        landKey: CALL 1
        CMPI 81
        JZ quit
        CMPI 82
        JZ landing
        CMPI 65
        JZ left
        CMPI 68
        JNZ landKey
        LOAD 0xE2
        SHR
        JZ lost
        JMP move
        left: LOAD 0xE2
        SHL
        JZ lost
        JMP move
        dock: LOADI 43
        JMP score
        lost: LOADI 0
        CALL 4
        LOADI 45
        score: CALL 2
        JMP 5
        overflow: CALL overflow
        underflow: RET
        """;

    public static LinkResult Link(string? source=null,string profile="learn")
    {
        var build=ByteCompiler.Compile(source??ByteCompiler.Example("Counter"),profile);
        if(build.Error!=null)return new(null,null,build.Error);
        var info=build.Info!;
        string[] resident=string.Join('\n',LeafTable,Extensions,LeafCode,Kernel).Split('\n');
        int start=resident.Length;
        // One emitted word per resident line. Client labels consume no words.
        int Address(string name)=>Array.FindIndex(resident,l=>l.StartsWith(name+":",StringComparison.Ordinal));
        OsEntry[] entries=[new("Echo","E",Address("echo")),new("Monitor","M",Address("monitor")),
            new("Landing","L",Address("landing")),new("Overflow","O",Address("overflow")),
            new("Underflow","U",Address("underflow")),new("Byte","B",start)];
        if(start+info.Map.Length>256)
        {
            var at=info.Map[256-start].At;
            return new(null,null,new("OS_ROM_FULL",at.Line,$"Byte client exceeds {256-start} words.",at.Column,at.Length));
        }
        var client=build.Program!.Source.Split('\n');
        // All Byte branches use local labels. Reassemble after relocation.
        // These four substitutions are exactly one instruction each.
        for(int i=0;i<client.Length;i++)
            client[i]=client[i] switch
            {
                "IN 1"=>"CALL 1","OUT 0"=>"CALL 4","OUT 1"=>"CALL 2","HALT"=>"JMP 5",_=>client[i]
            };
        var assembly=string.Join('\n',resident.Concat(["client:"]).Concat(client));
        var rom=Assembler.Build(assembly,system:true);
        if(rom.Image==null || rom.Image.Words.Length!=start+info.Map.Length)
            throw new DomainError("OS_LINK",rom.Error?.Detail??"Unexpected layout.");
        var relocated=info with {Target=Target,Map=info.Map.Select(w=>w with
            {Address=w.Address+start,Role=w.Role=="halt"?"exit":w.Role}).ToArray()};
        return new(rom.Image,new(Version,Target,entries,Services,Address("dispatch"),start,relocated),null);
    }
}
