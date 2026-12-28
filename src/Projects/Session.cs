using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Workshop.Core;
using Bench8=Workshop.Core.Bench8;

namespace Workshop.Projects;

public enum Operation { Create, Inspect, Compare, Preview, Apply, Save, Undo, Redo, Replay, Recover, Plan, Orient, BoardView, Blueprint, SaveAs, Generate, Synchronize, Boards, Modules }

public sealed record Request([property:JsonRequired] Operation Operation, long? BaseRevision = null,
    string? RequestId = null, Edit[]? Edits = null, Guid? ProjectId = null, string? Title = null,
    string[]? Tags = null, string? Source = null, long? AtRevision = null, BenchView? Camera = null, PcbView? View = null, string? Bookmark = null,
    ModuleQuery? Modules=null,ModuleTransfer? Transfer=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public BreadboardType Breadboard {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool LinkRails {get;init;}
}

public sealed record BenchView(float Yaw,float Tilt,float Separation,float Zoom=1,float PanX=0,float PanY=0)
{
    public const float MinZoom=.45f, MaxZoom=12f;

    // Allow even a rotated corner socket to reach the centre at high magnification.
    public static float PanLimit(float zoom)=>480f*Math.Max(1f,zoom);

    public BenchView Validate()
    {
        if(!float.IsFinite(Yaw) || !float.IsFinite(Tilt) || !float.IsFinite(Separation) || !float.IsFinite(Zoom) ||
            !float.IsFinite(PanX) || !float.IsFinite(PanY) || Math.Abs(PanX)>PanLimit(Zoom) || Math.Abs(PanY)>PanLimit(Zoom) ||
            Math.Abs(Yaw)>360 || Math.Abs(Tilt)>90 || Separation is <0 or >1 || Zoom is <MinZoom or >MaxZoom)
            throw new DomainError("INVALID_CAMERA");
        return this;
    }
}

public record BoardViews(PcbView Current,PcbView? First=null,PcbView? Second=null)
{
    public BoardViews Set(PcbView? view,string? name)
    {
        var next=view?.Validate()??throw new DomainError("PCB_VIEW");
        return name switch
        {
            null=>this with {Current=next},
            "A"=>this with {Current=next,First=next},
            "B"=>this with {Current=next,Second=next},
            _=>throw new DomainError("PCB_BOOKMARK")
        };
    }
}
public sealed record Project(int Schema, Guid ProjectId, string Title, string[] Tags, string Source, Request[] Events, BenchView? Camera=null,BoardViews? Views=null,
    Firmware.Binary? ActiveImage=null,Bench8.Blueprint? Machine=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public BreadboardType Breadboard {get;init;}
}
public sealed record Remap(string Pin, string Before, string After);
public sealed record Reply(bool Ok, string Code, long Revision = -1, Guid? ProjectId = null,
    string? Detail = null, Circuit? Circuit = null, Graph? Comparison = null, Build? Build = null,
    Remap[]? Remaps = null, bool CanUndo = false, bool CanRedo = false,
    string? Title = null, string[]? Tags = null, string? Source = null,
    ImmutableArray<Instrument>? Instruments = null, string[]? Operations = null, Network? Schematic = null,
    Inspection? Assembly=null, Proposal? Proposal=null, BenchView? Camera=null,BoardViews? Views=null,long ElectricalRevision=0,
    DrawingDraft? Draft=null,SyncReview? Sync=null,LinkedReport? Linked=null,IReadOnlyDictionary<string,Module>? Kits=null,ModuleResult? Modules=null);

public static class Wire
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase,allowIntegerValues:false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.Strict, AllowDuplicateProperties = false
    };
    public static string Encode<T>(T value) => JsonSerializer.Serialize(value,Options);
    public static T Decode<T>(string value) where T:class =>
        JsonSerializer.Deserialize<T>(value,Options) ?? throw new JsonException();
}

// Each revision holds persistent collections. Only accepted operations are saved.
// Replaying the journal reconstructs undo boundaries and idempotency after restart.
public sealed class Session
{
    public const int CurrentSchema=18;
    internal Circuit Current=>Head.State;
    internal string Title=>project.Title;
    internal Request? Accepted(string? id)=>id!=null && accepted.TryGetValue(id,out var index)?project.Events[index-1]:null;
    private sealed record Frame(Circuit State, ImmutableStack<Circuit> Undo, ImmutableStack<Circuit> Redo,
        long ElectricalRevision=0);
    private readonly List<Frame> frames = [];
    private readonly Dictionary<string,int> accepted = new(StringComparer.Ordinal);
    private readonly Action<Project>? persist;
    private Project project;
    private Frame Head => frames[^1];
    public long Revision => frames.Count-1;
    public Guid Id => project.ProjectId;
    public BenchView? Camera => project.Camera;
    public BoardViews? Views => project.Views;

    internal (string Undo,string Redo) History()
    {
        var undo=new Stack<string>();
        var redo=new Stack<string>();
        foreach(var r in project.Events)
        {
            if(r.Operation==Operation.Apply)
            {
                var edit=r.Edits?.FirstOrDefault();
                var label=r.Transfer!=null ? (r.Transfer.Instance==null?"import definition":"place "+r.Transfer.Instance) :
                    edit?.Assembly is { } step ? $"{step.Action} {step.Id}" :
                    r.Edits?.Length>1 ? $"{r.Edits.Length} edits" : $"{edit?.Kind} {edit?.Target}";
                undo.Push(label);redo.Clear();
            }
            else if(r.Operation==Operation.Undo && undo.TryPop(out var a))redo.Push(a);
            else if(r.Operation==Operation.Redo && redo.TryPop(out var b))undo.Push(b);
        }
        return (undo.FirstOrDefault()??"",redo.FirstOrDefault()??"");
    }

    internal Project Copy(Request q)
    {
        if(q.ProjectId!=Id)throw new DomainError("PROJECT_CONFLICT");
        if(q.BaseRevision!=Revision)throw new DomainError("REVISION_CONFLICT");
        if(q.Edits!=null)throw new DomainError("INVALID_BATCH");
        var name=ProjectFile.ProjectName(q.Title);
        var id=Guid.NewGuid();
        return project with {ProjectId=id,Title=name,
            Events=project.Events.Select(e=>e with {ProjectId=id}).ToArray()};
    }

    public static Project New(Request request)
    {
        var id=request.ProjectId??Guid.NewGuid();
        BoardMap.For(request.Breadboard);
        Request[] events=[];
        if(request.LinkRails)
        {
            if(request.Breadboard!=BreadboardType.Jameco3220)throw new DomainError("INVALID_BREADBOARD");
            // Ordinary removable wires. One Undo returns to an empty station.
            var wires=new List<Edit>();
            for(int i=1;i<=5;i++)
            foreach(char rail in "PN")
                wires.Add(new(Change.Jumper,"J"+(wires.Count+1),First:$"{rail}1-{i}",Second:$"{rail}{12*i-11}-6",
                    Color:rail=='P'?"bb293b":"222633"));
            events=[new(Operation.Apply,0,"rail-links",[..wires],id)];
        }
        return new Project(CurrentSchema,id,Editing.Label(request.Title ?? "Lab A"),request.Tags ?? ["RC"],
            Editing.Label(request.Source ?? "Workshop / Lab A"),events){Breadboard=request.Breadboard};
    }

    public Session(Project data, Action<Project>? persist = null)
    {
        if (data.Schema!=CurrentSchema) throw new DomainError("UNSUPPORTED_SCHEMA");
        if (data.ProjectId==Guid.Empty || data.Events==null || data.Tags==null) throw new DomainError("INVALID_PROJECT");
        data.Camera?.Validate();
        if(data.Views!=null)
        {
            if(data.Views.Current==null)throw new DomainError("PCB_VIEW");
            data.Views.Current.Validate();data.Views.First?.Validate();data.Views.Second?.Validate();
        }
        Editing.Label(data.Title);
        Editing.Label(data.Source);
        foreach (var tag in data.Tags) Editing.Label(tag);
        project = data;
        var initial=Circuit.LabA() with {Board=Placement.Blank(data.Breadboard)};
        frames.Add(new(initial,ImmutableStack<Circuit>.Empty,ImmutableStack<Circuit>.Empty));
        foreach (var item in data.Events)
        {
            if (item is null || item.Operation is not (Operation.Apply or Operation.Undo or Operation.Redo) ||
                item.RequestId==null || accepted.ContainsKey(item.RequestId)) throw new DomainError("INVALID_HISTORY");
            var frame = Prepare(item);
            accepted.Add(item.RequestId,frames.Count);
            frames.Add(frame);
        }
        // The published image is a reproducibility check. Never execute
        // bytes supplied by a project unless replay produced the same image.
        if(Wire.Encode(data.ActiveImage)!=Wire.Encode(Head.State.Firmware?.Active))
            throw new DomainError("FIRMWARE_IMAGE_MISMATCH");
        if(Wire.Encode(data.Machine)!=Wire.Encode(Head.State.Computer?.Live.Board))
            throw new DomainError("COMPUTER_IMAGE_MISMATCH");
        this.persist = persist;
    }

    private Frame Prepare(Request q)
    {
        if (q.ProjectId!=Id) throw new DomainError("PROJECT_CONFLICT");
        if (q.BaseRevision!=Revision) throw new DomainError("REVISION_CONFLICT");
        if (q.Operation!=Operation.Preview) Editing.Label(q.RequestId);
        if(q.Transfer!=null && (q.Operation is not (Operation.Apply or Operation.Preview) || q.Edits!=null))
            throw new DomainError("INVALID_TRANSFER");
        // Keep the capture's original revision as provenance. Only a change
        // confined to insulation can reuse a running or displayed measurement.
        Frame Next(Circuit state,ImmutableStack<Circuit> undo,ImmutableStack<Circuit> redo)
        {
            var prior=Head.State;
            var a=prior.Board;
            var b=state.Board;
            bool paintOnly=prior==(state with {Board=a,LocalEdits=prior.LocalEdits}) && a.Clips==b.Clips && a.Locked==b.Locked &&
                a.Seats.Count==b.Seats.Count && a.Seats.All(pair=>
                    b.Seats.TryGetValue(pair.Key,out var seat) && seat==(pair.Value with {Color=seat.Color}));
            return new(state,undo,redo,paintOnly?Head.ElectricalRevision:Revision+1);
        }
        switch (q.Operation)
        {
            case Operation.Apply:
            case Operation.Preview:
                if(q.Transfer!=null)
                    return Next(q.Transfer.Install(Head.State),Head.Undo.Push(Head.State),ImmutableStack<Circuit>.Empty);
                if (q.Edits is not { Length: >0 and <=128 }) throw new DomainError("INVALID_BATCH");
                if(q.Edits.Count(e=>e?.Kind==Change.Computer)>16)throw new DomainError("COMPUTER_BATCH");
                if(q.Edits.Count(e=>e?.Kind==Change.Firmware)>16)throw new DomainError("FIRMWARE_BATCH");
                var state = Head.State;
                foreach (var edit in q.Edits) state = state.Record(edit ?? throw new DomainError("INVALID_EDIT"));
                return Next(state,Head.Undo.Push(Head.State),ImmutableStack<Circuit>.Empty);
            case Operation.Undo when !Head.Undo.IsEmpty:
                return Next(Head.Undo.Peek(),Head.Undo.Pop(),Head.Redo.Push(Head.State));
            case Operation.Redo when !Head.Redo.IsEmpty:
                return Next(Head.Redo.Peek(),Head.Undo.Push(Head.State),Head.Redo.Pop());
            default: throw new DomainError("HISTORY_EMPTY");
        }
    }

    private Reply Describe(string code, int index, Frame? preview = null)
    {
        var frame = preview ?? frames[index];
        var c = frame.State;
        var from = frames[preview==null ? Math.Max(index-1,0) : index].State;
        var before = from.Terminals().ToDictionary(t=>t.Id,t=>t.Net);
        var remaps = c.Terminals()
            .Where(t=>before.TryGetValue(t.Id,out var net) && net!=t.Net)
            .Select(t=>new Remap(t.Id,before[t.Id],t.Net)).ToArray();
        var drawing=Network.Resolve(c);
        return new(true,code,index,Id,null,c,c.Compare(),c.Snapshot(index),remaps,
            !frame.Undo.IsEmpty,!frame.Redo.IsEmpty,project.Title,project.Tags,project.Source,Circuit.Instruments,
            Enum.GetNames<Operation>().Select(JsonNamingPolicy.CamelCase.ConvertName).ToArray(),drawing,Continuity.Inspect(c,drawing),Camera:project.Camera,Views:project.Views,ElectricalRevision:frame.ElectricalRevision,
            Linked:c.Boards==null?null:LinkedCircuit.Resolve(c));
    }

    public Reply Dispatch(Request q)
    {
        try
        {
            if (q.ProjectId.HasValue && q.ProjectId!=Id) throw new DomainError("PROJECT_CONFLICT");
            if (q.Edits!=null && q.Operation is not (Operation.Apply or Operation.Preview)) throw new DomainError("INVALID_BATCH");
            switch (q.Operation)
            {
                case Operation.Create: throw new DomainError("ALREADY_EXISTS");
                case Operation.Recover: throw new DomainError("PRIMARY_VALID");
                case Operation.Boards:
                    return Describe("BOARDS",frames.Count-1) with {Kits=BoardKits.Library};
                case Operation.Inspect:
                case Operation.Compare: return Describe("OK",frames.Count-1);
                case Operation.Replay:
                    var index = q.AtRevision ?? Revision;
                    if (index<0 || index>Revision) throw new DomainError("REVISION_MISSING");
                    return Describe("REPLAY",(int)index);
                case Operation.Preview: return Describe("PREVIEW",frames.Count-1,Prepare(q));
                case Operation.Synchronize:
                    if(q.ProjectId!=Id)throw new DomainError("PROJECT_CONFLICT");
                    if(q.BaseRevision!=Revision)throw new DomainError("REVISION_CONFLICT");
                    return Describe("SYNC_PREVIEW",frames.Count-1) with {Sync=Synchronization.Review(Head.State)};
                case Operation.Generate:
                    if(q.BaseRevision.HasValue && q.BaseRevision!=Revision)throw new DomainError("REVISION_CONFLICT");
                    return Describe("DRAWING_PREVIEW",frames.Count-1) with {Draft=BoardDrawing.Preview(Head.State)};
                case Operation.Plan:
                case Operation.Blueprint:
                    if(q.BaseRevision.HasValue && q.BaseRevision!=Revision)throw new DomainError("REVISION_CONFLICT");
                    return Describe("PROPOSAL",frames.Count-1) with {Proposal=q.Operation==Operation.Blueprint
                        ? Planner.Blueprint(Head.State) : Planner.Propose(Head.State)};
                case Operation.BoardView:
                    if(q.ProjectId!=Id)throw new DomainError("PROJECT_CONFLICT");
                    if(q.BaseRevision!=Revision)throw new DomainError("REVISION_CONFLICT");
                    var views=project with {Views=(project.Views??new BoardViews(new())).Set(q.View,q.Bookmark)};
                    persist?.Invoke(views);project=views;
                    return Describe("VIEW_SAVED",frames.Count-1);
                case Operation.Orient:
                    if(q.ProjectId!=Id)throw new DomainError("PROJECT_CONFLICT");
                    if(q.BaseRevision!=Revision)throw new DomainError("REVISION_CONFLICT");
                    var oriented=project with {Camera=q.Camera?.Validate() ?? throw new DomainError("INVALID_CAMERA")};
                    persist?.Invoke(oriented);
                    project=oriented;
                    return Describe("VIEW_SAVED",frames.Count-1);
                case Operation.Save:
                    if (q.ProjectId!=Id) throw new DomainError("PROJECT_CONFLICT");
                    if (q.BaseRevision!=Revision) throw new DomainError("REVISION_CONFLICT");
                    persist?.Invoke(project);
                    return Describe("SAVED",frames.Count-1);
                case Operation.Apply:
                case Operation.Undo:
                case Operation.Redo:
                    if (q.RequestId!=null && accepted.TryGetValue(q.RequestId,out var earlier))
                    {
                        if (Wire.Encode(project.Events[earlier-1])!=Wire.Encode(q)) throw new DomainError("REQUEST_ID_REUSED");
                        return Describe("OK",earlier);
                    }
                    var frozen = Wire.Decode<Request>(Wire.Encode(q));
                    var next = Prepare(frozen);
                    var updated = project with { Events=[..project.Events,frozen],ActiveImage=next.State.Firmware?.Active,
                        Machine=next.State.Computer?.Live.Board };
                    persist?.Invoke(updated);
                    project=updated;
                    accepted.Add(frozen.RequestId!,frames.Count);
                    frames.Add(next);
                    return Describe("OK",frames.Count-1);
                default: throw new DomainError("UNSUPPORTED");
            }
        }
        catch (DomainError e) { return new(false,e.Code,Revision,Id,e.Message); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { return new(false,"WRITE_FAILED",Revision,Id); }
    }
}
