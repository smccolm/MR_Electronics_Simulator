namespace Workshop.Firmware;

public record Instruction(uint Pc,uint Word,Location Source,string Mnemonic,string Operands);
internal readonly record struct Decode(uint Pc,uint Bits)
{
    public int Rd=>(int)(Bits>>7)&31;
    public int Rs1=>(int)(Bits>>15)&31;
    public int Rs2=>(int)(Bits>>20)&31;
    public int Fn=>(int)(Bits>>12)&7;
    public int Op=>(int)(Bits&127);
    public int I=>(int)Bits>>20;
    public int S=>((int)Bits>>25<<5)|Rd;
    public int B=>((int)Bits>>31<<12)|((Rd&1)<<11)|((int)(Bits>>25)&63)<<5|(Rd&30);
    public int J=>((int)Bits>>31<<20)|(int)(Bits&0xff000)|((int)(Bits>>20)&1)<<11|((int)(Bits>>21)&1023)<<1;
    public uint U=>Bits&0xfffff000;
    public bool Alt=>(Bits&0x40000000)!=0;
    public int Csr=>(int)(Bits>>20);
    public static string Register(int n)=>"x"+n;
    public Instruction Listing(Location at)
    {
        string dst=Register(Rd),a=Register(Rs1),b=Register(Rs2);
        string[] alu=["add","sll","slt","sltu","xor","srl","or","and"];
        string name=Fn==5 && Alt?"sra":alu[Fn];
        string csr=Csr switch {0x300=>"mstatus",0x304=>"mie",0x305=>"mtvec",0x341=>"mepc",0x342=>"mcause",_=>"?"};
        (string mnemonic,string operands)=Op switch
        {
            0x37 or 0x17=>(Op==0x37?"lui":"auipc",$"{dst}, 0x{U>>12:x}"),
            0x33=>(Fn==0 && Alt?"sub":name,$"{dst}, {a}, {b}"),
            0x13=>(name+"i",$"{dst}, {a}, {(Fn is 1 or 5?Rs2:I)}"),
            0x6f=>("jal",$"{dst}, 0x{Pc+(uint)J:x8}"),
            0x67=>("jalr",$"{dst}, {I}({a})"),
            0x63=>(Fn switch{0=>"beq",1=>"bne",4=>"blt",5=>"bge",6=>"bltu",_=>"bgeu"},$"{a}, {b}, 0x{Pc+(uint)B:x8}"),
            3=>(Fn==0?"lb":Fn==4?"lbu":"lw",$"{dst}, {I}({a})"),
            0x23=>(Fn==0?"sb":"sw",$"{b}, {S}({a})"),
            0x73 when Fn==0=>(Bits==0x30200073?"mret":"ebreak",""),
            0x73=>(Fn==1?"csrrw":Fn==2?"csrrs":"csrrc",$"{dst}, {csr}, {a}"),
            _=>("invalid","")
        };
        if(Op==0x13 && Fn is 2 or 3)mnemonic=Fn==2?"slti":"sltiu";
        return new(Pc,Bits,at,mnemonic,operands);
    }
}
