namespace Workshop.Core;

public static partial class PartCatalogue
{
    private const string TiSheet="https://www.ti.com/lit/ds/symlink/";
    private static StockPart Inline(string group,string id,string maker,string name,string model,string rating,
        string fidelity,string url,string pinList,double length,double width=6.35,double height=4.3)
    {
        string[] names=pinList.Split(' ');
        int n=names.Length;
        return new(group,id,maker,name,"U",model,0,rating,"PDIP-"+n,length,width,height,
            "2.54 × 7.62 mm","Notch faces pins 1 and "+n,fidelity,url,
            [..names.Select((label,i)=>new StockPin(label,i<n/2?i:n-1-i,i<n/2?0:-3))])
            {Reviewed="2026-12-28"};
    }

    private static IEnumerable<StockPart> TimerStock()
    {
        const string single="GND TRIG OUT RESET CONT THR DIS VCC";
        const string dual="DIS1 THR1 CV1 RST1 OUT1 TR1 GND TR2 OUT2 RST2 CV2 THR2 DIS2 VCC";
        const string philips="https://www.one-electron.com/Archives/Semi/Signetics/Signetics%201973%20555%20556%20Timers.pdf";
        const string renesas="https://www.renesas.com/en/document/dst/icm7555-icm7556-datasheet";
        StockPart Timer(string id,string maker,string sheet,bool pair=false,bool cmos=false,double min=4.5,double max=16)
            =>Inline("Timers",id,maker,pair?"Dual 556 timer":"555 timer","timer",
                FormattableString.Invariant($"{(cmos?"CMOS":"Bipolar")} · {min}–{max} V model"),
                "RC latch + discharge · 10 µs steps, nominal drive",
                sheet,pair?dual:single,pair?19.3:9.81)
                with {MinVolts=min,Volts=max,Polarity=cmos?"CMOS":"Bipolar"};
        const string ti="Texas Instruments";
        foreach(var id in new[]{"NE555P","SA555P","SE555P"})yield return Timer(id,ti,TiSheet+"ne555.pdf");
        foreach(var id in new[]{"NE555V","SE555V"})yield return Timer(id,"Signetics",philips);
        yield return Timer("TLC555CP",ti,TiSheet+"tlc555.pdf",false,true,2,15);
        yield return Timer("LMC555CN",ti,TiSheet+"lmc555.pdf",false,true,1.5,12);
        yield return Timer("ICM7555IPA","Intersil",renesas,false,true,2,18);
        yield return Timer("ICM7556IPD","Intersil",renesas,true,true,2,18);
        yield return Timer("NE555N","STMicroelectronics","https://datasheet.octopart.com/NE555N-STMicroelectronics-datasheet-7269381.pdf");
        yield return Timer("NE556N",ti,TiSheet+"ne556.pdf",true);
        yield return Timer("LM556CN","National Semiconductor","https://www.futurlec.com/Datasheet/Linear/LM556N.pdf",true);
    }
}
