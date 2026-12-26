using System.Text.Json;
using Workshop.Core;
using Workshop.Projects;
using Fw=Workshop.Firmware;

namespace Workshop.Instruments;

public record FirmwareRequest(string Operation="inspect",Guid? ProjectId=null,long? Revision=null,string? RequestId=null,
    Fw.Command[]? Commands=null,string? Example=null,uint Address=0x80000000,int Length=64);

public static class FirmwareTools
{
    public static (bool Ok,string Json) Execute(string path,string json)
    {
        try
        {
            if(json.Length>200000)throw new DomainError("REQUEST_LIMIT");
            var q=Wire.Decode<FirmwareRequest>(json);
            if(q.Address<0x80000000 || q.Length is <1 or >256 || q.Address-0x80000000>16384-q.Length)
                throw new DomainError("MEMORY_RANGE");
            Request request;
            switch(q.Operation)
            {
                case "inspect":case "examples":
                    if(q.Commands!=null)throw new DomainError("READ_ONLY");
                    request=new(Operation.Replay,ProjectId:q.ProjectId,AtRevision:q.Revision);
                    break;
                case "preview":case "apply":
                    if(q.Commands is not {Length:>0 and <=16} || q.Commands.Any(c=>c==null))
                        throw new DomainError("FIRMWARE_BATCH");
                    var edits=q.Commands.Select(c=>new Edit(Change.Firmware,"workspace",Program:c)).ToArray();
                    request=new(q.Operation=="preview"?Operation.Preview:Operation.Apply,q.Revision,q.RequestId,edits,q.ProjectId);
                    break;
                default:throw new DomainError("UNKNOWN_OPERATION");
            }
            var view=Bridge.Invoke(path,request);
            if(!view.Ok)return(false,Wire.Encode(view));
            var page=view.Circuit!.Firmware??Fw.ProgramPage.New();
            object result=q.Operation=="examples" ?
                new {names=Fw.Lessons.Names,files=Fw.Lessons.Example(q.Example??"Blink"),tool=Fw.Assembler.Info}:
                new {page,capture=page.Active==null?null:Fw.Debugger.Inspect(page,q.Address,q.Length)};
            return(true,Wire.Encode(new{ok=true,view.ProjectId,view.Revision,result}));
        }
        catch(Fw.FirmwareError e){return(false,Wire.Encode(new{ok=false,code=e.Message}));}
        catch(DomainError e){return(false,Wire.Encode(new{ok=false,code=e.Code,detail=e.Message}));}
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException)
        {return(false,Wire.Encode(new{ok=false,code=e is JsonException?"INVALID_JSON":"FIRMWARE_IO"}));}
    }
}
