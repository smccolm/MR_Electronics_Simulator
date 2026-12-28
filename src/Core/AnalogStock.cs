namespace Workshop.Core;

public static partial class PartCatalogue
{
    private static IEnumerable<StockPart> AnalogStock()
    {
        const string ti="Texas Instruments";
        const string st="STMicroelectronics";
        foreach(var (number,maker,map,v,amps,drop,link) in new (string,string,string,decimal,double,double,string)[]{
            ("MCP1700-3302E/TO","Microchip","GND IN OUT",3.3m,.25,.178,
                "https://ww1.microchip.com/downloads/en/DeviceDoc/MCP1700-Data-Sheet-20001826F.pdf"),
            ("L78L05ACZ",st,"OUT GND IN",5,.1,2,St+"l78l.pdf"),
            ("L78L33ACZ",st,"OUT GND IN",3.3m,.1,2,St+"l78l.pdf"),
            ("LD1117V33",st,"GND OUT IN",3.3m,.8,1.1,St+"ld1117.pdf"),
            ("LM2940CT-5.0",ti,"IN GND OUT",5,1,.5,TiSheet+"lm2940-n.pdf"),
            ("LM317T",ti,"ADJ OUT IN",1.25m,1.5,2,TiSheet+"lm317.pdf"),
            ("LM350T",ti,"ADJ OUT IN",1.25m,3,2,TiSheet+"lm350.pdf"),
            ("LM338T",ti,"ADJ OUT IN",1.25m,5,2,TiSheet+"lm338.pdf"),
            ("LM337T",ti,"ADJ IN OUT",-1.25m,1.5,2,TiSheet+"lm337.pdf"),
            ("LM317LZ",ti,"IN OUT ADJ",1.25m,.1,2,TiSheet+"lm317l.pdf")})
        {
            bool small=amps<=.25,adjust=map.Contains("ADJ",StringComparison.Ordinal);
            yield return new StockPart("Regulators",number,maker,adjust?"Adjustable regulator":"Linear regulator","U","regulator",v,
                FormattableString.Invariant($"{v} V {(adjust?"to ADJ":"fixed")} · {amps} A model"),
                small?"TO-92":"TO-220",small?4.6:10.16,small?3.7:4.5,small?4.6:15.5,
                small?"1.27 → 2.54 mm":"2.54 mm",map+" · front view",
                "Nominal dropout · no thermal or bias effects",link,Leads(map))
                {Amps=amps,Volts=maker=="Microchip"?6:35,Threshold=drop,Reviewed="2026-12-28"};
        }
        const string single="OFF1 − + V− OFF2 Y V+ NC";
        const string two="1Y 1− 1+ V− 2+ 2− 2Y V+";
        const string four="1Y 1− 1+ V+ 2+ 2− 2Y 3Y 3− 3+ V− 4+ 4− 4Y";
        const string micro="https://ww1.microchip.com/downloads/aemDocuments/documents/MSLD/ProductDocuments/DataSheets/MCP6001-1R-1U-2-4-1-MHz-Low-Power-Op-Amp-DS20001733L.pdf";
        StockPart Amp(string number,string pins,string data,string maker=ti,bool rail=false)
        {
            string channels=pins==two?"Dual":pins==four?"Quad":"Single";
            return Inline("Op-amps",number,maker,channels+" op-amp","opamp",
                rail?"Rail-to-rail · 1.8–6 V":"Linear gain · nominal output swing",
                "DC approximation · trim, slew and bias omitted",data,pins,pins==four?19.3:9.81)
                with {Polarity=rail?"RR":null};
        }
        yield return Amp("LM308N","COMP1 − + V− NC Y V+ COMP2",
            "https://e2e.ti.com/cfs-file/__key/communityserver-discussions-components-files/14/LM108.pdf","National Semiconductor")
            with { Fidelity="DC only · external compensation ignored" };
        yield return Amp("CA3140E","OFF1 − + V− OFF2 Y V+ STR",
            "https://www.renesas.com/en/document/dst/ca3140-ca3140a-datasheet","Renesas")
            with { Fidelity="DC only · strobe and trim ignored" };
        yield return Amp("CA3130E","OFF1 − + V− OFF2 Y V+ STR",
            "https://www.renesas.com/en/document/dst/ca3130-ca3130a-datasheet","Renesas")
            with { Fidelity="DC only · trim, strobe and compensation ignored" };
        yield return Amp("LM358N",two,St+"lm358.pdf",st);
        yield return Amp("UA741CP",single,TiSheet+"ua741.pdf");
        yield return Amp("LM741CN",single,TiSheet+"lm741.pdf");
        yield return Amp("LF356N",single,TiSheet+"lf356.pdf");
        yield return Amp("LF353N",two,TiSheet+"lf353-n.pdf");
        yield return Amp("NE5532P",two,TiSheet+"ne5532.pdf");
        yield return Amp("NE5534P","BAL1 − + V− COMP Y V+ C/B",TiSheet+"ne5534.pdf");
        yield return Amp("OPA2134PA",two,TiSheet+"opa2134.pdf");
        yield return Amp("OPA2604AP",two,TiSheet+"opa2604.pdf");
        yield return Amp("OP07CP","OFF1 − + V− NC Y V+ OFF2",TiSheet+"op07c.pdf");
        yield return Amp("OP27GP","OFF1 − + V− NC Y V+ OFF2","https://www.analog.com/media/en/technical-documentation/data-sheets/OP27.pdf","Analog Devices");
        yield return Amp("MCP6002-I/P",two,micro,"Microchip",true);
        yield return Amp("MCP6004-I/P",four,micro,"Microchip",true);
        foreach(string family in new[]{"TL07","TL08"})
        {
            string data=TiSheet+family.ToLowerInvariant()+"1.pdf";
            yield return Amp(family+"1CP",single,data);
            yield return Amp(family+"2CP",two,data);
            yield return Amp(family+"4CN",four,data);
        }
        foreach(var id in new[]{"LM393P","LM393N","LM339N","TLC3702CP","LM311P","LM319N"})
        {
            string map=id switch
            {
                "LM339N"=>"2Y 1Y V+ 1− 1+ 2− 2+ 3− 3+ 4− 4+ V− 4Y 3Y",
                "LM311P"=>"E + − V− BAL STR C V+",
                "LM319N"=>"NC NC 1E 1+ 1− V− 1Y 2E 2+ 2− V+ 2Y NC NC",
                _=>two
            };
            bool push=id=="TLC3702CP";
            string file=id switch{"LM319N"=>"lm319-n","TLC3702CP"=>"tlc3702",_=>id[..^1].ToLowerInvariant()};
            yield return Inline("Op-amps",id,id=="LM393N"?st:ti,"Comparator","comparator",
                push?"Push-pull output":"Open collector · add a pull-up",
                "Static comparator · common return, no strobe",
                (id=="LM393N"?St:TiSheet)+file+".pdf",map,map.Split(' ').Length==8?9.81:19.3)
                with {Polarity=push?"push":"collector"};
        }
        yield return Inline("Drivers","ULN2803APG","Toshiba","Darlington array","driver",
            "8 sinks · 50 V · 2.7 kΩ input","Static Darlington sinks + clamp diodes",
            "https://www.mouser.com/catalog/specsheets/uln2803.pdf",
            "1B 2B 3B 4B 5B 6B 7B 8B E COM 8C 7C 6C 5C 4C 3C 2C 1C",22.86,6.4)
            with {Value=2700,Volts=50,Amps=.5};
        yield return Inline("Optoelectronics","PC817C","Sharp","Optocoupler","opto",
            "200% min CTR at 5 mA","Static minimum CTR and saturation",
            "https://www.datasheetq.com/en/pdf-html/79007/Sharp/1page/PC817C.html","A K E C",4.58,6.5,3.5)
            with {Value=2,Volts=35,Amps=.05,Package="DIP-4"};
        foreach(bool high in new[]{false,true})
            yield return Inline("Optoelectronics",high?"4N35":"4N25","Vishay","Optocoupler","opto",
                high?"100% min CTR at 10 mA":"20% min CTR at 10 mA","Base open · static CTR and saturation",
                Vishay+(high?"81181/4n35.pdf":"83725/4n25.pdf"),"A K NC E C B",8.7,6.4,3.5)
                with {Value=high?1:.2m,Volts=high?30:70,Amps=.05,Package="DIP-6"};
    }
}
