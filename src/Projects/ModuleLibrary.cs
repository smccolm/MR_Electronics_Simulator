using System.Collections.Immutable;
using System.Text.Json;
using Workshop.Core;

namespace Workshop.Projects;

// Like Open recent, discover only neighboring project files. The cache is
// disposable and holds search terms, never live sessions or placement data.
internal sealed class ModuleLibrary(string path,string? desktopFolder=null)
{
    private sealed record Entry(ModuleCard Card,string Terms,string? File);
    private sealed record Cached(long Written,long Length,Entry[] Items);
    private readonly Dictionary<string,Cached> cache=new(StringComparer.Ordinal);
    private static readonly Guid Builtin=new("a7c8709e-64a3-44e2-b3b6-853ca269081b");
    private static readonly StringComparison PathComparison=OperatingSystem.IsWindows()?
        StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
    private static string Normalize(string s)=>s.ToLowerInvariant().Replace('µ','u').Replace('μ','u')
        .Replace("ohms","ohm").Replace("ω","ohm");

    private static Entry Describe(Guid project,string title,long revision,string name,string kind,Module m,string? file)
    {
        var pin=new ModulePin(project,title,revision,name,kind,ModuleTransfer.Fingerprint(m));
        var parts=ModulePreview.Parts(m).ToArray();
        var ports=m.Units.SelectMany(b=>b.Value.BoardInfo.Ports.Keys).ToArray();
        var types=parts.Select(p=>p.Model).Distinct().Order(StringComparer.Ordinal).ToArray();
        var card=new ModuleCard(ModuleTransfer.Hash(pin),pin,m.Source,m.Units.Count,parts.Length,ports.Length,
            m.Cables.Count,types,file==null);
        var terms=string.Join(" ",title,name,m.Source,kind,string.Join(" ",ports),string.Join(" ",m.Units.Keys),
            string.Join(" ",m.Units.Values.SelectMany(u=>u.Content.Board.Seats.Select(p=>
                (p.Value.Value??u.Content.Drawing.Symbols.GetValueOrDefault(p.Key)?.Value)?.ToString(System.Globalization.CultureInfo.InvariantCulture)))),
            string.Join(" ",m.Cables.Keys),string.Join(" ",parts.Select(p=>p.Id+" "+p.Model+" "+p.Rating+" "+p.Rating.Replace(" ","")+" "+p.Number)));
        return new(card,Normalize(terms),file);
    }

    private static IEnumerable<(string Name,string Kind,Module Data)> Catalog(Circuit c)
    {
        var w=c.Boards??BoardSet.Empty;
        foreach(var (name,m) in w.Modules)yield return (name,m.Group?"group":"module",m);
        var units=w.All(c);
        var empty=ImmutableSortedDictionary.Create<string,Cable>(StringComparer.Ordinal);
        foreach(var (name,u) in units)
        {
            if(u.Content.Board.Seats.Count==0 && u.Content.Drawing.Symbols.Count==0)continue;
            var single=units.Clear().Add(name,u);
            yield return (name,"board",new("Board / "+name[..Math.Min(140,name.Length)],single,empty,false));
        }
        if(units.Count>1)yield return ("AllBoards","assembly",new("Complete assembly",units,w.Cables,true));
    }

    private static Entry[] Index(Session source,string? file)=>[..Catalog(source.Current)
        .Select(x=>Describe(source.Id,source.Title,source.Revision,x.Name,x.Kind,x.Data,file))];

    private static bool Invalid(Exception ex)=>ex is DomainError or IOException or UnauthorizedAccessException or
        JsonException or ArgumentException or InvalidOperationException or NullReferenceException or
        KeyNotFoundException or ArithmeticException or IndexOutOfRangeException or FormatException;

    private static Session Read(FileInfo info)
    {
        if(!info.Exists || (info.Attributes&FileAttributes.ReparsePoint)!=0 || info.Length>8*1024*1024)
            throw new DomainError("MODULE_SOURCE_LIMIT");
        var project=ProjectFile.Read(info.FullName);
        if(project.Events is not {Length:<=4096})throw new DomainError("MODULE_SOURCE_LIMIT");
        return new Session(project);
    }

    private (Entry[] Items,int Skipped) Search(Session session,ModuleQuery q)
    {
        if(q.Limit is <1 or >100 || q.Offset<0 || q.Query?.Length>160 ||
            q.Scope is not ("all" or "saved" or "boards" or "groups" or "kits" or "here"))
            throw new DomainError("INVALID_FILTER");
        var items=new List<Entry>();
        int skipped=0;
        if(q.Scope!="kits")items.AddRange(Index(session,null));
        if(q.Scope is not ("kits" or "here"))
        {
            var files=Directory.EnumerateFiles(desktopFolder??Path.GetDirectoryName(path)!,"*.mrlab",SearchOption.TopDirectoryOnly)
                .Where(f=>!f.Equals(path,PathComparison)).ToHashSet(StringComparer.Ordinal);
            foreach(var missing in cache.Keys.Where(k=>!files.Contains(k)).ToArray())cache.Remove(missing);
            foreach(var file in files)
            {
                try
                {
                    var info=new FileInfo(file);
                    if((info.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    if(!cache.TryGetValue(file,out var hit) || hit.Written!=info.LastWriteTimeUtc.Ticks || hit.Length!=info.Length)
                    {
                        hit=new(info.LastWriteTimeUtc.Ticks,info.Length,Index(Read(info),file));
                        cache[file]=hit;
                    }
                    items.AddRange(hit.Items);
                }
                catch(Exception ex) when(Invalid(ex)){cache.Remove(file);skipped++;}
            }
        }
        if(q.Scope is "all" or "kits")
            foreach(var (name,kit) in BoardKits.Library)
                items.Add(Describe(Builtin,"MR Lab",1,name,"kit",kit,null));
        var query=System.Text.RegularExpressions.Regex.Replace(Normalize(q.Query??""),@"(?<=\d)\s*(?=(?:[km]?ohm|[unp]?f)\b)"," ");
        string[] words=query.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        bool Show(Entry e)=>q.Scope switch
        {
            "saved"=>e.Card.Pin.Kind is "module" or "group",
            "groups"=>e.Card.Pin.Kind is "assembly" or "group",
            "boards"=>e.Card.Pin.Kind=="board",_=>true
        };
        return (items.Where(e=>Show(e) && words.All(word=>e.Terms.Contains(word,StringComparison.Ordinal)))
            .DistinctBy(e=>e.Card.Token)
            .OrderBy(e=>e.Card.Pin.Kind switch{"module" or "group"=>0,"assembly"=>1,"board"=>2,_=>3})
            .ThenByDescending(e=>e.Card.Local).ThenBy(e=>e.Card.Pin.Title,StringComparer.OrdinalIgnoreCase)
            .ThenBy(e=>e.Card.Pin.Key,StringComparer.Ordinal).ThenBy(e=>e.Card.Token,StringComparer.Ordinal).ToArray(),skipped);
    }

    private static Module Resolve(Session session,Entry item)
    {
        var pin=item.Card.Pin;
        if(pin.Kind=="kit")return BoardKits.Library[pin.Key];
        try
        {
            var source=item.File==null?session:Read(new FileInfo(item.File));
            var found=Catalog(source.Current).Single(p=>p.Name==pin.Key && p.Kind==pin.Kind);
            if(source.Id==pin.ProjectId && source.Revision==pin.Revision && source.Title==pin.Title &&
                ModuleTransfer.Fingerprint(found.Data)==pin.Digest)return found.Data;
        }
        catch(Exception ex) when(Invalid(ex)){}
        throw new DomainError("MODULE_CHANGED","Refresh the library and check the new preview.");
    }

    private static string Available(string basis,Func<string,bool> taken)
    {
        if(!taken(basis))return basis;
        for(int i=2;;i++)
        {
            string suffix="_"+i;
            string name=basis[..Math.Min(basis.Length,48-suffix.Length)]+suffix;
            if(!taken(name))return name;
        }
    }

    private static (string Key,bool Installed) Key(Session s,ModuleCard card,string? alias)
    {
        var w=s.Current.Boards??BoardSet.Empty;
        var pin=card.Pin;
        if(card.Local && pin.Kind is "kit" or "module" or "group")return (pin.Key,true);
        var named=pin.Kind is "module" or "group";
        var family=named?pin.Key.Split('@')[0]:pin.Key.Replace('.','_');
        family=family[..Math.Min(48,family.Length)];
        var version=named?pin.Key.Split('@')[1]:Math.Max(1,pin.Revision).ToString();
        foreach(var (key,existing) in w.Modules)
            if(existing.Pin is { } p && p.ProjectId==pin.ProjectId && p.Kind==pin.Kind && p.Key==pin.Key && p.Digest==pin.Digest &&
               (alias==null || key.Split('@')[0]==alias))return (key,true);
        bool Taken(string x)=>BoardKits.Library.ContainsKey(x+"@1") || w.Modules.ContainsKey(x+"@"+version);
        return ((alias==null?Available(family,Taken):Circuit.Key(alias))+"@"+version,false);
    }

    internal Reply Run(Session s,Request request)
    {
        var q=request.Modules??new ModuleQuery();
        if(request.Edits!=null)throw new DomainError("INVALID_BATCH");
        if(request.ProjectId.HasValue && request.ProjectId!=s.Id)throw new DomainError("PROJECT_CONFLICT");
        if(q.Action is not ("search" or "preview" or "import" or "place"))throw new DomainError("MODULE_ACTION");
        bool commit=q.Action is "import" or "place";
        if(commit)
        {
            if(request.ProjectId!=s.Id)throw new DomainError("PROJECT_CONFLICT");
            Editing.Label(request.RequestId);
            if(s.Accepted(request.RequestId) is { } prior)
            {
                if(prior.Modules!=q || request.BaseRevision!=prior.BaseRevision)throw new DomainError("REQUEST_ID_REUSED");
                return s.Dispatch(prior);
            }
        }
        if((commit || request.BaseRevision!=null) && request.BaseRevision!=s.Revision)throw new DomainError("REVISION_CONFLICT");
        if(q.Action!="search" && q.Token is not {Length:64})throw new DomainError("MODULE_TOKEN");
        var (entries,skipped)=Search(s,q.Action=="search"?q:new ModuleQuery());
        if(q.Action=="search")
            return new(true,"MODULES",s.Revision,s.Id,Modules:new([..entries.Skip(q.Offset).Take(q.Limit).Select(e=>e.Card)],entries.Length,skipped));
        var item=entries.FirstOrDefault(e=>e.Card.Token==q.Token)??throw new DomainError("MODULE_CHANGED","Refresh the library.");
        var m=Resolve(s,item);
        var (key,installed)=Key(s,item.Card,q.Alias);
        var w=s.Current.Boards??BoardSet.Empty;
        string id=q.Instance??Available(key.Split('@')[0],x=>w.All(s.Current).Keys.Any(k=>k.Split('.')[0]==x));
        var packet=installed?null:ModuleTransfer.Capture(item.Card.Pin,key,q.Action=="place"?id:null,m);
        string? blocked=null;
        if(packet!=null)
        {
            try{(packet with {Instance=null}).Install(s.Current);}
            catch(DomainError ex){blocked=ex.Code;}
        }
        var view=ModulePreview.View(s.Current,m,key,id,installed,blocked);
        var result=new ModuleResult([item.Card],1,0,view);
        if(!commit)return new(true,"MODULE_PREVIEW",s.Revision,s.Id,Modules:result);
        if(blocked!=null)throw new DomainError(blocked);
        if(q.Action=="import" && installed)throw new DomainError("ALREADY_IMPORTED",key);
        if(q.Action=="place" && view.PlaceBlock!=null)throw new DomainError(view.PlaceBlock);
        Edit[]? edits=installed?[new(Change.Assembly,"boards",Assembly:new("place",id,Module:key))]:null;
        var applied=s.Dispatch(new(Operation.Apply,s.Revision,request.RequestId,edits,s.Id,Modules:q,Transfer:packet));
        return applied with {Modules=result};
    }
}
