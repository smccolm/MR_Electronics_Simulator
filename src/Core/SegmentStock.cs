namespace Workshop.Core;

public static partial class PartCatalogue
{
    // Pin numbers along the bottom row first, then back along the
    // opposite row. The 39 series is turned a quarter turn on the grid.
    private static IEnumerable<StockPart> SegmentStock()
    {
        foreach(bool dual in new[]{false,true})
        foreach(bool small in new[]{false,true})
        foreach(bool anode in new[]{false,true})
        foreach(var (suffix,color,tint,vf) in new[]{
            ("EWA","Red","ff2715",1.90m),("GWA","Green","70ff31",2.00m),("YWA","Yellow","ffba0c",1.95m)})
        {
            if(small && (dual || suffix!="EWA") || dual && suffix=="YWA")continue;
            string common=anode?"CA":"CC",polarity=anode?"common anode":"common cathode";
            string id=(dual?"D":"S")+(anode?"A":"C")+(small?"39":"56")+"-11"+suffix;
            string pinList=dual?"1e 1d 1c 1dp 2e 2d 2g 2c 2dp 2b 2a 2f 2COM 1COM 1b 1a 1g 1f":
                small?"g f COM e d dp c COM b a":"e d COM c dp b a COM f g";
            var pins=pinList.Replace("COM",common).Split(' ');
            int count=pins.Length;
            yield return new StockPart("Displays",id,"Kingbright",color+(dual?" dual":"")+" 7-segment","DS","display",0,
                id=="SA39-11EWA"?"9.9 mm · common anode · 2 V at 20 mA":
                FormattableString.Invariant($"{(small?"9.9":"14.22")} mm · {polarity} · {vf:0.##} V at 10 mA"),
                (dual?"Dual":"Single")+" "+count+"-pin",small?13:dual?25:12.7,small?10:19.05,small?7:8,
                small?"2.54 × 7.62 mm":"2.54 × 15.24 mm",
                dual?$"{common}1 pin 14 · {common}2 pin 13 · separate digits":$"Pins 3 and 8 share the {polarity}",
                "One resistor per segment · nominal LED curve",
                "https://www.kingbrightusa.com/images/catalog/spec/"+id+".pdf",
                [..pins.Select((label,i)=>new StockPin(label,i<count/2?i:count-1-i,i<count/2?0:small?-3:-6))],
                Reviewed:"2026-12-28")
            {
                Tint=tint,Polarity=common,Threshold=(double)(vf-.10m),Curve=new(10),
                Amps=suffix=="GWA"?.025:.030,Volts=5,MinVolts=0
            };
        }
        const string counter="CLK INH DEI DEO CO f g VSS d a e b c UCS MR VDD";
        const string bcd="B C /LT /BI LE D A GND e d c b a g f VCC";
        const string ttl="B C /LT /BI /RBI D A GND e d c b a g f VCC";
        foreach(var (number,name,labels,kind,sheet,ohms) in new[]{
            ("CD4026BE","Decade counter",counter,"Enable high · common cathode","cd4026b",400),
            ("CD4033BE","Decade counter","CLK INH RBI RBO CO f g VSS d a e b c LT MR VDD","Ripple blanking · common cathode","cd4026b",400),
            ("CD4511BE","BCD latch",bcd,"Common cathode · active high","cd4511b",80),
            ("CD74HC4511E","HC BCD latch",bcd,"Common cathode · active high","cd74hc4511",40),
            ("CD74HCT4511E","HCT BCD latch",bcd,"Common cathode · TTL inputs","cd74hc4511",40),
            ("CD4543BE","BCD latch","LD C B D A PH BI VSS a b c d e g f VDD","Phase selects polarity","cd4543b",450),
            ("SN7447AN","BCD decoder",ttl,"Common anode · open collector","sn74ls47",12),
            ("SN74LS47N","BCD decoder",ttl,"Common anode · open collector","sn74ls47",20),
            ("SN74LS48N","BCD decoder",ttl,"Common cathode · 2 kΩ pull-ups","sn74ls47",30)})
        {
            bool ls=number.StartsWith("SN",StringComparison.Ordinal);
            bool hc=number.StartsWith("CD74",StringComparison.Ordinal);
            bool hct=number=="CD74HCT4511E";
            double low=ls?4.75:hct?4.5:hc?2:3,high=ls?5.25:hct?5.5:hc?6:18;
            yield return Inline("Displays",number,"Texas Instruments",name+" · 7-segment driver","sequence",
                FormattableString.Invariant($"{kind} · {low}–{high} V"),"10 µs samples · nominal output resistance",
                TiSheet+sheet+".pdf",labels,19.31) with {MinVolts=low,Volts=high,OutputOhms=ohms};
        }
    }
}
