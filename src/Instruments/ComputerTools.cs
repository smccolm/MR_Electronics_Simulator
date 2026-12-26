using System.Text.Json;
using Workshop.Core;
using Workshop.Core.Bench8;
using Workshop.Projects;

namespace Workshop.Instruments;

public record ComputerRequest(string Operation="inspect",Guid? ProjectId=null,long? Revision=null,
    string? RequestId=null,Command[]? Commands=null,string? Example=null,int Bit=4,int Count=128,int? OutputBit=null,
    string? Language=null,string? Source=null,string? Profile=null,string? Keys=null);

public static class ComputerTools
{
    public static (bool Ok,string Json) Execute(string path,string json)
    {
        try
        {
            if(json.Length>200000)throw new DomainError("REQUEST_LIMIT");
            var q=Wire.Decode<ComputerRequest>(json);
            if(q.Bit is <0 or >7 || q.OutputBit is <0 or >7)throw new DomainError("BIT_RANGE");
            Request request;
            switch(q.Operation)
            {
                case "inspect":case "examples":case "fast":case "compare":case "compile":case "check":case "link":
                    if(q.Commands!=null)throw new DomainError("READ_ONLY");
                    request=new(Operation.Replay,ProjectId:q.ProjectId,AtRevision:q.Revision);
                    break;
                case "preview":case "apply":
                    if(q.Commands is not {Length:>0 and <=16} || q.Commands.Any(c=>c==null))
                        throw new DomainError("COMPUTER_BATCH");
                    var batch=q.Commands.Select(c=>new Edit(Change.Computer,"workspace",Cpu:c)).ToArray();
                    request=new(q.Operation=="preview"?Operation.Preview:Operation.Apply,q.Revision,q.RequestId,batch,q.ProjectId);
                    break;
                default:throw new DomainError("UNKNOWN_OPERATION");
            }
            var view=Bridge.Invoke(path,request);
            if(!view.Ok)return(false,Wire.Encode(view));
            var circuit=view.Circuit!;
            var page=circuit.Computer??Computer.New(circuit);
            object result;
            if(q.Operation=="link")
                result=BenchOs.Link(q.Source??page.Live.Board.Os?.Client.Source??(page.Language=="byte"?page.Source:null),
                    q.Profile??page.Live.Board.Os?.Client.Profile??page.Profile);
            else if(q.Operation=="examples")
            {
                if(q.Language is not (null or "asm" or "byte"))throw new DomainError("COMPUTER_LANGUAGE");
                result=q.Language=="byte"?
                    new{names=ByteCompiler.Examples,source=ByteCompiler.Example(q.Example??"Carry"),
                        profiles=new[]{"learn","compact"},target=ByteCompiler.Target,version=ByteCompiler.Version}:
                    new{names=Programs.Names,source=Programs.Get(q.Example??"Carry"),opcodes=Assembler.Ops};
            }
            else if(q.Operation is "compile" or "check")
            {
                string source=q.Source??(page.Language=="byte"?page.Source:throw new DomainError("BYTE_SOURCE_REQUIRED"));
                string profile=ByteCompiler.Profile(q.Profile??page.Profile);
                result=q.Operation=="compile"?ByteCompiler.Compile(source,profile):
                    ByteVerifier.Check(source,profile,page.Live.Board.Hardware,q.Keys??(q.Source==null?page.Live.Keys:""));
            }
            else if(q.Operation is "fast" or "compare")
            {
                var live=page.Live;
                var fast=Reference.Run(live.Board.Program,live.Keys,q.Count,live.Arrivals);
                if(q.Operation=="fast")result=fast;
                else
                {
                    var initial=page with {Live=live with {Edge=0,Cursor=0,Stop="RESET"}};
                    var end=Computer.Apply(circuit with {Computer=initial},new("run",Count:q.Count));
                    var capture=Computer.Inspect(end,q.Bit,q.OutputBit);
                    result=new{fast,capture,matched=capture.Comparison.Mismatch==null && capture.Stop==fast.Stop
                        && capture.Current.Registers==fast.Registers && capture.Current.Retired==fast.Retired
                        && capture.Current.Display==fast.Display && capture.Current.Ram.SequenceEqual(fast.Ram)};
                }
            }
            else result=new{page,capture=Computer.Inspect(page,q.Bit,q.OutputBit)};
            return(true,Wire.Encode(new{ok=true,view.ProjectId,view.Revision,result}));
        }
        catch(DomainError e){return(false,Wire.Encode(new{ok=false,code=e.Code,detail=e.Message}));}
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException)
        {return(false,Wire.Encode(new{ok=false,code=e is JsonException?"INVALID_JSON":"COMPUTER_IO"}));}
    }
}
