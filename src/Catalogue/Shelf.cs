using System.Text.Json;
using Microsoft.Data.Sqlite;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop.Catalogue;

public record InspectionReport(Card Entry,string[] Warnings,string[] Closure,Card[] Versions,Card[] Candidates,
    Card[] UsedBy,bool Shareable);
public record Rebuild(int Indexed,string[] Damaged);

public sealed class Shelf(string directory)
{
    public string DirectoryPath {get;}=directory;
    public string IndexPath=>Path.Combine(DirectoryPath,SearchIndex.Name);
    private string Location(string key)=>Path.Combine(DirectoryPath,Manifest.Hash(Manifest.Pinned(key))+".mrblueprint");
    private record Envelope(string Digest,Manifest Data);

    private Manifest Load(string path)
    {
        try
        {
            if(new FileInfo(path).Length>12000000)throw new DomainError("MANIFEST_LIMIT");
            var stored=Wire.Decode<Envelope>(File.ReadAllText(path));
            if(stored.Data==null || stored.Digest!=Manifest.Hash(Wire.Encode(stored.Data)) ||
                Location(stored.Data.Validate().Key)!=path || Starters.All.ContainsKey(stored.Data.Key))
                throw new DomainError("MANIFEST_CORRUPT");
            return stored.Data;
        }
        catch(Exception e) when(e is JsonException or ArgumentException or NullReferenceException)
        {throw new DomainError("MANIFEST_CORRUPT");}
    }

    public Manifest Get(string key)
    {
        if(Starters.All.TryGetValue(Manifest.Pinned(key),out var item))return item;
        string path=Location(key);
        if(!File.Exists(path))throw new DomainError("DEPENDENCY_MISSING",key);
        return Load(path);
    }

    private FileStream Lease()
    {
        Directory.CreateDirectory(DirectoryPath);
        try{return File.Open(Path.Combine(DirectoryPath,"write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException){throw new DomainError("LIBRARY_BUSY");}
    }

    public Rebuild Reindex()
    {
        using var held=Lease();
        var damaged=new List<string>();
        IEnumerable<Card> Scan()
        {
            foreach(var item in Starters.All.Values)yield return Card.From(item);
            foreach(string path in Directory.EnumerateFiles(DirectoryPath,"*.mrblueprint").Order(StringComparer.Ordinal))
            {
                Card card;
                try{card=Card.From(Load(path));}
                catch(Exception e) when(e is DomainError or IOException or UnauthorizedAccessException)
                {damaged.Add(Path.GetFileName(path));continue;}
                yield return card;
            }
        }
        int count=SearchIndex.Build(IndexPath,Scan());
        return new(count,[..damaged]);
    }

    public Card[] Search(Filter? filter=null)
    {
        try{return SearchIndex.Find(IndexPath,filter??new());}
        catch(Exception e) when(e is SqliteException or JsonException)
        {
            Reindex();
            return SearchIndex.Find(IndexPath,filter??new());
        }
    }

    // Commit only the exact review the caller saw. A crash can leave a missing
    // cache, never a half-written published version. Existing pins stay immutable.
    public void Save(Manifest item,string? expected)
    {
        string digest=Manifest.Hash(Wire.Encode(item.Validate()));
        if(expected!=digest)throw new DomainError("REVIEW_CHANGED");
        using var held=Lease();
        string path=Location(item.Key);
        if(Starters.All.ContainsKey(item.Key) || File.Exists(path))throw new DomainError("PIN_EXISTS");
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var output=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(output,new Envelope(digest,item),Wire.Options);
                output.Flush(true);
                if(output.Length>12000000)throw new DomainError("MANIFEST_LIMIT");
            }
            var check=Wire.Decode<Envelope>(File.ReadAllText(tmp));
            if(Manifest.Hash(Wire.Encode(check.Data.Validate()))!=digest)throw new DomainError("VERIFY_FAILED");
            File.Delete(IndexPath);
            File.Move(tmp,path);
        }
        finally{File.Delete(tmp);}
    }

    private (Manifest[] Items,string[] Warnings) Walk(Manifest root)
    {
        var items=new List<Manifest>();
        var warnings=new List<string>();
        var visiting=new HashSet<string>();
        var seen=new HashSet<string>();
        void Visit(Manifest m)
        {
            if(visiting.Contains(m.Key)){warnings.Add("CYCLE / "+m.Key);return;}
            if(!seen.Add(m.Key))return;
            if(seen.Count>128 || visiting.Count>=32)throw new DomainError("DEPENDENCY_LIMIT");
            visiting.Add(m.Key);
            foreach(string issue in m.Warnings())warnings.Add(m.Key+" / "+issue);
            foreach(var link in m.Links)
            {
                Manifest child;
                try{child=link==root.Key?root:Get(link);}
                catch(DomainError e){warnings.Add(link+" / "+e.Code);continue;}
                Visit(child);
            }
            visiting.Remove(m.Key);
            items.Add(m);
        }
        Visit(root);
        return ([..items],[..warnings.Distinct()]);
    }

    public InspectionReport Inspect(Manifest m)
    {
        var (items,warnings)=Walk(m);
        var versions=Search(new(Family:m.Info.Id));
        Card[] candidates=m.Kind=="reference"?[]:Search(new(Digest:m.ModelHash)).Where(c=>c.Key!=m.Key).ToArray();
        var uses=Search(new(Uses:m.Key)).Where(c=>c.Links.Contains(m.Key)).ToArray();
        return new(Card.From(m),warnings,[..items.Select(i=>i.Key)],versions,candidates,uses,warnings.Length==0);
    }

    public Manifest[] Share(string key)
    {
        var (items,issues)=Walk(Get(key));
        if(issues.Length!=0)throw new DomainError("SHARE_BLOCKED",string.Join(" | ",issues.Take(12)));
        return items;
    }
}
