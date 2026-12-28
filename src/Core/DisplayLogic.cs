namespace Workshop.Core;

// Each output is a separate electrical branch. Pin order below is a..g.
// The counter and BCD families draw different glyphs for six and nine.
internal static class DisplayLogic
{
    private static readonly int[] Counter=[10,12,13,9,11,6,7];
    private static readonly int[] Latch=[13,12,11,10,9,15,14];
    private static readonly int[] Phase=[9,10,11,12,13,15,14];
    private static readonly int[] Digits=[63,6,91,79,102,109,125,7,127,111];
    private static readonly int[] Legacy=[63,6,91,79,102,109,124,7,127,103,88,76,98,105,120,0];

    private static int[] Outputs(string part)=>part switch
    {
        "CD4026BE" or "CD4033BE"=>Counter,
        "CD4543BE"=>Phase,
        _=>Latch
    };

    public static void Connect(List<Device> devices,StockPart part,string id,PackagePin package,Func<int,string> pin)
    {
        string kind=part.Number;
        var bus=new ClockBus(id,kind,[..Enumerable.Range(1,16).Select(pin)]);
        bool counter=Outputs(kind)==Counter,ttl=kind.StartsWith("SN",StringComparison.Ordinal);
        for(int i=1;i<=16;i++)
        {
            if(i==8)continue;
            bool segment=Outputs(kind).Contains(i);
            bool bidirectional=ttl && i==4;
            bool output=segment || bidirectional || counter && (i is 4 or 5 || i==14 && kind=="CD4026BE");
            if(output)
            {
                devices.Add(new(id+"."+i,"digital",pin(i),pin(8),i,Package:package)
                {Control=new(pin(16),pin(8),pin(16)),Bus=bus,Curve=new(part.OutputOhms)});
            }
            if(!output || bidirectional || ttl && kind=="SN74LS48N" && segment)
            {
                // BI/RBO is wired AND. The '48 has a separate pull-up
                // on each output. A released '47 never sources current.
                bool pull=ttl && i!=16;
                devices.Add(new(id+".bias"+i,"resistor",pin(i),pin(pull?16:8),
                    pull?(segment?2000:20000):1000000000));
            }
        }
    }

    public static void Sample(string part,bool[] high,bool[] last,ref int digit,Action<int,bool,bool> set)
    {
        var pins=Outputs(part);
        int Bcd(int a,int b,int c,int d)=>(high[a]?1:0)|(high[b]?2:0)|(high[c]?4:0)|(high[d]?8:0);
        bool ttl=part.StartsWith("SN",StringComparison.Ordinal);
        int mask;
        if(pins==Counter)
        {
            if(high[15])digit=0;
            else if(high[1] && !high[2] && (!last[1] || last[2]))digit=(digit+1)%10;
            mask=Digits[digit];
            set(5,digit<5,true);
            if(part=="CD4026BE")
            {
                set(4,high[3],true);
                set(14,digit!=2,true);
                if(!high[3])mask=0;
            }
            else
            {
                bool show=high[3] || digit!=0;
                set(4,show,true);
                if(high[14])mask=127;
                else if(!show)mask=0;
            }
        }
        else if(pins==Phase)
        {
            if(high[1])digit=Bcd(5,3,2,4);
            mask=high[7] || digit>9?0:Digits[digit];
            if(high[6])mask^=127;
        }
        else if(ttl)
        {
            digit=Bcd(7,1,2,6);
            bool ripple=high[3] && !high[5] && digit==0;
            set(4,false,ripple);
            mask=!high[4] || ripple?0:!high[3]?127:Legacy[digit];
        }
        else
        {
            if(!high[5])digit=Bcd(7,1,2,6);
            mask=!high[3]?127:!high[4] || digit>9?0:Legacy[digit];
        }
        for(int i=0;i<7;i++)
        {
            bool on=(mask&(1<<i))!=0;
            if(ttl)set(pins[i],false,part=="SN74LS48N"?!on:on);
            else set(pins[i],on,true);
        }
    }
}
