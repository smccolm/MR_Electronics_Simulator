using System.Collections.Immutable;

namespace Workshop.Core;

// Value equality matters when Live decides whether a probe edit can
// preserve the charge and register history of a running circuit.
public sealed record ClockBus(string Id,string Function,ImmutableArray<string> Pins)
{
    public bool Equals(ClockBus? other)=>other!=null && Id==other.Id &&
        Function==other.Function && Pins.SequenceEqual(other.Pins);
    public override int GetHashCode()=>HashCode.Combine(Id,Function);
}

internal sealed class ClockedParts
{
    private readonly int[] nodes,outputs;
    private readonly bool[] high,last;
    private readonly string kind;
    private readonly bool display,ttl;
    private readonly double min,max;
    private int left,right;
    private bool started;

    public ClockedParts(ClockBus bus,Device[] loads,Func<string,int> node)
    {
        kind=bus.Function;
        nodes=bus.Pins.Select(node).Prepend(0).ToArray();
        int n=nodes.Length;
        outputs=new int[n];Array.Fill(outputs,-1);high=new bool[n];last=new bool[n];
        for(int i=0;i<loads.Length;i++)
            if(loads[i].Bus?.Id==bus.Id)outputs[(int)loads[i].Value]=i;
        var package=PartCatalogue.Resolve(kind,1);
        display=package.Group=="Displays";
        ttl=display && (kind.StartsWith("SN",StringComparison.Ordinal) || kind=="CD74HCT4511E");
        min=package.MinVolts;max=package.Volts;
    }

    public void Reset()
    {
        left=right=0;started=false;
        Array.Clear(last);
    }

    private bool Rise(int i)=>high[i] && !last[i];
    private bool Fall(int i)=>!high[i] && last[i];
    private static int Bit(bool value)=>value?1:0;
    private int Read(ReadOnlySpan<int> pins)
    {
        int result=0;
        for(int i=0;i<pins.Length;i++)if(high[pins[i]])result|=1<<i;
        return result;
    }

    // All inputs refer to one converged electrical sample. Every output
    // changes together before the next MNA solve. -1 denotes high impedance.
    public bool Sample(double[] point,int[] region)
    {
        int n=nodes.Length-1;
        double g=point[nodes[n/2]],v=point[nodes[n]]-g;
        bool changed=false;
        void Set(int pin,bool on,bool enable=true)
        {
            int i=outputs[pin],state=!enable?-1:on?1:0;
            if(region[i]!=state){region[i]=state;changed=true;}
        }
        void Bits(int bits,ReadOnlySpan<int> pins,bool enable=true)
        {
            for(int i=0;i<pins.Length;i++)if(pins[i]!=0)Set(pins[i],(bits&(1<<i))!=0,enable);
        }
        if(v<min-1e-6 || v>max+1e-6)
        {
            Reset();
            for(int j=1;j<=n;j++)if(outputs[j]>=0)Set(j,false,false);
            return changed;
        }
        for(int j=1;j<=n;j++)high[j]=point[nodes[j]]-g>=(ttl?1.4:.5*v);
        if(!started){high.CopyTo(last,0);started=true;}
        void Flip(ref int q,int clk,int data,int clear,int preset,int pin,int inv,bool positive)
        {
            bool clr=high[clear]==positive,pre=high[preset]==positive;
            if(clr || pre)q=Bit(pre);else if(Rise(clk))q=Bit(high[data]);
            Set(pin,q==1);Set(inv,q==0 || pre && clr);
        }
        void Pair(ref int q,int start,int mod)
        {
            if(high[start+6])q=0;
            else if((Rise(start) && high[start+1]) || (Fall(start+1) && !high[start]))q=(q+1)%mod;
            for(int j=0;j<4;j++)Set(start+2+j,(q&(1<<j))!=0);
        }
        if(display)
        {
            DisplayLogic.Sample(kind,high,last,ref left,Set);
            high.CopyTo(last,0);
            return changed;
        }
        switch(kind)
        {
            case "CD4017BE":case "CD4022BE":
                int count=kind=="CD4017BE"?10:8;
                if(high[15])left=0;
                else if(Rise(14) && !high[13] || Fall(13) && high[14])left=(left+1)%count;
                ReadOnlySpan<int> decoded=count==10?[3,2,4,7,10,1,5,6,9,11]:[2,1,3,7,11,4,5,10];
                for(int j=0;j<count;j++)Set(decoded[j],left==j);
                Set(12,left<count/2);
                break;
            case "CD4024BE":
                if(high[2])left=0;else if(Fall(1))left=(left+1)&127;
                Bits(left,[12,11,9,6,5,4,3]);break;
            case "CD4020BE":case "CD4040BE":
                if(high[11])left=0;else if(Fall(10))left=(left+1)&16383;
                Bits(left,kind=="CD4020BE"?[9,0,0,7,5,4,6,13,12,14,15,1,2,3]:[9,7,6,5,3,2,4,13,12,14,15,1]);
                break;
            case "CD4518BE":case "CD4520BE":
                int mod=kind=="CD4518BE"?10:16;
                Pair(ref left,1,mod);Pair(ref right,9,mod);break;
            case "SN74HC393N":
                if(high[2])left=0;else if(Fall(1))left=(left+1)&15;
                if(high[12])right=0;else if(Fall(13))right=(right+1)&15;
                Bits(left,[3,4,5,6]);Bits(right,[11,10,9,8]);break;
            case "SN74HC74N":
                Flip(ref left,3,2,1,4,5,6,false);Flip(ref right,11,12,13,10,9,8,false);break;
            case "CD4013BE":
                Flip(ref left,3,5,4,6,1,2,true);Flip(ref right,11,9,10,8,13,12,true);break;
            case "SN74HC595N":
                if(Rise(12))right=left;
                if(!high[10])left=0;else if(Rise(11))left=(left*2+Bit(high[14]))&255;
                Set(9,left>=128);Bits(right,[15,1,2,3,4,5,6,7],!high[13]);break;
            case "SN74HC164N":
                if(!high[9])left=0;else if(Rise(8))left=(left*2+Bit(high[1] && high[2]))&255;
                Bits(left,[3,4,5,6,10,11,12,13]);break;
            case "SN74HC165N":
                if(!high[1])left=Read([11,12,13,14,3,4,5,6]);
                else if((Rise(2) && !high[15]) || (Rise(15) && !high[2]))left=(left*2+Bit(high[10]))&255;
                Set(9,left>=128);Set(7,left<128);break;
            case "SN74HC161N":case "SN74HC163N":
                if(!high[1] && (kind=="SN74HC161N" || Rise(2)))left=0;
                else if(Rise(2))
                {
                    if(!high[9])left=Read([3,4,5,6]);
                    else if(high[7] && high[10])left=(left+1)&15;
                }
                Bits(left,[14,13,12,11]);Set(15,left==15 && high[10]);break;
            case "SN74HC174N":
                if(!high[1])left=0;else if(Rise(9))left=Read([3,4,6,11,13,14]);
                Bits(left,[2,5,7,10,12,15]);break;
            case "SN74HC175N":
                if(!high[1])left=0;else if(Rise(9))left=Read([4,5,12,13]);
                Bits(left,[2,7,10,15]);Bits(~left,[3,6,11,14]);break;
            case "SN74HC541N":
                Bits(Read([2,3,4,5,6,7,8,9]),[18,17,16,15,14,13,12,11],!high[1] && !high[19]);break;
            case "SN74HC273N":case "SN74HC373N":case "SN74HC374N":case "SN74HC573N":case "SN74HC574N":
                bool straight=kind=="SN74HC573N" || kind=="SN74HC574N";
                bool clear=kind=="SN74HC273N";
                if(clear && !high[1])left=0;
                else if(kind is "SN74HC373N" or "SN74HC573N"?high[11]:Rise(11))
                    left=Read(straight?[2,3,4,5,6,7,8,9]:[3,4,7,8,13,14,17,18]);
                Bits(left,straight?[19,18,17,16,15,14,13,12]:[2,5,6,9,12,15,16,19],clear || !high[1]);
                break;
            default:throw new DomainError("MODEL_MISSING",kind);
        }
        high.CopyTo(last,0);
        return changed;
    }
}
