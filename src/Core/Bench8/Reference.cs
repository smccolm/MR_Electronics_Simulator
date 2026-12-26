namespace Workshop.Core.Bench8;

public record struct Registers(int Pc,int A,int X,int Link,bool Zero,bool Carry,int Leds,int Consumed,int Pen,bool Halted,int? Sp=null);

internal sealed class State(bool system=false)
{
    public readonly byte[] Returns=system?new byte[8]:[];
    public Registers R=new(0,0,0,0,true,false,0,0,0,false,system?0:null);
    public readonly byte[] Ram=new byte[256];
    public readonly char[] Screen=new string(' ',64).ToCharArray();

    public string? Difference(State other)
    {
        if(R.Pc!=other.R.Pc)return "PC";
        if(R.A!=other.R.A)return "A";
        if(R.X!=other.R.X)return "X";
        if(R.Link!=other.R.Link)return "LINK";
        if(R.Sp!=other.R.Sp || !Returns.AsSpan().SequenceEqual(other.Returns))return "STACK";
        if(R.Zero!=other.R.Zero)return "Z";
        if(R.Carry!=other.R.Carry)return "C";
        if(R.Leds!=other.R.Leds)return "LED";
        if(R.Consumed!=other.R.Consumed)return "KEY";
        if(R.Pen!=other.R.Pen)return "PEN";
        if(R.Halted!=other.R.Halted)return "HALT";
        if(!Ram.AsSpan().SequenceEqual(other.Ram))return "RAM";
        if(!Screen.AsSpan().SequenceEqual(other.Screen))return "SCREEN";
        return null;
    }
}

public record FastResult(Registers Registers,byte[] Ram,string Display,int Retired,string Stop);

// Independent word interpreter. It never asks the hardware decoder, the
// assembler's opcode table, or the carry network what a word should do.
public static class Reference
{
    public static FastResult Run(Rom rom,string keys,int count,Delivery[]? deliveries=null)
    {
        if(count is <1 or >Computer.MaxInstructions)throw new DomainError("STEP_RANGE");
        var state=new State(rom.Revision==2);
        string? stop=null;
        int i=0;
        while(i<count && !state.R.Halted)
        {
            stop=Next(rom,state,keys,Keyboard.Available(keys,deliveries,4*i+2));
            if(stop!=null)break;
            i++;
        }
        return new(state.R,state.Ram,new(state.Screen),i,stop??(state.R.Halted?"HALT":i==Computer.MaxInstructions?"TRACE_LIMIT":"PAUSED"));
    }

    internal static string? Next(Rom rom,State s,string keys,int? available=null)
    {
        ref Registers r=ref s.R;
        if(r.Pc>=rom.Words.Length)return "FETCH_FAULT";
        int w=rom.Words[r.Pc],n=w%256,code=w/256,a=r.A,next=(r.Pc+1)%256;
        if(code>31)return "ILLEGAL_OPCODE";
        if(n!=0 && code is 0 or 4 or 11 or 12 or 21 or 22 or 23 or 24 or 25 or 26 or 28 or 31)
            return "RESERVED_OPERAND";
        if(code==3 && n>1 || code==17 && n!=1 && !(rom.Revision==2 && n==2))return "INVALID_PORT";
        int ready=(available??keys.Length)-r.Consumed;
        if(code==17 && n==1 && ready==0)return "WAIT_KEY";
        int? result=null;
        switch(code)
        {
            case 0:break;
            case 1:result=n;break;
            case 2:result=a+n;r.Carry=a+n>255;break;
            case 3 when n==0:r.Leds=a;break;
            case 3:
                if(a==12){Array.Fill(s.Screen,' ');r.Pen=0;break;}
                if(a==10)r.Pen=(r.Pen/16+1)*16;
                else{s.Screen[r.Pen]=(char)(a>=32 && a<=126?a:46);r.Pen++;}
                if(r.Pen==64)
                {
                    for(int p=0;p<64;p++)s.Screen[p]=p<48?s.Screen[p+16]:' ';
                    r.Pen=48;
                }
                break;
            case 4:r.Halted=true;break;
            case 5:result=s.Ram[n];break;
            case 6:s.Ram[n]=(byte)a;break;
            case 7:result=a-n;r.Carry=a>=n;break;
            case 8:result=a&n;break;
            case 9:result=a|n;break;
            case 10:result=a^n;break;
            case 11:result=2*a;r.Carry=a>127;break;
            case 12:result=a/2;r.Carry=a%2==1;break;
            case 13:next=n;break;
            case 14:if(r.Zero)next=n;break;
            case 15:if(!r.Zero)next=n;break;
            case 16:if(r.Carry)next=n;break;
            case 17 when n==2:result=ready>0?1:0;break;
            case 17:result=keys[r.Consumed++];break;
            case 18:result=a+s.Ram[n];r.Carry=a+s.Ram[n]>=256;break;
            case 19:result=a-s.Ram[n];r.Carry=a>=s.Ram[n];break;
            case 20:r.X=n;break;
            case 21:r.X=a;break;
            case 22:result=r.X;break;
            case 23:r.X=(r.X+1)%256;break;
            case 24:r.X=(r.X+255)%256;break;
            case 25:result=s.Ram[r.X];break;
            case 26:s.Ram[r.X]=(byte)a;break;
            case 27 when r.Sp is int push:
                if(push==s.Returns.Length)return "STACK_OVERFLOW";
                s.Returns[push]=(byte)next;r.Sp=push+1;r.Link=next;next=n;break;
            case 28 when r.Sp is int pop:
                if(pop==0)return "STACK_UNDERFLOW";
                r.Sp=pop-1;next=s.Returns[pop-1];s.Returns[pop-1]=0;
                r.Link=pop>1?s.Returns[pop-2]:0;break;
            case 27:r.Link=next;next=n;break;
            case 28:next=r.Link;break;
            case 29:r.Zero=a==n;r.Carry=a>=n;break;
            case 30:if(!r.Carry)next=n;break;
            case 31:result=255-a;break;
        }
        if(result is int v){r.A=(byte)v;r.Zero=r.A==0;}
        r.Pc=next;
        return null;
    }
}
