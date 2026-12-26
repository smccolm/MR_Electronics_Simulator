using System.Buffers.Binary;
using System.Text;

namespace Workshop.Firmware;

public record Point(int Tick,long Ns,string Signal,int Value,uint? Pc,Location? Source);
public record Pins(int Gpio19,int Button,int Led,int Feedback,int Irq);
public record Registers(uint InputEnable,uint OutputEnable,uint Output,uint Inputs,ulong Time,ulong Compare,
    uint Mstatus,uint Mie,uint Mtvec,uint Mepc,uint Mcause,uint TxControl,uint RxControl,int RxWaiting);
public record Snapshot(int Tick,long Ns,uint Pc,uint[] X,Registers Registers,Pins Pins,string Serial,
    uint Address,byte[] Memory,uint? Previous);

internal sealed partial class Board(Binary image,Controls controls)
{
    public const uint Ram=0x80000000;
    public const int RamSize=16384;
    private const uint Port=0x10012000,Uart=0x10013000,Compare=0x02004000,Time=0x0200bff8;
    private const uint Mask=1u<<19;
    private readonly byte[] memory=new byte[RamSize];
    private readonly uint[] x=new uint[32];
    private readonly StringBuilder serial=new();
    private readonly Queue<byte> rx=new();
    private uint inputEnable,outputEnable,output,txControl,rxControl,divisor,status,mie,mtvec,mepc,mcause;
    private ulong compare=ulong.MaxValue;
    private ulong initialTime;
    private bool button;
    private int nextStimulus;
    private uint pc=Assembler.Flash;
    private uint? previous;
    private int tick;
    private string? halt;
    private long Ns=>(long)tick*1000000000/image.Source.Hz;
    private ulong Clock=>initialTime+(ulong)tick*32768/(ulong)image.Source.Hz;
    private int Level=>(outputEnable&Mask)==0 || (output&Mask)!=0?1:0;
    private int Feedback=>controls.Truth[2*Level+(button?1:0)]-'0';
    private int Pending=>Clock>=compare?1:0;
    private Pins Signals()=>new(Level,button?1:0,1-Level,Feedback,Pending);
    private uint Inputs=>((button?4u:0u)|(uint)(Feedback<<3)|((uint)Level<<19))&inputEnable;
    private readonly List<Point> points=[];
    private const int PointLimit=2048;
    private bool clipped;

    private void Edge(string signal,int value,uint? address)
    {
        if(points.Count==PointLimit){clipped=true;return;}
        int i=address.HasValue?Index(address.Value):-1;
        points.Add(new(tick,Ns,signal,value,address,i<0?null:image.Map[i]));
    }

    private void Update(Pins old,uint? address)
    {
        var pins=Signals();
        if(pins.Gpio19!=old.Gpio19)Edge("GPIO19",pins.Gpio19,address);
        if(pins.Led!=old.Led)Edge("LED",pins.Led,address);
        if(pins.Button!=old.Button)Edge("GPIO2",pins.Button,address);
        if(pins.Feedback!=old.Feedback)Edge("GPIO3",pins.Feedback,address);
        if(pins.Irq!=old.Irq)Edge("MTIP",pins.Irq,address);
    }

    private void Stimulate()
    {
        while(nextStimulus<controls.Inputs.Length && controls.Inputs[nextStimulus].Tick==tick)
        {
            var input=controls.Inputs[nextStimulus++];
            if(input.Button.HasValue)
            {
                var old=Signals();button=input.Button.Value;Update(old,null);
            }
            foreach(char ch in input.Text??"")Receive((byte)ch,null);
        }
    }

    private void Receive(byte data,uint? address)
    {
        if((rxControl&1)==0 || rx.Count>=8){Edge("RX_DROP",data,address);return;}
        rx.Enqueue(data);Edge("RX",data,address);
    }

    private static void Aligned(uint address)
    {
        if((address&3)!=0)throw new FirmwareError("MISALIGNED_DATA");
    }

    private uint Read(uint address,int width)
    {
        if(width==4)Aligned(address);
        if(address>=Ram && address-Ram<=RamSize-width)
        {
            int offset=(int)(address-Ram);
            return width==4?BinaryPrimitives.ReadUInt32LittleEndian(memory.AsSpan(offset,4)):memory[offset];
        }
        if(address>=Assembler.Flash && address-Assembler.Flash+0L<=image.Code.Length-width)
        {
            int i=(int)(address-Assembler.Flash);
            return width==4?image.Word(i/4):image.Code[i];
        }
        if(width!=4)throw new FirmwareError("BYTE_ADDRESS");
        return address switch
        {
            Port=>Inputs,Port+4=>inputEnable,Port+8=>outputEnable,Port+12=>output,
            Uart=>0,Uart+4=>rx.TryDequeue(out var data)?data:0x80000000,
            Uart+8=>txControl,Uart+12=>rxControl,Uart+24=>divisor,
            Compare=>(uint)compare,Compare+4=>(uint)(compare>>32),
            Time=>(uint)Clock,Time+4=>(uint)(Clock>>32),
            _=>throw new FirmwareError("UNMAPPED_READ")
        };
    }

    private void Write(uint address,uint value,int width)
    {
        if(width==4)Aligned(address);
        if(address>=Ram && address-Ram<=RamSize-width)
        {
            int offset=(int)(address-Ram);
            if(width==4)BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(offset,4),value);
            else memory[offset]=(byte)value;
            return;
        }
        if(width!=4)throw new FirmwareError("BYTE_ADDRESS");
        switch(address)
        {
            case Port+4:inputEnable=value;break;
            case Port+8:outputEnable=value;break;
            case Port+12:output=value;break;
            case Uart:
                if((txControl&1)!=0)
                {
                    if(serial.Length<1024)serial.Append((char)(byte)value);
                    else clipped=true;
                    Edge("TX",(byte)value,pc);
                    if(controls.Loopback)Receive((byte)value,pc);
                }
                break;
            case Uart+8:txControl=value;break;
            case Uart+12:rxControl=value;break;
            case Uart+24:divisor=value&0xffff;break;
            case Compare:compare=(compare&0xffffffff00000000)|value;break;
            case Compare+4:compare=((ulong)value<<32)|(uint)compare;break;
            case Time:case Time+4:
                ulong next=address==Time?(Clock&0xffffffff00000000)|value:((ulong)value<<32)|(uint)Clock;
                initialTime=next-(ulong)tick*32768/(ulong)image.Source.Hz;
                break;
            default:throw new FirmwareError("UNMAPPED_WRITE");
        }
    }

    private Snapshot SnapshotAt(uint address,int length)
    {
        if(length is <1 or >256 || address<Ram || address-Ram>RamSize-length)throw new FirmwareError("MEMORY_RANGE");
        Registers registers=new(inputEnable,outputEnable,output,Inputs,Clock,compare,status,mie,mtvec,
            mepc,mcause,txControl,rxControl,rx.Count);
        return new(tick,Ns,pc,[..x],registers,Signals(),serial.ToString(),address,
            memory.AsSpan((int)(address-Ram),length).ToArray(),previous);
    }
}
