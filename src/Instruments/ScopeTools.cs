using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;

namespace Workshop.Instruments;

public sealed record ScopeRequest(string Operation="run",bool Assembly=true,long? Revision=null,
    long Ticks=10000,int Hertz=20,double MsDiv=5,string Edge="roll",double? Level=null,
    bool Save=false,int Start=0,int Length=0);

public static class ScopeTools
{
    public static double? Difference(Measurement current,Measurement previous,double ms,string channel="B")
    {
        double a=ms+(current.TriggerMs??0),b=ms+(previous.TriggerMs??0);
        return a>current.Raw.Ms[^1] || b>previous.Raw.Ms[^1]?null:current.Raw.Sample(a,channel)-previous.Raw.Sample(b,channel);
    }

    public static (bool Ok,string Json) Execute(string file,string json,CancellationToken token=default)
    {
        (bool,string) Fail(string code)=> (false,Wire.Encode(new{ok=false,code}));
        try
        {
            var q=Wire.Decode<ScopeRequest>(json);
            if(q.Operation is not ("run" or "latest" or "replay" or "compare") ||
               q.Start<0 || q.Length is <0 or >512 || q.Save && q.Operation!="run")return Fail("SCOPE_REQUEST");
            var view=Bridge.Invoke(file,new Request(Operation.Replay,AtRevision:q.Operation=="run" || q.Operation=="compare"?q.Revision:null));
            if(!view.Ok)return (false,Wire.Encode(view));
            var id=view.ProjectId!.Value;
            var baseline=q.Operation=="run"?null:Readings.Latest(file,id,q.Assembly?"assembly":"drawing");
            Measurement result;
            if(q.Operation=="latest")result=baseline!;
            else
            {
                ScopeFrame? saved=null;
                if(q.Operation=="replay")
                {
                    if(baseline!.Frame is not { } f)return Fail("NOT_LIVE_CAPTURE");
                    saved=f;
                    view=Bridge.Invoke(file,new Request(Operation.Replay,AtRevision:baseline.Revision));
                    if(!view.Ok || view.ProjectId!=id)return Fail("REVISION_UNAVAILABLE");
                    q=q with {Ticks=f.HeadTick,Hertz=f.Hertz,MsDiv=f.MsDiv,Edge=f.Edge,Level=baseline.Threshold};
                }
                if(q.Ticks is <1 or >500000)return Fail("SCOPE_TICK_LIMIT");
                var scope=new LiveScope(id,view.Revision,view.Circuit!,q.Assembly,q.Hertz);
                while(scope.Tick<q.Ticks)scope.Advance((int)Math.Min(LiveScope.MaxBatch,q.Ticks-scope.Tick),token);
                result=scope.Snapshot(q.MsDiv,q.Edge,q.Level,saved?.StartTick);
                if(saved!=null)
                {
                    if(!result.Raw.A.SequenceEqual(baseline!.Raw.A) || !result.Raw.B.SequenceEqual(baseline.Raw.B) ||
                        !result.Raw.C.SequenceEqual(baseline.Raw.C) || !result.Raw.Ms.SequenceEqual(baseline.Raw.Ms))return Fail("REPLAY_MISMATCH");
                    if(saved.Head is {} head && (result.Frame?.Head is not {} actual ||
                        head.A!=actual.A || head.B!=actual.B || head.C!=actual.C ||
                        !head.Leds.SequenceEqual(actual.Leds)))return Fail("REPLAY_MISMATCH");
                    result=result with {Frame=saved};
                }
            }
            var raw=result.Raw;
            if(q.Start>=raw.Ms.Length)return Fail("OUTSIDE_RECORD");
            var rows=Enumerable.Range(q.Start,Math.Min(q.Length,raw.Ms.Length-q.Start)).Select(i=>
                new{ms=raw.Ms[i],a=raw.Sample(raw.Ms[i],"A"),b=raw.Sample(raw.Ms[i],"B"),c=raw.Sample(raw.Ms[i],"C")});
            var comparison=q.Operation!="compare"?null:new{baseline!.Revision,baseline.ChannelA,baseline.ChannelB,baseline.ChannelC,baseline.Reference,
                deltaA=new[]{0,5,10,25,50}.Select(ms=>new{ms,volts=Difference(result,baseline,ms,"A")}),
                deltaC=new[]{0,5,10,25,50}.Select(ms=>new{ms,volts=Difference(result,baseline,ms,"C")}),
                deltaB=new[]{0,5,10,25,50}.Select(ms=>new{ms,volts=Difference(result,baseline,ms)})};
            return (true,Wire.Encode(new{ok=true,result=result.Summary(),rows,comparison,capture=q.Save?Readings.Save(file,result):null}));
        }
        catch(DomainError e){return Fail(e.Code);}
        catch(OperationCanceledException){return Fail("CANCELLED");}
        catch(System.Text.Json.JsonException){return Fail("INVALID_JSON");}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return Fail("CAPTURE_IO");}
    }
}
