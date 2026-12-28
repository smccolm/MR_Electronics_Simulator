using System.Globalization;

namespace Workshop.Core;

public static partial class PartCatalogue
{
    public static string Farads(decimal uf)=>uf<.001m?FormattableString.Invariant($"{uf*1000000:G29} pF"):
        uf<1?FormattableString.Invariant($"{uf*1000:G29} nF"):FormattableString.Invariant($"{uf:G29} µF");

    private static IEnumerable<StockPart> Expansion()
    {
        foreach(var p in Goldmax())yield return p;
        foreach(var p in Discretes())yield return p;
        foreach(var p in ActivePackages())yield return p;
        foreach(var p in ClearLamps())yield return p;
    }

    // KEM C1049 tables 1A/1B and C1050 tables 1A/1B, bulk, matte tin.
    // Use the manufacturer's rows (including the omitted 824 in C31X X7R)
    // and per-column limits, not a Cartesian product of the catalogue filters.
    private static IEnumerable<StockPart> Goldmax()
    {
        int[] c0g=[109,119,129,139,159,169,189,209,229,249,279,309,339,369,399,439,479,519,569,629,689,759,829,919,
            100,110,120,130,150,160,180,200,220,240,270,300,330,360,390,430,470,510,560,620,680,750,820,910,
            101,111,121,131,151,161,181,201,221,241,271,301,331,361,391,431,471,511,561,621,681,751,821,911,
            102,112,122,132,152,162,182,202,222,242,272,302,332,362,392,432,472,512,562,622,682,752,822,912,
            103,123,153,183,223,273,333,393,473,563,683,823,104,124,154,184];
        int[] x7r=[101,121,151,181,221,271,331,391,471,561,681,821,102,122,152,182,222,272,332,392,472,562,682,822,
            103,123,153,183,223,273,333,393,473,563,683,823,104,124,154,184,224,274,334,394,474,564,684,824,105,125,155,185,225];
        int[] volts=[25,50,100,200,250];
        foreach(var (body,h,pitch) in new[]{(315,3.14,2.54),(317,5.08,5.08),(318,5.97,5.08),
            (320,5.84,2.54),(322,6.6,5.08),(323,7.62,5.08),(328,7.62,5.08)})
        foreach(bool stable in new[]{true,false})
        {
            bool small=body<320;
            decimal[] max=stable?(small?[.047m,.022m,.015m,.0091m,.0091m]:[.18m,.15m,.1m,.047m,.047m]):
                (small?[1,1,.22m,.056m,.056m]:[2.2m,2.2m,1,.22m,.22m]);
            string material=stable?"C0G":"X7R";
            string url="https://content.kemet.com/datasheets/KEM_"+(stable?"C1049":"C1050")+"_GOLDMAX_"+material+".pdf";
            foreach(int code in stable?c0g:x7r)
            {
                if(!stable && small && code==824)continue;
                decimal value=(code/10)*((code%10) switch {9=>.0000001m,0=>.000001m,1=>.00001m,2=>.0001m,3=>.001m,4=>.01m,_=>.1m});
                for(int i=0;i<volts.Length;i++)
                {
                    if(value>max[i])continue;
                    string tolerances=stable?(value<.00001m?"D":"FGJK"):(code==225 || small && i==1 && code==105?"KM":"JKM");
                    foreach(char tol in tolerances)
                    {
                        var deviation=tol switch {'D'=>"0.5 pF",'F'=>"1%",'G'=>"2%",'J'=>"5%",'K'=>"10%",_=>"20%"};
                        string number=$"C{body}C{code}{tol}{"3512A"[i]}{(stable?'G':'R')}5TA";
                        yield return new StockPart("Capacitors",number,"KEMET","Ceramic "+material,"C","capacitor",value,
                            $"{Farads(value)}  ±{deviation}  ·  {volts[i]} V","Goldmax C"+body,small?3.81:5.08,small?2.54:3.18,h,
                            pitch==2.54?"2.54 mm":"5.08 mm","Nonpolar · maximum body dimensions",
                            "Nominal C · no bias, ESR or temperature drift",url,
                            [new("1",0,0),new("2",pitch==2.54?1:2,0)]) {PitchMm=pitch,WireMm=.51,LeadMm=7,Volts=volts[i]};
                    }
                }
            }
        }
    }

    private const string Vishay="https://www.vishay.com/docs/";
    private static IEnumerable<StockPart> Discretes()
    {
        foreach(var (prefix,start,label,doc,ratings) in new (string,int,string,string,int[])[]
        {
            ("1N400",1,"Rectifier","88503/1n4001",[50,100,200,400,600,800,1000]),
            ("1N493",3,"Fast rectifier","88508/1n4933",[50,100,200,400,600]),
            ("UF400",1,"Ultrafast rectifier","88755/uf4001",[50,100,200,400,600,800,1000]),
            ("1N581",7,"Schottky rectifier","88525/1n5817",[20,30,40])
        })
        for(int i=0;i<ratings.Length;i++)
        {
            string number=prefix+(start+i)+"-E3/54";
            decimal knee=prefix=="1N581"?.24m:.60m;
            double vf=prefix switch {"1N581"=>new[]{.45,.55,.60}[i],"UF400"=>i<4?1:1.7,"1N493"=>1.2,_=>1.1};
            yield return new StockPart("Rectifiers",number,"Vishay",label,"D","diode",knee,
                $"{ratings[i]} V reverse  ·  1 A average","DO-41",4.65,2.35,2.35,"Axial, formed","Band marks cathode",
                "DC fit at 1 A max Vf · no reverse recovery",Vishay+doc+".pdf",[new("A",0,0),new("K",3,0)])
                {MinSpan=7,WireMm=.785,Volts=ratings[i],Amps=1,Curve=new(vf-(double)knee)};
        }
        double[] vz=[2.4,2.7,3,3.3,3.6,3.9,4.3,4.7,5.1,5.6,6.2,6.8,7.5,8.2,9.1,10,11,12,13,15,16,18,20,22,24,27,30,33,36,39,43,47,51,56,62,68,75];
        double[] ma=[76,69,64,58,53,49,45,41,37,34,31,28,25,23,21,19,17,15.5,14,12.5,11.5,10.5,9.5,8.5,7.5,7,6.5,6,5.5,5,4.5,4,3.7,3.3];
        foreach(bool glass in new[]{true,false})
        for(int i=glass?0:3;i<vz.Length;i++)
        {
            var v=vz[i];
            string code=v.ToString(v<10?"0.0":"0",CultureInfo.InvariantCulture).Replace('.','V');
            string part=glass?"BZX55C"+code:"1N"+(4728+i-3)+"A";
            double test=glass?(v<39?5:2.5):ma[i-3];
            // Finite reverse slope, centred at the specified Vz test point.
            double slope=.01*v/(test*.001);
            yield return new StockPart("Diodes",part+"-TAP","Vishay","Zener diode","D","diode",.65m,
                FormattableString.Invariant($"{v} V @ {test} mA · {(glass?.5:1.3)} W"),glass?"DO-35":"DO-41",
                glass?3.45:4.65,glass?1.75:2.35,glass?1.75:2.35,"Axial, formed","Band marks K · reverse to regulate",
                "Nominal Zener clamp · estimated slope",Vishay+(glass?"85604/bzx55":"85816/1n4728a")+".pdf",
                [new("A",0,0),new("K",3,0)]){WireMm=glass?.5:.79,MinSpan=glass?5:7,Volts=v,Watts=glass?.5:1.3,Amps=.2,
                    Curve=new(glass?4.25:2.75,v*.99,slope)};
        }
    }

    private static IEnumerable<StockPart> ActivePackages()
    {
        string[] dual=["1Y","1−","1+","V−","2+","2−","2Y","V+"];
        string[] quad=["1Y","1−","1+","V+","2+","2−","2Y","3Y","3−","3+","V−","4+","4−","4Y"];
        foreach(bool two in new[]{true,false})
        foreach(string id in (two?"LM258AP LM258P LM2904P LM358AP LM358P":
            "LM224AN LM224KAN LM224KN LM224N LM2902KN LM2902N LM324AN LM324KAN LM324KN LM324N").Split(' '))
        {
            var names=two?dual:quad;
            int n=names.Length;
            yield return new StockPart("Op-amps",id,"Texas Instruments",two?"Dual op-amp":"Quad op-amp","U","opamp",0,
                (two?"2":"4")+" amplifiers · 3–30 V model","PDIP-"+n,two?9.81:19.3,6.35,4.3,
                "2.54 × 7.62 mm","Notch faces pin 1 · Y = output",
                "DC gain + output limits · no slew or offset",
                "https://www.ti.com/lit/ds/symlink/"+(two?"lm358":"lm324")+".pdf",
                [..names.Select((name,i)=>new StockPin(name,i<n/2?i:n-1-i,i<n/2?0:-3))]) {Volts=30};
        }
        foreach(var (bin,min,max) in new[]{(1,40,80),(2,63,125),(3,100,200),(4,160,320),(7,80,160),(8,130,260),(9,200,400)})
            yield return new StockPart("Optoelectronics","VO617A-"+bin,"Vishay","Optocoupler","U","opto",min*.01m,
                $"CTR {min}–{max}% @ 5 mA · 80 V","DIP-4",4.58,6.5,3.5,"2.54 × 7.62 mm","Dot at anode · isolated transistor",
                "Minimum CTR · static saturation, no delay",Vishay+"83430/vo617a.pdf",
                [new("A",0,0),new("K",1,0),new("E",1,-3),new("C",0,-3)]){Volts=80,Amps=.05};
        foreach(var (id,ratio,opening) in new[]{("2103",.2m,"1"),("2202",.1m,"0.5"),("2300",.025m,"0.25")})
            yield return new StockPart("Optoelectronics","TCST"+id,"Vishay","Optical switch","U","slot",ratio,
                FormattableString.Invariant($"3.1 mm gap · {ratio*20:G29} mA typical @ 20 mA"),"Slotted",6.3,24.5,10.8,
                "2.54 × 7.62 mm","Emitter + at pin 1 · "+opening+" mm aperture",
                "Beam clear or blocked · static transfer",Vishay+"81147/tcst2103.pdf",
                [new("A",0,0),new("K",1,0),new("C",1,-3),new("E",0,-3)]){Volts=70,Amps=.1};
        foreach(var (digit,volts) in new[]{(0,30),(1,60),(2,100),(4,200)})
            yield return new StockPart("Thyristors","2N506"+digit+"G","onsemi","Sensitive gate SCR","Q","scr",0,
                $"{volts} V · 0.8 A RMS · 200 µA gate","TO-92",4.83,3.69,4.825,
                "1.27 mm formed to 2.54 mm","Flat face · K, gate, anode",
                "Gate trigger and holding current · no dv/dt",
                "https://www.onsemi.com/download/data-sheet/pdf/2n5060-d.pdf",
                [new("K",0,0),new("G",1,0),new("A",2,0)]){Volts=volts,Amps=.8};
    }

    private static IEnumerable<StockPart> ClearLamps()
    {
        foreach(var (suffix,name,tint,vf,test,max) in new[]{
            ("EC","Red","ff2915",1.9m,10,30),("GC","Green","59dd2d",2m,10,25),("YC","Yellow","ffcf12",1.95m,10,30),
            ("SGC","Bright green","6ee229",2.2m,20,25),("SYC","Bright yellow","ffcd14",2m,20,30),
            ("QBC/D","Blue","227aff",3.3m,20,30),("QBC/F","Blue","227aff",3.3m,20,30),("QBC/G","Blue","227aff",3.3m,20,30)})
        foreach(int mm in new[]{3,5})
        {
            if(mm==5 && suffix.StartsWith("Q"))continue;
            var number=(mm==3?"WP710A10":"WP7113")+suffix;
            var pdf=number=="WP7113EC"?"wp7113ec":number.Replace('/','-');
            double rim=mm==3?3.2:5.9;
            yield return new StockPart("LEDs",number,"Kingbright",name+" "+mm+" mm LED","LED","diode",vf-.01m*test,
                FormattableString.Invariant($"{vf} V typ @ {test} mA · {max} mA max"),"Clear",rim,rim,mm==3?5.4:8.6,
                "2.54 mm","Flat marks cathode (−)","10 Ω slope at test point · add resistor",
                "https://www.kingbrightusa.com/images/catalog/SPEC/"+pdf+".pdf",[new("A",0,0),new("K",1,0)])
                {PitchMm=2.54,LeadMm=27,Volts=5,Amps=max*.001,Tint=tint};
        }
    }
}
