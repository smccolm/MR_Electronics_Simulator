namespace Workshop.Firmware;

public record Capture(Snapshot Current,Snapshot Cursor,Instruction[] Listing,Point[] Events,string Stop,bool Truncated);
internal sealed partial class Board
{
    private int Index(uint value)
    {
        uint offset=value-Assembler.Flash;
        return offset%4==0 && offset<image.Code.Length?(int)(offset/4):-1;
    }

    private void Interrupt()
    {
        if(Pending==0 || (status&8)==0 || (mie&128)==0)return;
        if(Index(mtvec)<0){halt="INVALID_MTVEC";return;}
        mepc=pc;mcause=0x80000007;
        status=(status&~8u)|128u;
        pc=mtvec;
        Edge("IRQ7",1,pc);
    }

    private ref uint Csr(int id)
    {
        switch(id)
        {
            case 0x300:return ref status;
            case 0x304:return ref mie;
            case 0x305:return ref mtvec;
            case 0x341:return ref mepc;
            case 0x342:return ref mcause;
            default:throw new FirmwareError("CSR_UNSUPPORTED");
        }
    }

    private void Retire(Decode d)
    {
        uint next=pc+4,a=x[d.Rs1],b=x[d.Rs2];
        uint imm=(uint)d.I;
        void Set(uint value){if(d.Rd!=0)x[d.Rd]=value;}
        switch(d.Op)
        {
            case 0x37:Set(d.U);break;
            case 0x17:Set(pc+d.U);break;
            case 0x6f:Set(next);next=pc+(uint)d.J;break;
            case 0x67:Set(next);next=(a+imm)&~1u;break;
            case 0x63:
                bool take=d.Fn switch
                {
                    0=>a==b,1=>a!=b,4=>(int)a<(int)b,5=>(int)a>=(int)b,6=>a<b,7=>a>=b,
                    _=>throw new FirmwareError("BRANCH_UNSUPPORTED")
                };
                if(take)next=pc+(uint)d.B;
                break;
            case 0x13:case 0x33:
                bool literal=d.Op==0x13;
                uint rhs=literal?imm:b;
                Set(d.Fn switch
                {
                    0=>!literal && d.Alt?a-rhs:a+rhs,
                    1=>a<<(int)rhs,2=>(int)a<(int)rhs?1u:0u,3=>a<rhs?1u:0u,4=>a^rhs,
                    5=>d.Alt?(uint)((int)a>>(int)rhs):a>>(int)rhs,6=>a|rhs,_=>a&rhs
                });
                break;
            case 3:
                var data=Read(a+imm,d.Fn==2?4:1);
                Set(d.Fn==0?(uint)(sbyte)data:data);
                break;
            case 0x23:Write(a+(uint)d.S,b,d.Fn==2?4:1);break;
            case 0x73 when d.Bits==0x00100073:halt="EBREAK";break;
            case 0x73 when d.Bits==0x30200073:
                status=(status&~8u)|((status&128)>>4)|128u;
                next=mepc;Edge("IRQ7",0,pc);break;
            case 0x73:
                ref uint csr=ref Csr(d.Csr);
                uint prior=csr;
                uint value=d.Fn switch{1=>a,2=>prior|a,3=>prior&~a,_=>throw new FirmwareError("CSR_UNSUPPORTED")};
                if(d.Csr==0x305 && (value&3)!=0)throw new FirmwareError("DIRECT_MTVEC_ONLY");
                csr=value;
                Set(prior);
                break;
            default:throw new FirmwareError("ILLEGAL_INSTRUCTION");
        }
        previous=pc;pc=next;
    }

    // Replaying a bounded prefix makes stepping, project undo and historical
    // cursors deterministic. No guest address is ever a host pointer.
    internal Capture Replay(int target,bool breaks,int cursor,uint address,int length)
    {
        if(target is <0 or > Debugger.MaxTicks || cursor<0 || cursor>target)throw new FirmwareError("TICK_RANGE");
        Snapshot? historical=null;
        while(true)
        {
            Stimulate();
            if(halt==null)Interrupt();
            if(tick==cursor && cursor!=target)historical=SnapshotAt(address,length);
            int index=Index(pc);
            if(index<0)halt??=pc==Assembler.Flash+image.Code.Length?"END_OF_IMAGE":"FETCH_FAULT";
            if(halt!=null || tick>=target)break;
            if(breaks && tick>=controls.Tick &&
               !(tick==controls.Tick && controls.Stop=="BREAKPOINT") && controls.Breakpoints.Contains(pc))
            {halt="BREAKPOINT";break;}
            var old=Signals();
            tick++;
            try{Retire(new(pc,image.Word(index)));}
            catch(FirmwareError e){tick--;halt=e.Message;break;}
            Update(old,previous);
        }
        var current=SnapshotAt(address,length);
        var listing=Enumerable.Range(0,image.Map.Length).Select(i=>
            new Decode(Assembler.Flash+(uint)i*4,image.Word(i)).Listing(image.Map[i])).ToArray();
        return new(current,historical??current,listing,[..points],halt??(tick==Debugger.MaxTicks?"TRACE_LIMIT":"PAUSED"),clipped);
    }
}
