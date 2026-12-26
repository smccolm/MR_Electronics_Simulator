namespace Workshop.Core.Bench8;

public record Retirement(int Number,int Edge,int Pc,int Word,int A,int X,bool Zero,bool Carry,int Leds,
    bool WriteLed,bool WriteA,int Carries,int? Store,int? Printed,int? Key);
public record Transition(int Edge,int Pc,int Line,int Before,int After);
public record Snapshot(int Edge,int Retired,int Clock,string Phase,int? Ir,Registers Registers,byte[] Ram,
    string Display,Bus? Bus,Probe? Slice,LatchProbe? Latch);
public record Comparison(int Checked,string? Mismatch,Registers Expected);
public record Capture(Snapshot Current,Snapshot Cursor,Comparison Comparison,string Stop,
    Retirement[] History,Transition[] Outputs,bool Truncated,Listing[] Listing);

internal sealed class Clock(Blueprint board,string keys)
{
    private readonly State actual=new(),expected=new();
    private readonly List<Retirement> log=[];
    private readonly List<Transition> outputs=[];
    private Transfer? prepared;
    private int? ir;
    private string? difference;
    internal int Edge {get;private set;}
    internal string Stop {get;private set;}="PAUSED";
    private int Count=>Edge/4;

    private string? Blocked(string problem)
    {
        var other=Reference.Next(board.Program,expected,keys);
        if(other!=problem || actual.Difference(expected)!=null)
        {
            difference="STOP";
            return "DIVERGED";
        }
        return problem;
    }

    private string? Tick(bool record)
    {
        var rom=board.Program;
        int pc=actual.R.Pc;
        switch(Edge%4)
        {
            case 0: // Rising fetch. Drive the address bus.
                if(pc>=rom.Words.Length)return Blocked("FETCH_FAULT");
                prepared=null;break;
            case 1: // Falling fetch. Load the instruction register.
                ir=rom.Words[pc];break;
            case 2: // Rising execute. Settle the combinational datapath.
                int word=ir!.Value;
                if(Assembler.Fault(word>>8,word&255) is string fault)return Blocked(fault);
                if(word>>8==17 && actual.R.Consumed>=keys.Length)return Blocked("WAIT_KEY");
                prepared=Datapath.Decode(word,actual,board.Hardware,keys);break;
            case 3: // Falling execute. Clock all writes together.
                var transfer=prepared!.Value;
                var b=transfer.Bus;
                Datapath.Commit(transfer,actual);
                var error=Reference.Next(rom,expected,keys);
                difference=error??actual.Difference(expected);
                if(record)
                {
                    var r=actual.R;
                    log.Add(new(Count+1,Edge+1,pc,b.Word,r.A,r.X,r.Zero,r.Carry,r.Leds,b.WriteLed,b.WriteA,b.Adder.Carries,
                        b.WriteRam?b.Address:null,b.WriteDisplay?b.Data:null,b.ReadKey?b.Data:null));
                    if(b.OldLeds!=r.Leds)outputs.Add(new(Edge+1,pc,rom.Lines[pc],b.OldLeds,r.Leds));
                }
                break;
        }
        Edge++;
        return difference!=null?"DIVERGED":actual.R.Halted?"HALT":null;
    }

    internal void Advance(int target,bool record=false)
    {
        if(target is <0 or >Computer.MaxEdges)throw new DomainError("EDGE_RANGE");
        while(Edge<target)
        {
            string? reason=Tick(record);
            if(reason==null)continue;
            Stop=reason;return;
        }
        if(Edge==Computer.MaxEdges)Stop="TRACE_LIMIT";
    }

    internal ByteOutcome ExecuteProgram(ByteInfo info)
    {
        Advance(Computer.MaxEdges,true);
        var variables=info.Variables.ToDictionary(kv=>kv.Key,kv=>(int)actual.Ram[kv.Value]);
        var writes=log.Where(r=>r.WriteLed || r.Printed.HasValue).Select(r=>r.WriteLed?
            new PortWrite(0,r.Leds):new PortWrite(1,r.Printed!.Value));
        return new(Stop,actual.R.Consumed,variables,[..writes]);
    }

    internal RunState Seek(RunState run,int address)
    {
        // Seek the next execution after the cursor. Older occurrences can be
        // inspected without rewinding the live machine or losing queued keys.
        int previous=-1;
        while(Edge<Computer.MaxEdges)
        {
            string? reason=Tick(false);
            if(Edge%4==0 && prepared?.Bus.Pc==address)
            {
                if(Edge>run.Cursor)
                    return Edge<=run.Edge?run with {Cursor=Edge}:
                        run with {Edge=Edge,Cursor=Edge,Stop=reason??(Edge==Computer.MaxEdges?"TRACE_LIMIT":"AT_SOURCE")};
                previous=Edge;
            }
            if(reason!=null)
            {
                if(previous>=0)return run with {Cursor=previous};
                if(Edge<=run.Edge)throw new DomainError("SOURCE_NOT_REACHED",reason);
                return run with {Edge=Edge,Cursor=Edge,Stop=reason};
            }
        }
        if(previous>=0)return run with {Cursor=previous};
        return run with {Edge=Edge,Cursor=Edge,Stop="TRACE_LIMIT"};
    }

    private Snapshot Sample(int bit,int outputBit)
    {
        var b=prepared?.Bus;
        string phase=Edge==0?"RESET":(Edge%4) switch{0=>"RETIRE",1=>"FETCH",2=>"IR LOAD",_=>"EXECUTE"};
        var probe=b==null?null:board.Hardware.Inspect(bit,b.Left,b.Right,b.Adder.Carries);
        return new(Edge,Count,Edge&1,phase,ir,actual.R,actual.Ram,new string(actual.Screen),b,probe,
            b==null?null:Datapath.Probe(b,outputBit,actual.R.Leds));
    }

    internal Capture Read(RunState run,int bit,int outputBit)
    {
        Advance(run.Edge,true);
        var current=Sample(bit,outputBit);
        var at=current;
        if(run.Cursor!=run.Edge)
        {
            var past=new Clock(board,keys);
            past.Advance(run.Cursor);at=past.Sample(bit,outputBit);
        }
        int start=Math.Clamp(at.Retired-32,0,Math.Max(0,log.Count-64));
        return new(current,at,new(Count,difference,expected.R),run.Stop,
            log.Skip(start).Take(64).ToArray(),outputs.Take(256).ToArray(),log.Count>64 || outputs.Count>256,
            Assembler.Disassemble(board.Program));
    }
}
