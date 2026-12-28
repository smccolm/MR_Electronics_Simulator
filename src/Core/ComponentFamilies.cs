namespace Workshop.Core;

public static partial class PartCatalogue
{
    // Each family follows a manufacturer's ordering table. The catalogue is
    // offline and deterministic. Distributor stock is deliberately not inferred.
    private static IEnumerable<StockPart> Families()
    {
        foreach(var p in Film())yield return p;
        foreach(var p in Cans())yield return p;
        foreach(var p in RadialElectrolytics())yield return p;
        foreach(var p in Lamps())yield return p;

        foreach(var (type,gate) in new[]{("08","AND"),("32","OR"),("86","XOR")})
            yield return new("Chips","SN74HC"+type+"N","Texas Instruments","Quad "+gate,"U",gate.ToLowerInvariant(),0,
                $"4 × 2-input {gate}   ·   2–6 V","PDIP-14",19.3,6.35,4.3,"2.54 × 7.62 mm","Notch faces pins 1 and 14",
                "Static logic, rail inputs, no gate delay","https://www.ti.com/lit/ds/symlink/sn74hc"+type+".pdf",Dip());

        foreach(var (number,doc) in new[]{("1N914","85622"),("1N4448","81858")})
            yield return new StockPart("Diodes",number+"TAP","Vishay","Switching diode","D","diode",.65m,
                "75 V reverse   ·   300 mA DC max","DO-35",3.4,1.75,1.75,"Axial  →  7.62 mm","Black band marks K",
                "0.65 V knee + 10 Ω, no breakdown",$"https://www.vishay.com/docs/{doc}/{number.ToLowerInvariant()}.pdf",
                [new("A",0,0),new("K",3,0)]) { MinSpan=5 };

        foreach(var (code,height,force,tint) in new[]{
            (1002,4.3,1.47,"f7ce37"),(1005,4.3,2.55,"ed7627"),(1006,4.3,4.9,"cc3734"),
            (1020,5,.98,"202429"),(1022,5,1.47,"969da0"),(1025,5,2.55,"f398a0"),(1026,5,4.9,"4688db"),
            (1060,7,.98,"202429"),(1062,7,1.47,"f7ce37"),(1070,9.5,.98,"202429"),
            (1072,9.5,1.47,"f7ce37"),(1075,9.5,2.55,"ed7627")})
            yield return new StockPart("Switches","B3F-"+code,"Omron","Pushbutton","S","switch",0,
                FormattableString.Invariant($"NO  ·  {force} N  ·  3–24 V DC, 1–50 mA"),"Tactile SPST",6,6,height,
                "4.5 × 6.5  →  5.08 × 7.62 mm","1–2 and 3–4 paired",
                "Press joins both pairs, no bounce","https://components.omron.com/us-en/datasheet_pdf/A070-E1.pdf",
                [new("A",0,0),new("A",0,-3),new("B",2,0),new("B",2,-3)]) { Tint=tint };
    }

    private static IEnumerable<StockPart> Film()
    {
        // E96 plus additional E24 values, Vishay 28766 pp. 3–6 and 13.
        int[] e96=[100,102,105,107,110,113,115,118,121,124,127,130,133,137,140,143,
            147,150,154,158,162,165,169,174,178,182,187,191,196,200,205,210,
            215,221,226,232,237,243,249,255,261,267,274,280,287,294,301,309,
            316,324,332,340,348,357,365,374,383,392,402,412,422,432,442,453,
            464,475,487,499,511,523,536,549,562,576,590,604,619,634,649,665,
            681,698,715,732,750,768,787,806,825,845,866,887,909,931,953,976];
        int[] e24=[100,110,120,130,150,160,180,200,220,240,270,300,330,360,390,430,470,510,560,620,680,750,820,910];
        foreach(var (family,length,diameter,wire,lead,min,watts,packing) in new[]{
            ("MBA0204",3.6,1.6,.5,29,5,.4,"CT"),("MBB0207",6.5,2.5,.6,28,10,.6,"CT"),
            ("MBE0414",11.9,4.2,.8,31,15,1.0,"C1")})
        {
            decimal multiplier=.01m;
            for(int e=-2;e<=5;e++,multiplier*=10)
            foreach(int digits in e96.Union(e24))
            {
                decimal r=digits*multiplier;
                if(r>10000000)continue;
                string number=$"{family}0C{digits}{(10+e)%10}F{packing}00";
                string rating=FormattableString.Invariant($"{Ohms(r)}   ±1%   ·   {watts} W");
                yield return new StockPart("Resistors",number,"Vishay","Metal film","R","resistor",r,rating,
                    "Axial "+family,length,diameter,diameter,"Axial, formed","5 bands · brown = 1%",
                    "Ideal resistance, no thermal drift","https://www.vishay.com/docs/28766/mbxsma.pdf",
                    [new("1",0,0),new("2",(int)Math.Ceiling(min/2.54),0)])
                    { MinSpan=min, WireMm=wire, LeadMm=lead, Watts=watts };
            }
        }
    }
    public static string Ohms(decimal r)=>r>=1000000?FormattableString.Invariant($"{r/1000000:G29} MΩ"):
        r>=1000?FormattableString.Invariant($"{r/1000:G29} kΩ"):FormattableString.Invariant($"{r:G29} Ω");

    private static IEnumerable<StockPart> Cans()
    {
        // KS-A straight leads only. Rows are capacitance code : can diameter.
        foreach(var (code,v,items) in new[]{
            ("0G",4,"330:4 470:4 101:5 221:6.3"),("0J",6.3,"220:4 330:5 470:5 101:6.3 331:8"),
            ("1A",10,"220:5 330:5 470:6.3 101:6.3 221:8"),("1C",16,"100:4 220:5 330:5 470:6.3 101:8"),
            ("1E",25,"4R7:4 220:6.3 330:6.3 101:8"),("1V",35,"3R3:4 4R7:4 100:5 220:6.3 330:8 470:8"),
            ("1H",50,"2R2:4 3R3:4 4R7:5")})
        foreach(var pair in items.Split(' '))
        {
            var fields=pair.Split(':');
            var number="ECEA"+code+"KS"+fields[0];
            var d=double.Parse(fields[1],System.Globalization.CultureInfo.InvariantCulture);
            decimal u=fields[0] switch
            {
                "2R2"=>2.2m,"3R3"=>3.3m,"4R7"=>4.7m,"100"=>10,"220"=>22,"330"=>33,
                "470"=>47,"101"=>100,"221"=>220,"331"=>330,_=>throw new InvalidOperationException()
            };
            var pitch=d==4?1.5:d==5?2:2.5;
            yield return new StockPart("Capacitors",number,"Panasonic","Electrolytic","C","capacitor",u,
                FormattableString.Invariant($"{u} µF  ±20%   ·   {v} V"),"Radial KS-A",d,d,5,
                FormattableString.Invariant($"{pitch} mm, formed"),"Stripe marks negative","Ideal capacitance, no leakage or ESR",
                "https://industrial.panasonic.com/ww/products/pt/aluminum-cap-lead/models/"+number,
                [new("+",0,0),new("−",1,0)]) { PitchMm=pitch, LeadMm=14, WireMm=.45, Volts=v };
        }
    }

    private static IEnumerable<StockPart> RadialElectrolytics()
    {
        static StockPart Can(string number,string maker,string series,decimal uf,double volts,
            double diameter,double height,double pitch,double wire,string sheet)=>
            new("Capacitors",number,maker,"Electrolytic","C","capacitor",uf,
                FormattableString.Invariant($"{Farads(uf)}  ±20%   ·   {volts} V"),"Radial "+series,
                diameter,diameter,height,FormattableString.Invariant($"{pitch} mm, formed"),
                "Pin 1 positive · stripe marks negative","Ideal capacitance, no leakage or ESR",sheet,
                [new("+",0,0),new("−",1,0)],Reviewed:"2026-12-28")
                {PitchMm=pitch,LeadMm=15,WireMm=wire,Volts=volts};

        // Rubycon MH5 standard size table. Each row groups the listed values
        // by voltage and diameter. EFC PET sleeve, straight leads, 5 mm high.
        (double Volts,double Diameter,decimal[] Values)[] mh5=[
            (6.3,4,[22]),(6.3,5,[33,47]),(6.3,6.3,[100]),
            (10,5,[22,33]),(10,6.3,[47,100]),
            (16,4,[10]),(16,5,[22]),(16,6.3,[33,47,100]),
            (25,5,[10]),(25,6.3,[22,33,47]),
            (35,4,[4.7m]),(35,5,[10]),(35,6.3,[22]),
            (50,4,[.47m,1,2.2m,3.3m]),(50,5,[4.7m]),(50,6.3,[10])
        ];
        foreach(var (volts,d,values) in mh5)
        foreach(var uf in values)
        {
            var number=FormattableString.Invariant($"{volts}MH5{uf}MEFC{d}X5");
            yield return Can(number,"Rubycon","MH5 (discontinued)",uf,volts,d,5,d==4?1.5:d==5?2:2.5,.45,
                "https://www.rubycon.co.jp/wp-content/uploads/catalog-aluminum/MH5.pdf");
        }

        foreach(var (number,series,volts) in new[]{
            ("860010672005","WCAP-ATG8",50),("860010772005","WCAP-ATG8",63),("860020672005","WCAP-ATG5",50)})
            yield return Can(number,"Würth Elektronik",series,1,volts,5,11,2,.5,
                $"https://www.we-online.com/components/products/datasheet/{number}.pdf");
    }

    private static IEnumerable<StockPart> Lamps()
    {
        foreach(var (suffix,color,tint,vf,test,max) in new[]{
            ("ID","Red","ea2920",1.9m,10,30),("GD","Green","6bc945",2m,10,25),("YD","Yellow","ffd12c",1.95m,10,30),
            ("QWC/D","White","eff8ff",3.3m,20,30),("QBC/D","Blue","227aff",3.3m,20,30)})
        foreach(int mm in new[]{3,5})
        {
            if(mm==3 && test==20)continue;
            string number=(mm==3?"WP710A10":"WP7113")+suffix;
            string pdf=number switch
            {
                "WP710A10ID"=>"spec/WP710A10ID","WP7113QBC/D"=>"spec/wp7113qbc-d",
                _=>"SPEC/"+number.Replace('/','-')
            };
            double rim=mm==3?3.2:5.9;
            yield return new StockPart("LEDs",number,"Kingbright",color+" "+mm+" mm LED","LED","diode",vf-.01m*test,
                FormattableString.Invariant($"{vf} V typ @ {test} mA  ·  {max} mA DC max"),test==20?"Clear":"Diffused",
                rim,rim,mm==3?5.4:8.6,"2.54 mm","Flat marks cathode (−)",
                "10 Ω slope at test point · add resistor","https://www.kingbrightusa.com/images/catalog/"+pdf+".pdf",
                [new("A",0,0),new("K",1,0)]) { PitchMm=2.54, LeadMm=27, Volts=5, Amps=max*.001, Tint=tint };
        }
    }
}
