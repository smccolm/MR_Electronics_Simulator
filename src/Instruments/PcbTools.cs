using Workshop.Core;
using Workshop.Projects;
using System.Text.Json;

namespace Workshop.Instruments;

public record PcbRequest(string Operation="inspect",Guid? ProjectId=null,long? Revision=null,
    PcbStep[]? Preview=null,string? Document=null);

public static class PcbTools
{
    public static (bool Ok,string Json) Execute(string path,string json)
    {
        try
        {
            if(json.Length>1500000)throw new DomainError("REQUEST_LIMIT");
            var q=Wire.Decode<PcbRequest>(json);
            var view=Bridge.Invoke(path,new Request(Operation.Replay,ProjectId:q.ProjectId,AtRevision:q.Revision));
            if(!view.Ok)return(false,Wire.Encode(view));
            var c=view.Circuit!;var layout=c.Layout;
            if(q.Preview is {Length:>32})throw new DomainError("PCB_BATCH");
            foreach(var step in q.Preview??[])layout=Pcb.Apply(layout,step);
            var b=Pcb.Build(layout);
            var check=CopperCheck.Inspect(layout,b);
            (bool,string) Return(object result)=>(true,Wire.Encode(new{ok=true,view.ProjectId,view.Revision,result}));
            if(q.Operation=="import")
            {
                var data=Kicad.Read(q.Document??"");
                bool matches=check.Placed && Kicad.Same(Kicad.Read(Kicad.Export(layout)),data);
                return Return(new{data,matches,units="nm"});
            }
            if(q.Operation=="export")return Return(new{document=Kicad.Export(layout),check.Ok,units="mm",
                losses=new[]{"Refill planes in KiCad","No view settings, schematic behavior, 3D models or manufacturing stack tolerances"}});
            if(q.Operation=="plans")return Return(CopperCheck.Plans(layout));
            if(q.Operation=="check")return Return(check);
            if(q.Operation!="inspect")throw new DomainError("UNKNOWN_OPERATION");
            var page=c.Digital?.Module=="Xor"?c.Digital:LogicDesign.Demo(c,"Xor");
            var intended=DigitalEngine.Run(c,page);
            return Return(new{layout,board=b,units="nm",packages=Pcb.Packages,check,view.Views,
                intended=intended.Final,verifiedOutput=check.Ok && intended.Complete?intended.Final["Y"].ToString():null});
        }
        catch(DomainError e){return(false,Wire.Encode(new{ok=false,code=e.Code,detail=e.Message}));}
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException or OverflowException)
        {return(false,Wire.Encode(new{ok=false,code=e is JsonException?"INVALID_JSON":"PCB_IO"}));}
    }
}
