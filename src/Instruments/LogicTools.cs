using System.Text.Json;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop.Instruments;

public record LogicRequest(string Operation="run",LogicPage? Page=null,Guid? ProjectId=null,long? Revision=null,
    int Start=0,int Length=128,long? TimeNs=null,string? Expression=null,string? Record=null,
    Channel Channel=Channel.A,VoltagePoint[]? Points=null,double Low=.8,double High=2,int DelayNs=1);

public static class LogicTools
{
    public static (bool Ok,string Json) Execute(string path,string json,CancellationToken token=default)
    {
        try
        {
            if(json.Length>262144)throw new DomainError("REQUEST_LIMIT");
            var q=Wire.Decode<LogicRequest>(json);
            var view=Bridge.Invoke(path,new Request(Operation.Replay,ProjectId:q.ProjectId,AtRevision:q.Revision));
            if(!view.Ok)return(false,Wire.Encode(view));
            var c=view.Circuit!;
            (bool,string) Return(object result)=>(true,Wire.Encode(new{ok=true,view.ProjectId,view.Revision,result}));
            if(q.Operation=="catalog")
                return Return(new {kits=LogicDesign.Kits,custom=c.LogicLibrary.Keys,active=c.Digital});
            if(q.Length is <1 or >256 || q.Start<0)throw new DomainError("INVALID_SLICE");
            if(q.Operation=="bridge")
            {
                if((q.Points==null)==(q.Record==null))throw new DomainError("ONE_ANALOG_SOURCE");
                var points=q.Points;
                long? measuredRevision=null;
                if(q.Record!=null)
                {
                    var record=Studies.Read(path,view.ProjectId!.Value,q.Record);
                    measuredRevision=record.Data.Revision;
                    if(q.Revision.HasValue && q.Revision!=measuredRevision)throw new DomainError("REVISION_CONFLICT");
                    points=Threshold.SamplesOf(record.Data,q.Channel);
                }
                var t=Threshold.Convert(points,q.Low,q.High,q.DelayNs);
                if(q.TimeNs<0 || q.TimeNs>t.EndNs)throw new DomainError("LOGIC_SAMPLE");
                return Return(new{q.Record,measuredRevision,q.Channel,t.Low,t.High,t.DelayNs,t.EndNs,
                    total=t.Events.Length,events=t.Events.Skip(q.Start).Take(q.Length).ToArray(),
                    sample=q.TimeNs.HasValue?t.At(q.TimeNs.Value).ToString():null});
            }
            var page=q.Page??c.Digital??new LogicPage();
            if(q.Expression!=null)
            {
                string key="Preview";
                while(c.LogicLibrary.ContainsKey(key))key+="X";
                c=c.Apply(new Edit(Change.DefineLogic,key,Text:q.Expression));
                page=(q.Page??new LogicPage()) with {Module=key};
            }
            page=LogicDesign.Validate(c,page);
            var net=LogicDesign.Flatten(c,page.Module);
            if(q.Operation=="inspect")
                return Return(new{page,net,equations=LogicTables.Equations(net)});
            if(q.Operation=="table")
                return Return(LogicTables.Generate(c,page.Module,page.Probe,q.Start,q.Length,token));
            if(q.Operation!="run")throw new DomainError("UNKNOWN_OPERATION");
            var run=DigitalEngine.Run(c,page,token);
            if(q.TimeNs<0 || q.TimeNs>run.EndNs)throw new DomainError("LOGIC_SAMPLE");
            var sample=q.TimeNs.HasValue?net.Nets.ToDictionary(id=>id,id=>run.At(id,q.TimeNs.Value)):null;
            return Return(new{page,run.EndNs,run.Samples,run.Diagnostics,run.Final,run.Complete,
                total=run.Events.Length,events=run.Events.Skip(q.Start).Take(q.Length).ToArray(),sample});
        }
        catch(DomainError e){return(false,Wire.Encode(new{ok=false,code=e.Code,detail=e.Message}));}
        catch(OperationCanceledException){return(false,Wire.Encode(new{ok=false,code="CANCELLED"}));}
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException)
        {return(false,Wire.Encode(new{ok=false,code=e is JsonException?"INVALID_JSON":"LOGIC_IO"}));}
    }
}
