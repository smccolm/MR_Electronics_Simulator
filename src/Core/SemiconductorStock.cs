using System.Collections.Immutable;
using System.Globalization;

namespace Workshop.Core;

public static partial class PartCatalogue
{
    // In each table, one row per electrical selection, in front-view lead
    // order. Tape, bulk and finish alternatives are not counted separately.
    private const string On="https://www.onsemi.com/download/data-sheet/pdf/";
    private const string St="https://www.st.com/resource/en/datasheet/";
    private static ImmutableArray<StockPin> Leads(string labels)=>
        [..labels.Split(' ').Select((s,i)=>new StockPin(s,i,0))];

    private static IEnumerable<StockPart> SemiconductorStock()
    {
        foreach(var item in Bipolars())yield return item;
        foreach(var item in Mosfets())yield return item;
        foreach(var item in Regulators())yield return item;
        foreach(var (id,r) in new[]{("ULN2003AN",2700),("ULN2003AIN",2700),("ULN2004AN",10500)})
        {
            // Seven independent low-side drivers with flyback diodes to COM.
            string[] labels=["1B","2B","3B","4B","5B","6B","7B","E","COM","7C","6C","5C","4C","3C","2C","1C"];
            yield return new StockPart("Drivers",id,"Texas Instruments","Darlington array","U","driver",r,
                $"7 sinks · 50 V · {r/1000.0:G} kΩ input","PDIP-16",19.3,6.35,4.3,"2.54 × 7.62 mm",
                "E = return · COM = clamp rail","Static Darlington sinks + clamp diodes",
                "https://www.ti.com/lit/ds/symlink/uln2003a.pdf",
                [..labels.Select((label,i)=>new StockPin(label,i<8?i:15-i,i<8?0:-3))]){Volts=50,Amps=.5};
        }
    }

    private static IEnumerable<StockPart> Bipolars()
    {
        // Order, source, polarity, pin sequence, Vce, Ic (mA), representative
        // gain for the static model. Darlington pairs use two Vbe drops.
        (string Id,string Document,bool P,string Pins,int V,int Ma,int Gain)[] parts=[
            ("2N3904BU","2n3904",false,"E B C",40,200,150),
            ("2N3906BU","2n3906",true,"E B C",40,200,150),
            ("2N4401G","2n4401",false,"E B C",40,600,150),
            ("2N4403G","2n4403",true,"E B C",40,600,150),
            ("2N5087G","2n5087",true,"E B C",50,50,350),
            ("2N5401G","2n5401",true,"E B C",150,600,100),
            ("2N5551BU","2n5551t",false,"E B C",160,600,120),
            ("2N5551YBU","2n5551t",false,"E B C",160,600,200),
            ("PN2222ABU","pn2222a",false,"E B C",40,1000,100),
            ("P2N2222AG","p2n2222a",false,"C B E",40,600,100),
            ("KSP2907ABU","ksp2907a",true,"E B C",60,600,120),
            ("KSP2907ACTA","ksp2907a",true,"E C B",60,600,120),
            ("KSA1015YTA","ksa1015",true,"E C B",50,150,170),
            ("KSA1015GRTA","ksa1015",true,"E C B",50,150,300),
            ("KSC1815YTA","ksc1815",false,"E C B",50,150,170),
            ("BC327BU","bc327",true,"C B E",45,800,200),
            ("BC32725BU","bc327",true,"C B E",45,800,220),
            ("BC32740BU","bc327",true,"C B E",45,800,400),
            ("BC546BG","bc546",false,"C B E",65,100,290),
            ("BC547ARLG","bc546",false,"C B E",45,100,160),
            ("BC547BG","bc546",false,"C B E",45,100,290),
            ("BC547CG","bc546",false,"C B E",45,100,500),
            ("BC548BG","bc546",false,"C B E",30,100,290),
            ("BC548CG","bc546",false,"C B E",30,100,500),
            ("BC556BG","bc556b",true,"C B E",65,100,290),
            ("BC557AZL1G","bc556b",true,"C B E",45,100,160),
            ("BC557BG","bc556b",true,"C B E",45,100,290),
            ("BC557CG","bc556b",true,"C B E",45,100,500),
            ("BC558BRLG","bc556b",true,"C B E",30,100,290),
            ("MPSA05G","mpsa05",false,"E B C",60,500,100),
            ("MPSA06G","mpsa05",false,"E B C",80,500,100),
            ("MPSA55G","mpsa05",true,"E B C",60,500,100),
            ("MPSA56G","mpsa05",true,"E B C",80,500,100),
            ("MPSA13G","mpsa13",false,"E B C",30,500,5000),
            ("MPSA14G","mpsa13",false,"E B C",30,500,10000),
            ("MPSA18G","mpsa18",false,"E B C",45,200,600),
            ("MPSA20G","mpsa20",false,"E B C",40,100,100),
            ("MPSA27G","mpsa27",false,"E B C",60,500,10000),
            ("MPSA42G","mpsa42",false,"E B C",300,500,60),
            ("MPSA92G","mpsa92",true,"E B C",300,500,60),
            ("MPSA93G","mpsa92",true,"E B C",200,500,60)
        ];
        StockPart Bjt(string id,string doc,bool p,string pins,int volts,int ma,int gain,bool power=false)
        {
            string type=p?"PNP":"NPN";
            bool pair=gain>=1000;
            return new StockPart("Transistors",id,"onsemi",type+(pair?" Darlington":" BJT"),"Q","bjt",gain,
                FormattableString.Invariant($"{volts} V · {ma*.001:G4} A · β model {gain}"),
                power?"TO-220":"TO-92",power?10.16:4.83,power?4.5:3.69,power?15.6:4.825,
                power?"2.54 mm":"1.27 mm formed to 2.54 mm",pins+(power?" · tab at collector":" · flat face"),
                "Base current + saturation · fixed gain",On+doc+"-d.pdf",Leads(pins))
                {Volts=volts,Amps=ma*.001,Polarity=type,Threshold=pair?1.2:.62,Resistance=pair?1:power?.15:1.5};
        }
        foreach(var t in parts)yield return Bjt(t.Id,t.Document,t.P,t.Pins,t.V,t.Ma,t.Gain);
        foreach(int family in new[]{31,32,41,42})
        for(int i=0;i<4;i++)
            yield return Bjt("TIP"+family+new[]{"","A","B","C"}[i]+"G",family<40?"tip31a":"tip41a",
                family%2==0,"B C E",40+20*i,family<40?3000:6000,35,true);
        foreach(int number in new[]{120,121,122,125,126,127})
            yield return Bjt("TIP"+number+"G","tip120",number>=125,"B C E",60+20*(number%5),5000,1000,true);
    }

    private static IEnumerable<StockPart> Mosfets()
    {
        // Vds, Id at the specified test temperature, Rds(on) limit in
        // milliohms at |Vgs| = 10 V and typical/midpoint threshold in V.
        (string Id,int V,double A,double MilliOhms,double Vt)[] rows=[
            ("2N7000G",60,.2,5000,1.9),("BS170",60,.5,5000,2),
            ("FQP10N60C",600,9.5,730,3),("FQP12N60C",600,12,650,3),
            ("FQP13N10",100,12.8,180,3),("FQP13N50C",500,13,480,3),
            ("FQP16N25C",250,15.6,270,3),("FQP19N20",200,19.4,150,4),
            ("FQP20N06",60,20,60,3),("FQP22N30",300,21,160,4),
            ("FQP30N06",60,30,40,3),("FQP30N06L",60,32,35,1.75),
            ("FQP33N10",100,33,52,3),("FQP34N20",200,31,75,4),
            ("FQP3N60C",600,3,3400,3),("FQP44N10",100,43.5,39,3),
            ("FQP50N06",60,50,22,3),("FQP50N06L",60,52.4,21,1.75),
            ("FQP55N10",100,55,26,3),("FQP65N06",60,65,16,3),
            ("FQP6N40C",400,6,1000,3),("FQP85N06",60,85,10,3),
            ("FQP8N60C",600,7.5,1200,3),("FQP9N50C",500,9,800,3),
            ("FQP17P06",-60,17,120,3),("FQP27P06",-60,27,70,3),
            ("FQP3P20",-200,2.8,2700,4),("FQP47P06",-60,47,26,3),
            ("FQP7P06",-60,7,410,3),("FQP8P10",-100,8,530,3),("FQP9P25",-250,9.4,620,4),
            ("IRF510PbF",100,5.6,540,3),("IRF520PbF",100,9.2,270,3),("IRF530PbF",100,14,160,3),
            ("IRF540PbF",100,28,77,3),("IRF610PbF",200,3.3,1500,3),
            ("IRFZ44PbF",60,50,28,3),("IRF9540PbF",-100,19,200,3),
            ("STP100NF04",40,120,4.6,3),("STP10NK60Z",600,10,750,3.75),
            ("STP10NK80Z",800,9,900,3.75),("STP11NK50Z",500,10,520,3.75),
            ("STP140NF55",55,80,8,3),("STP16NF06",60,16,100,3),
            ("STP20NM60",600,20,290,4),("STP36NF06L",60,30,40,1.75),
            ("STP40NF03L",30,40,22,1.7),("STP40NF10",100,50,28,3),
            ("STP55NF06",60,50,18,3),("STP55NF06L",60,55,18,1.7),
            ("STP5NK60Z",600,5,1600,3.75),("STP5NK80Z",800,4.3,2400,3.75),
            ("STP60NF06",60,60,16,3),("STP60NF10",100,80,23,3),
            ("STP65NF06",60,60,14,3),("STP6NK60Z",600,6,1200,3.75),
            ("STP75NF75",75,80,11,3),("STP80NF55-06",55,80,6.5,3),("STP9NK50Z",500,7.2,850,3.75)
        ];
        foreach(var (id,v,a,r,vt) in rows)
        {
            string pins=id switch{"2N7000G"=>"S G D","BS170"=>"D G S",_=>"G D S"};
            bool small=pins!="G D S",st=id.StartsWith("STP",StringComparison.Ordinal);
            string type=v<0?"P":"N";
            string? document=id switch{
                "IRF510PbF"=>"91015/irf510","IRF520PbF"=>"91017/irf520","IRF530PbF"=>"91019/irf530",
                "IRF540PbF"=>"91021/irf540","IRF610PbF"=>"91023/irf610","IRFZ44PbF"=>"91291/irfz44",
                "IRF9540PbF"=>"91078/91078",_=>null};
            string link=document!=null?Vishay+document+".pdf":st?St+id.ToLowerInvariant()+".pdf":
                On+(id=="2N7000G"?"2n7000":id.ToLowerInvariant())+"-d.pdf";
            yield return new StockPart("MOSFETs",id,document!=null?"Vishay":st?"STMicroelectronics":"onsemi",
                type+"-channel MOSFET","Q","mosfet",(decimal)vt,
                FormattableString.Invariant($"{v} V · {a} A · {r} mΩ at {type} 10 V").Replace("at N ","at ").Replace("at P ","at −"),
                small?"TO-92":"TO-220",small?4.83:10.16,small?3.69:4.5,small?4.825:15.6,
                small?"1.27 mm formed to 2.54 mm":"2.54 mm",pins+(small?" · flat face":" · tab at drain"),
                FormattableString.Invariant($"Vth model {vt} V · DC + body diode"),link,Leads(pins))
                {Volts=Math.Abs(v),Amps=a,Polarity=type,Threshold=vt,Resistance=r*.001};
        }
    }

    private static IEnumerable<StockPart> Regulators()
    {
        foreach(bool ti in new[]{false,true})
        foreach(double v in ti?new double[]{5,12,15}:new double[]{5,6,8,8.5,9,12,15,18,24,-5,-8,-12,-15})
        {
            string family=v>0?"78":"79",digits=(v==8.5?85:Math.Abs(v)).ToString("00",CultureInfo.InvariantCulture);
            string number=ti?"LM78"+digits+"CT/NOPB":"L"+family+digits+"CV";
            string pins=v>0?"IN GND OUT":"GND IN OUT";
            yield return new StockPart("Regulators",number,ti?"Texas Instruments":"STMicroelectronics",
                "Linear regulator","U","regulator",(decimal)v,FormattableString.Invariant($"{v} V fixed · 1 A model"),
                "TO-220",10.16,4.5,15.5,"2.54 mm",pins+(v>0?" · tab at ground":" · tab at input"),
                "2 V dropout estimate · no thermal model",
                ti?"https://www.ti.com/lit/ds/symlink/lm7800.pdf":St+"l"+family+".pdf",Leads(pins))
                {Volts=v==24?40:35,Amps=1,Polarity=v>0?"+":"−"};
        }
    }
}
