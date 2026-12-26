using System.Text.Json;
using Microsoft.Data.Sqlite;
using Workshop.Core;
using Workshop.Instruments;
using Workshop.Projects;

namespace Workshop.Catalogue;

public record LibraryRequest(string Operation="search",Filter? Filter=null,string? Key=null,string? Other=null,
    Description? Info=null,string? Format=null,string? Document=null,string? Digest=null,
    string? Target=null,Grid? At=null,decimal? Value=null,Setup? Experiment=null,
    Guid? ProjectId=null,long? Revision=null);
public record Review(Manifest Manifest,string Digest,InspectionReport Report);

public static class LibraryTools
{
    public static Shelf Open(string path)=>new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,".mr-library"));

    public static Review Draft(Shelf shelf,Circuit circuit,LibraryRequest q)
    {
        var info=q.Info??throw new DomainError("DESCRIPTION_REQUIRED");
        Manifest m;
        switch(q.Format)
        {
            case "fork":
                var source=shelf.Get(Manifest.Pinned(q.Key));
                if(source.Kind!="circuit" || source.Gaps is {Length:>0} || source.Info.Id==info.Id)
                    throw new DomainError("FORK_SOURCE");
                var devices=source.Model.Devices!.ToArray();
                if(q.Target!=null || q.Value!=null)
                {
                    int index=Array.FindIndex(devices,d=>d.Id==q.Target);
                    if(index<0 || !q.Value.HasValue)throw new DomainError("FORK_MEMBER");
                    devices[index]=devices[index] with {Value=q.Value.Value};
                }
                var credit=(info.Credit??new Credit()) with {Origin="adapted"};
                m=new(info with {Parent=source.Key,Credit=credit,Dependencies=source.Info.Dependencies},
                    source.Model with {Devices=devices},"fork",source.ModelHash);
                break;
            case "drawing":
                m=new(info,DrawingExport.Capture(circuit),"drawing");
                break;
            case "layout":
                m=new(info,new(Layout:Starters.Layout(circuit.Board)),"layout");
                break;
            case "experiment":
                var setup=q.Experiment??throw new DomainError("SETUP_REQUIRED");
                m=new(info,new(Experiment:setup.Resolve()),"experiment");
                break;
            case "definition":
                var def=circuit.Library.GetValueOrDefault(Manifest.Pinned(q.Key))??throw new DomainError("DEFINITION_MISSING");
                if(def.Members.Values.Any(p=>p.Pins.Length!=2 || p.Model is not ("resistor" or "capacitor")))
                    throw new DomainError("UNSUPPORTED_MODEL");
                string Net(string net)=>def.Ports.FirstOrDefault(x=>x.Value==net).Key??("Private_"+net);
                var parts=def.Members.Values.Select(p=>new Passive(p.Id,p.Model,Net(p.Pins[0].Net),Net(p.Pins[1].Net),p.Value,p.Unit));
                // Re-saving an installed import is an adaptation. Keep the
                // parent pin even when its original shelf is currently offline.
                if(def.LibraryPin!=null)
                    info=info with {Parent=def.LibraryPin,Credit=(info.Credit??new Credit()) with {Origin="adapted"}};
                m=new(info with {Dependencies=[..def.Dependencies]},new([..parts],[..def.Ports.Keys]),"definition");
                break;
            default:m=Exchange.Review(info,q.Format,q.Document);break;
        }
        m.Validate();
        return new(m,Manifest.Hash(Wire.Encode(m)),shelf.Inspect(m));
    }

    public static object Run(Shelf shelf,Circuit circuit,LibraryRequest q)
    {
        Manifest Entry()=>shelf.Get(Manifest.Pinned(q.Key));
        switch(q.Operation)
        {
            case "search":return shelf.Search(q.Filter);
            case "rebuild":return shelf.Reindex();
            case "preview":return Preview.Draw(Entry());
            case "inspect":return new {manifest=Entry(),report=shelf.Inspect(Entry())};
            case "compare":return Plans.Compare(Entry(),shelf.Get(Manifest.Pinned(q.Other)));
            case "review":return Draft(shelf,circuit,q);
            case "save":
                var review=Draft(shelf,circuit,q);
                shelf.Save(review.Manifest,q.Digest);
                return review.Report;
            case "share":return shelf.Share(Manifest.Pinned(q.Key));
            case "place":case "upgrade":return Plans.Propose(shelf,circuit,Entry(),q.Target,q.At,q.Operation=="upgrade");
            default:throw new DomainError("UNKNOWN_OPERATION");
        }
    }

    public static (bool Ok,string Json) Execute(string path,string json)
    {
        try
        {
            if(json.Length>1500000)throw new DomainError("REQUEST_LIMIT");
            var q=Wire.Decode<LibraryRequest>(json);
            var view=Bridge.Invoke(path,new Request(Operation.Replay,ProjectId:q.ProjectId,AtRevision:q.Revision));
            if(!view.Ok)return(false,Wire.Encode(view));
            var result=Run(Open(path),view.Circuit!,q);
            return(true,Wire.Encode(new{ok=true,view.ProjectId,view.Revision,result}));
        }
        catch(DomainError e){return(false,Wire.Encode(new{ok=false,code=e.Code,detail=e.Message}));}
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException or SqliteException or OverflowException)
        {return(false,Wire.Encode(new{ok=false,code=e is JsonException?"INVALID_JSON":"LIBRARY_IO"}));}
    }
}
