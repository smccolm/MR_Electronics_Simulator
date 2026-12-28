namespace Workshop.Core;

// Physical pin numbers are one-based throughout. NC pads still occupy sockets.
// A null output is high impedance or indeterminate, never a zero-volt source.
internal static class GateMap
{
    public static string Code(StockPart p)=>p.Function??p.Model switch
    {
        "nand"=>"00","and"=>"08","or"=>"32","xor"=>"86",_=>throw new DomainError("MODEL_MISSING",p.Number)
    };

    public static (string Name,string Map) Layout(string code)
    {
        const string quad="1A 1B 1Y 2A 2B 2Y GND 3Y 3A 3B 4Y 4A 4B VCC";
        const string nor="1Y 1A 1B 2Y 2A 2B GND 3A 3B 3Y 4A 4B 4Y VCC";
        const string cmos="1A 1B 1Y 2Y 2A 2B GND 3A 3B 3Y 4Y 4A 4B VCC";
        const string hex="1A 1Y 2A 2Y 3A 3Y GND 4Y 4A 5Y 5A 6Y 6A VCC";
        const string triple="1A 1B 2A 2B 2C 2Y GND 3Y 3A 3B 3C 1Y 1C VCC";
        const string four="1A 1B NC 1C 1D 1Y GND 2Y 2A 2B NC 2C 2D VCC";
        const string dual="1Y 1A 1B 1C 1D NC GND NC 2A 2B 2C 2D 2Y VCC";
        const string bus="/1E 1A1 2Y4 1A2 2Y3 1A3 2Y2 1A4 2Y1 GND 2A1 1Y4 2A2 1Y3 2A3 1Y2 2A4 1Y1 /2E VCC";
        return code switch
        {
            "00" or "03" or "26" or "38"=>("Quad NAND",quad),
            "132"=>("Schmitt NAND",quad),
            "02" or "33"=>("Quad NOR",nor),
            "04" or "05" or "06" or "4069"=>("Hex inverter",hex),
            "07"=>("Hex buffer",hex),
            "08" or "09"=>("Quad AND",quad),
            "10"=>("3-input NAND",triple),
            "11"=>("3-input AND",triple),
            "14" or "40106"=>("Schmitt inverter",hex),
            "20"=>("4-input NAND",four),
            "21"=>("4-input AND",four),
            "27"=>("3-input NOR",triple),
            "30"=>("8-input NAND","A B C D E F GND Y NC NC G H NC VCC"),
            "32"=>("Quad OR",quad),
            "42"=>("BCD decoder","/0 /1 /2 /3 /4 /5 /6 GND /7 /8 /9 D C B A VCC"),
            "85"=>("4-bit comparator","B3 I< I= I> A> A= A< GND B0 A0 B1 A1 A2 B2 A3 VCC"),
            "86" or "136"=>("Quad XOR",quad),
            "125" or "126"=>("Tri-state buffer",code=="125"?
                "/1E 1A 1Y /2E 2A 2Y GND 3Y 3A /3E 4Y 4A /4E VCC":
                "1E 1A 1Y 2E 2A 2Y GND 3Y 3A 3E 4Y 4A 4E VCC"),
            "138" or "238"=>("3 to 8 decoder",code=="138"?
                "A B C /E2 /E3 E1 /7 GND /6 /5 /4 /3 /2 /1 /0 VCC":
                "A B C /E2 /E3 E1 Y7 GND Y6 Y5 Y4 Y3 Y2 Y1 Y0 VCC"),
            "139"=>("Dual decoder","/1E 1A 1B /10 /11 /12 /13 GND /23 /22 /21 /20 2B 2A /2E VCC"),
            "148"=>("Priority encoder","/4 /5 /6 /7 /EI /A2 /A1 GND /A0 /0 /1 /2 /3 /GS /EO VCC"),
            "151"=>("8:1 multiplexer","D3 D2 D1 D0 Y /Y /E GND C B A D7 D6 D5 D4 VCC"),
            "153"=>("Dual 4:1 multiplexer","/1E B 1D3 1D2 1D1 1D0 1Y GND 2Y 2D0 2D1 2D2 2D3 A /2E VCC"),
            "157" or "158"=>(code=="157"?"Quad 2:1 mux":"Inverting 2:1 mux","S 1A 1B 1Y 2A 2B 2Y GND 3Y 3B 3A 4Y 4B 4A /E VCC"),
            "240" or "244"=>(code=="240"?"Octal inverter":"Octal buffer",bus),
            "241"=>("Octal buffer",bus.Replace("/2E","2E")),
            "245"=>("Bus transceiver","DIR A1 A2 A3 A4 A5 A6 A7 A8 GND B8 B7 B6 B5 B4 B3 B2 B1 /E VCC"),
            "266"=>("Quad XNOR",cmos),
            "283"=>("4-bit full adder","S1 B1 A1 S0 A0 B0 Ci GND Co S3 B3 A3 S2 A2 B2 VCC"),
            "688"=>("8-bit comparator","/E P0 Q0 P1 Q1 P2 Q2 P3 Q3 GND P4 Q4 P5 Q5 P6 Q6 P7 Q7 /EQ VCC"),
            "4001"=>("Quad NOR",cmos),"4011"=>("Quad NAND",cmos),"4093"=>("Schmitt NAND",cmos),
            "4002"=>("4-input NOR",dual),"4072"=>("4-input OR",dual),"4082"=>("4-input AND",dual),
            "4012"=>("4-input NAND",dual),
            "4023" or "4025" or "4073" or "4075"=>
                ("3-input "+(code switch{"4023"=>"NAND","4025"=>"NOR","4073"=>"AND",_=>"OR"}),
                "1A 1B 2A 2B 2C 2Y GND 1C 1Y 3Y 3A 3B 3C VCC"),
            "4028"=>("BCD decoder","Y4 Y2 Y0 Y7 Y9 Y5 Y6 GND Y8 A D C B Y1 Y3 VCC"),
            "4049" or "4050"=>(code=="4049"?"Hex inverter":"Hex buffer","VCC 1Y 1A 2Y 2A 3Y 3A GND 4A 4Y 5A 5Y NC 6A 6Y NC"),
            "4068"=>("8-input NAND / AND","AND A B C D NC GND NC E F G H /Y VCC"),
            "4070"=>("Quad XOR",cmos),"4077"=>("Quad XNOR",cmos),"4071"=>("Quad OR",cmos),"4081"=>("Quad AND",cmos),
            _=>throw new DomainError("MODEL_MISSING",code)
        };
    }
    public static bool Open(string code)=>code is "03" or "05" or "06" or "07" or "09" or "26" or "33" or "38" or "136" or "266";

    public static void Evaluate(string code,Func<int,bool?> pin,Action<int,bool?> emit)
    {
        int? Bits(params int[] indices)
        {
            int result=0;
            for(int i=0;i<indices.Length;i++)
            {
                if(pin(indices[i]) is not bool bit)return null;
                if(bit)result|=1<<i;
            }
            return result;
        }
        void Gate(int output,params int[] inputs)
        {
            // Preserve uncertainty except when a controlling value determines the output.
            bool or=code is "02" or "27" or "32" or "33" or "4001" or "4002" or "4025" or "4071" or "4072" or "4075";
            bool xor=code is "86" or "136" or "266" or "4070" or "4077";
            bool? result=!or && !xor;
            foreach(int i in inputs)result=xor?result^pin(i):or?result|pin(i):result&pin(i);
            if(code is "00" or "02" or "03" or "10" or "20" or "26" or "27" or "30" or "33" or "38"
                or "132" or "266" or "4001" or "4002" or "4011" or "4012" or "4023" or "4025" or "4077" or "4093")
                result=!result;
            emit(output,result);
        }
        void Decode(int? address,bool? enable,bool invert,params int[] outputs)
        {
            for(int i=0;i<outputs.Length;i++)
                emit(outputs[i],((address.HasValue?address==i:(bool?)null)&enable)^invert);
        }
        switch(code)
        {
            case "02":case "33":Gate(1,2,3);Gate(4,5,6);Gate(10,8,9);Gate(13,11,12);break;
            case "04":case "05":case "06":case "07":case "14":case "40106":case "4069":
                foreach(int i in new[]{1,3,5,9,11,13})emit(i<7?i+1:i-1,pin(i)^(code!="07"));break;
            case "4049":case "4050":
                foreach(int i in new[]{3,5,7,9,11,14})emit(i<8?i-1:i+1,pin(i)^(code=="4049"));break;
            case "10":case "11":case "27":
                Gate(12,1,2,13);Gate(6,3,4,5);Gate(8,9,10,11);break;
            case "4023":case "4025":case "4073":case "4075":
                Gate(9,1,2,8);Gate(6,3,4,5);Gate(10,11,12,13);break;
            case "20":case "21":Gate(6,1,2,4,5);Gate(8,9,10,12,13);break;
            case "4002":case "4012":case "4072":case "4082":Gate(1,2,3,4,5);Gate(13,9,10,11,12);break;
            case "30":Gate(8,1,2,3,4,5,6,11,12);break;
            case "4068":
                bool? all=pin(2)&pin(3)&pin(4)&pin(5)&pin(9)&pin(10)&pin(11)&pin(12);
                emit(1,all);emit(13,!all);break;
            case "42":Decode(Bits(15,14,13,12),true,true,1,2,3,4,5,6,7,9,10,11);break;
            case "4028":Decode(Bits(10,13,12,11),true,false,3,14,2,15,1,6,7,4,9,5);break;
            case "85":
                int? a=Bits(10,12,13,15),b=Bits(9,11,14,1);
                if(a==null || b==null){emit(5,null);return;}
                emit(5,a!=b?a>b:!pin(2)&!pin(3));emit(6,a==b & pin(3));emit(7,a!=b?a<b:!pin(4)&!pin(3));break;
            case "125":case "126":
                foreach(int i in new[]{1,4,10,13})
                    if(pin(i)==(code=="126"))emit(i<7?i+2:i-2,pin(i<7?i+1:i-1));
                break;
            case "138":case "238":
                Decode(Bits(1,2,3),!pin(4)&!pin(5)&pin(6),code=="138",15,14,13,12,11,10,9,7);break;
            case "139":
                Decode(Bits(2,3),!pin(1),true,4,5,6,7);Decode(Bits(14,13),!pin(15),true,12,11,10,9);break;
            case "148":
                if(pin(5)==null){emit(6,null);return;}
                int priority=-1;
                if(pin(5)==false)for(int i=7;i>=0;i--)
                {
                    var input=pin(i<4?10+i:i-3);
                    if(input==null){emit(6,null);return;}
                    if(input==false){priority=i;break;}
                }
                emit(14,priority<0);emit(15,pin(5)|(priority>=0));
                for(int i=0;i<3;i++)emit(i==0?9:8-i,priority<0 || (priority&(1<<i))==0);
                break;
            case "151":
                bool? mux=!pin(7)&(Bits(11,10,9) is int select?pin(select<4?4-select:19-select):(bool?)null);
                emit(5,mux);emit(6,!mux);break;
            case "153":
                int? addr=Bits(14,2);
                emit(7,!pin(1)&(addr is int first?pin(6-first):null));
                emit(9,!pin(15)&(addr is int last?pin(10+last):null));break;
            case "157":case "158":
                foreach(int i in new[]{4,7,9,12})
                {
                    int dir=i<8?-1:1;
                    bool? input=pin(1) is bool s?pin(i+dir*(s?1:2)):null;
                    emit(i,(!pin(15)&input)^(code=="158"));
                }
                break;
            case "240":case "241":case "244":
                for(int i=2;i<=8;i+=2)
                {
                    if(pin(1)==false)emit(20-i,pin(i)^(code=="240"));
                    if(pin(19)==(code=="241"))emit(11-i,pin(i+9)^(code=="240"));
                }
                break;
            case "245":
                if(pin(19)==false && pin(1) is bool forward)
                    for(int i=2;i<=9;i++)emit(forward?20-i:i,pin(forward?i:20-i));
                break;
            case "283":
                int? sum=Bits(5,3,14,12)+Bits(6,2,15,11)+Bits(7);
                int[] outputs=[4,1,13,10,9];
                for(int i=0;i<outputs.Length;i++)emit(outputs[i],sum is int total?(total&(1<<i))!=0:null);
                break;
            case "688":
                bool? equal=true;
                foreach(int i in new[]{2,4,6,8,11,13,15,17})equal&=!(pin(i)^pin(i+1));
                emit(19,pin(1)|!equal);break;
            case "266":case "4001":case "4011":case "4070":case "4071":case "4077":case "4081":case "4093":
                Gate(3,1,2);Gate(4,5,6);Gate(10,8,9);Gate(11,12,13);break;
            case "00":case "03":case "08":case "09":case "26":case "32":case "38":case "86":case "132":case "136":
                Gate(3,1,2);Gate(6,4,5);Gate(8,9,10);Gate(11,12,13);break;
            default:throw new DomainError("MODEL_MISSING",code);
        }
    }
}
