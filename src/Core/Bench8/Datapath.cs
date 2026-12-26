namespace Workshop.Core.Bench8;

public record Bus(int Pc,int Word,string Select,int Left,int Right,Arithmetic Adder,int Address,int Data,
    bool WriteA,bool WriteX,bool WriteRam,bool WriteLed,bool WriteDisplay,bool ReadKey,int OldLeds);
public record LatchProbe(int Bit,int OldQ,int D,int Enable,int Selected,int Q,string Mux,string FlipFlop);
internal readonly record struct Transfer(Bus Bus,Registers Next);

internal static class Datapath
{
    // Two banks of the M5 four-bit register, with Q fed back to the
    // first input of the load-enable mux. The falling edge clocks D.
    private static readonly LogicNetlist Bank=LogicDesign.Flatten(Circuit.LabA(),"Register");
    private static readonly LogicGate[] Muxes=Enumerable.Range(0,4).Select(i=>
        Bank.Gates.Single(g=>g.Output=="N"+i)).ToArray();
    private static readonly LogicGate[] Flops=Enumerable.Range(0,4).Select(i=>
        Bank.Gates.Single(g=>g.Output=="Q"+i && g.Type=="Dff")).ToArray();
    private static int Select(int bit,int q,int d,bool enable)=>
        DigitalEngine.Evaluate(Muxes[bit%4].Type,(char)(48+(q>>bit&1)),(char)(48+(d>>bit&1)),enable?'1':'0')-'0';

    public static LatchProbe Probe(Bus b,int bit,int output)
    {
        string path="OUT/"+(bit<4?"LO/":"HI/");
        return new(bit,b.OldLeds>>bit&1,b.Data>>bit&1,b.WriteLed?1:0,Select(bit,b.OldLeds,b.Data,b.WriteLed),
            output>>bit&1,path+Muxes[bit%4].Path,path+Flops[bit%4].Path);
    }

    public static Transfer Decode(int ir,State s,Wiring hardware,string keys,int? available=null)
    {
        var r=s.R;
        int op=ir>>8,n=ir&255,a=r.A;
        int address=op is 25 or 26?r.X:n;
        int b=op is 18 or 19?s.Ram[address]:n;
        bool sub=op is 7 or 19 or 29;
        if(sub)b^=255;
        var adder=hardware.Add(a,b,sub?1:0);
        int data=op switch
        {
            1 or 20=>n,2 or 7 or 18 or 19 or 29=>adder.Sum,
            5 or 25=>s.Ram[address],8=>a&n,9=>a|n,10=>a^n,11=>(a<<1)&255,12=>a>>1,
            17 when n==2=>r.Consumed<(available??keys.Length)?1:0,17=>keys[r.Consumed],22=>r.X,23=>(r.X+1)&255,24=>(r.X-1)&255,31=>a^255,_=>a
        };
        bool writeA=op is 1 or 2 or 5 or 7 or 8 or 9 or 10 or 11 or 12 or 17 or 18 or 19 or 22 or 25 or 31;
        bool writeX=op is 20 or 21 or 23 or 24;
        bool branch=op switch{13 or 27=>true,14=>r.Zero,15=>!r.Zero,16=>r.Carry,30=>!r.Carry,_=>false};
        string source=op switch
        {
            1 or 20=>"IMM",2 or 18=>"ADD",7 or 19 or 29=>"SUB",5 or 25=>"RAM",
            8=>"AND",9=>"OR",10=>"XOR",11=>"SHL",12=>"SHR",17 when n==2=>"READY",17=>"KEY",22=>"X",23=>"X+1",24=>"X-1",31=>"NOT",_=>"A"
        };
        var bus=new Bus(r.Pc,ir,source,a,b,adder,address,data,writeA,writeX,op is 6 or 26,
            op==3 && n==0,op==3 && n==1,op==17 && n==1,r.Leds);
        int sequential=(r.Pc+1)&255;
        r.Pc=op==28?r.Link:branch?n:sequential;
        if(op==27)
        {
            r.Link=sequential;
            if(r.Sp.HasValue)r.Sp++;
        }
        if(op==28 && r.Sp is int depth)
        {
            r.Sp=depth-1;
            r.Link=depth==1?0:s.Returns[depth-2];
        }
        if(writeA)r.A=data;
        if(writeX)r.X=data;
        if(writeA || op==29)r.Zero=data==0;
        if(op is 2 or 7 or 18 or 19 or 29)r.Carry=(adder.Carries&256)!=0;
        if(op==11)r.Carry=(a&128)!=0;
        if(op==12)r.Carry=(a&1)!=0;
        if(bus.ReadKey)r.Consumed++;
        r.Halted=op==4;
        return new(bus,r);
    }

    public static void Commit(Transfer t,State s)
    {
        Bus b=t.Bus;
        if(t.Next.Sp is int sp && sp!=s.R.Sp)
        {
            if(sp>s.R.Sp)s.Returns[sp-1]=(byte)t.Next.Link;
            else s.Returns[sp]=0;
        }
        int latch=0;
        for(int i=0;i<8;i++)latch|=Select(i,b.OldLeds,b.Data,b.WriteLed)<<i;
        s.R=t.Next with {Leds=latch};
        if(b.WriteRam)s.Ram[b.Address]=(byte)b.Data;
        if(!b.WriteDisplay)return;
        int p=s.R.Pen;
        if(b.Data==12){s.Screen.AsSpan().Fill(' ');p=0;}
        else
        {
            if(b.Data==10)p=(p&0xf0)+16;
            else s.Screen[p++]=b.Data is >=32 and <=126?(char)b.Data:'.';
            if(p>=64)
            {
                s.Screen.AsSpan(16).CopyTo(s.Screen);
                s.Screen.AsSpan(48).Fill(' ');p-=16;
            }
        }
        s.R.Pen=p;
    }
}
