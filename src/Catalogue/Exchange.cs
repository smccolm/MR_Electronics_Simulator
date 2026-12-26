using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Workshop.Core;
using Workshop.Instruments;

namespace Workshop.Catalogue;

// Data only. Never send a supplied netlist to a simulator, execute scripts,
// resolve includes, open referenced files or fetch remote assets.
public static class Exchange
{
    public static Manifest Review(Description info,string? format,string? document)
    {
        if(string.IsNullOrWhiteSpace(document) || document.Length>1000000)throw new DomainError("DOCUMENT_SIZE");
        var gaps=new List<string>();
        Model model;
        switch(format)
        {
            case "spice":model=Subcircuit(document,gaps);break;
            case "kicad":
                var map=Kicad.Read(document);
                gaps.AddRange(map.Unsupported);
                gaps.AddRange(map.Losses);
                if(map.Pads.Length==0)gaps.Add("NO_PADS");
                model=new(Board:map);
                break;
            case "circuit-json":
                using(var json=JsonDocument.Parse(document))
                {
                    if(json.RootElement.ValueKind!=JsonValueKind.Array)throw new DomainError("CIRCUIT_JSON");
                    int parts=0,ports=0,traces=0;
                    foreach(var element in json.RootElement.EnumerateArray())
                    {
                        if(element.ValueKind!=JsonValueKind.Object || !element.TryGetProperty("type",out var t))
                            throw new DomainError("CIRCUIT_JSON");
                        switch(t.ToString())
                        {
                            case "source_component":parts++;break;
                            case "source_port":ports++;break;
                            case "source_trace":traces++;break;
                        }
                    }
                    gaps.Add($"EXPERIMENTAL / {parts} components, {ports} ports, {traces} traces");
                    gaps.Add("No validated model or connectivity mapping");
                    model=new();
                }
                break;
            default:throw new DomainError("UNSUPPORTED_FORMAT");
        }
        if(info.Credit?.Reuse=="reference")model=new();
        var original=info.Credit is {Retain:true,Reuse:"local" or "redistribute"}?document:null;
        return new Manifest(info,model,format,Manifest.Hash(document),[..gaps.Distinct()],original).Validate();
    }

    private static decimal? Rating(string value,bool cap)
    {
        var m=Regex.Match(value,@"\A([0-9]+(?:\.[0-9]+)?)(MEG|[KMGUNP])?\z");
        if(!m.Success || !decimal.TryParse(m.Groups[1].Value,NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out var x))return null;
        var scale=m.Groups[2].Value switch
        {
            "G"=>1e9m,"MEG"=>1e6m,"K"=>1e3m,"M"=>1e-3m,"U"=>1e-6m,"N"=>1e-9m,"P"=>1e-12m,_=>1m
        };
        return x*scale*(cap?1000000:1);
    }

    private static Model Subcircuit(string document,List<string> gaps)
    {
        var parts=new List<Passive>();
        var names=new HashSet<string>();
        string[]? ports=null;
        string? name=null;
        bool ended=false;
        int n=0;
        using var input=new StringReader(document);
        while(input.ReadLine() is {} line)
        {
            if(++n>4096 || line.Length>2048 || gaps.Count>128)throw new DomainError("SPICE_LIMIT");
            line=line.Trim().ToUpperInvariant();
            if(line.Length==0 || line.StartsWith('*'))continue;
            string[] words=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            void Loss(string detail)=>gaps.Add($"L{n} / {detail} / {words[0][..Math.Min(40,words[0].Length)]}");
            if(ended){Loss("Trailing data");continue;}
            if(words[0]==".SUBCKT" && ports==null && words.Length is >=3 and <=18)
            {
                name=words[1];ports=words[2..];continue;
            }
            if(words[0]==".ENDS" && ports!=null && (words.Length==1 || words.Length==2 && words[1]==name))
            {ended=true;continue;}
            if(ports==null || words.Length!=4 || line[0] is not ('R' or 'C'))
            {Loss("Unsupported directive or model");continue;}
            if(parts.Count>=128)throw new DomainError("SPICE_LIMIT");
            bool cap=line[0]=='C';
            var value=Rating(words[3],cap);
            if(value==null || (cap?value is <0.001m or >10000:value is <1 or >10000000))
            {Loss("Value or unit outside model");continue;}
            if(!names.Add(words[0])){Loss("Duplicate reference");continue;}
            parts.Add(new(words[0],cap?"capacitor":"resistor",words[1],words[2],value.Value,cap?"uF":"ohm"));
        }
        if(!ended)gaps.Add("Expected one .SUBCKT and matching .ENDS");
        if(parts.Count==0)gaps.Add("No supported devices");
        try
        {
            if(ports!=null)
            {
                if(ports.Distinct().Count()!=ports.Length)gaps.Add("Duplicate port");
                foreach(string port in ports)Circuit.Key(port);
            }
            foreach(var p in parts){Circuit.Key(p.Id);Circuit.Key(p.A);Circuit.Key(p.B);}
        }
        catch(DomainError){gaps.Add("Use named local nodes and references, beginning with a letter");}
        if(ports!=null && (ports.Except(parts.SelectMany(p=>new[]{p.A,p.B})).Any() || parts.Any(p=>p.A==p.B)))
            gaps.Add("Unused port or shorted device");
        return new([..parts],ports);
    }
}
