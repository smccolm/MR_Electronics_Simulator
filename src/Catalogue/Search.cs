using Microsoft.Data.Sqlite;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop.Catalogue;

public record Filter(string? Text=null,string? Kind=null,string? Function=null,string? Component=null,string? Tag=null,
    string? Package=null,string? Truth=null,decimal? MinV=null,decimal? MaxV=null,string? Origin=null,
    string? Family=null,string? Digest=null,string? Uses=null,int Offset=0,int Limit=24);

public record Card(string Key,string Title,string Kind,string Function,string[] Tags,string[] Packages,
    string[] Components,string[] References,string? Truth,decimal? MinV,decimal? MaxV,string[] Links,
    string Origin,string Digest,string[] Warnings)
{
    public static Card From(Manifest m)
    {
        var b=m.Model;
        string[] refs=b.Devices?.Select(d=>d.Id).ToArray() ?? b.Logic?.Cells.Select(c=>c.Id).ToArray()
            ?? b.Layout?.Select(e=>e.Target).ToArray() ?? b.Board?.Pads.Select(p=>p.Pin.Split('.')[0]).Distinct().ToArray() ?? [];
        string[] parts=b.Devices?.Select(d=>d.Model).ToArray() ?? b.Logic?.Cells.Select(c=>c.Type).ToArray()
            ?? b.Board?.Pads.Select(p=>p.Net).ToArray() ?? [b.Experiment?.Target.ToString()??m.Kind];
        return new(m.Key,m.Info.Title,m.Kind,m.Info.Function,m.Info.Tags??[],m.Info.Packages??[],
            [..parts.Distinct()],refs,b.Truth,m.Info.MinV,m.Info.MaxV,m.Links,
            m.Info.Credit?.Origin??"unrecorded",m.ModelHash,m.Warnings());
    }
}

// This database is a disposable projection. Authoritative manifests and
// project journals live outside it. No executable input comes from search.
public static class SearchIndex
{
    public const string Name="cards-v1.sqlite";
    private static SqliteConnection Open(string path,SqliteOpenMode mode)
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Mode=mode,Pooling=false}.ToString());
        try{db.Open();return db;}
        catch{db.Dispose();throw;}
    }

    public static int Build(string path,IEnumerable<Card> cards)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        int count=0;
        try
        {
            using(var db=Open(temp,SqliteOpenMode.ReadWriteCreate))
            using(var tx=db.BeginTransaction())
            using(var cmd=db.CreateCommand())
            {
                cmd.Transaction=tx;
                cmd.CommandText="""
                    CREATE TABLE cards(id TEXT UNIQUE, family TEXT, kind TEXT, truth TEXT, lo REAL, hi REAL,
                        origin TEXT, digest TEXT, card TEXT);
                    CREATE INDEX variants ON cards(family);
                    CREATE INDEX copies ON cards(digest);
                    CREATE VIRTUAL TABLE keywords USING fts5(title, purpose, parts, tags, packages, links);
                    """;
                cmd.ExecuteNonQuery();
                cmd.CommandText="""
                    INSERT INTO cards VALUES($key,$family,$kind,$truth,$lo,$hi,$origin,$digest,$card);
                    INSERT INTO keywords(rowid,title,purpose,parts,tags,packages,links)
                    VALUES(last_insert_rowid(),$title,$fn,$parts,$tags,$packages,$links);
                    """;
                foreach(var name in "key family kind truth lo hi origin digest card title fn parts tags packages links".Split(' '))
                    cmd.Parameters.AddWithValue("$"+name,DBNull.Value);
                cmd.Prepare();
                void Set(string name,object? value)=>cmd.Parameters["$"+name].Value=value??DBNull.Value;
                foreach(var c in cards)
                {
                    Set("key",c.Key);Set("family",c.Key.Split('@')[0]);Set("kind",c.Kind);Set("truth",c.Truth);
                    Set("lo",(double?)c.MinV);Set("hi",(double?)c.MaxV);Set("origin",c.Origin);Set("digest",c.Digest);
                    Set("card",Wire.Encode(c));Set("title",c.Title+" "+c.Key);Set("fn",c.Function);
                    Set("parts",string.Join(" ",c.Components.Concat(c.References)));Set("tags",string.Join(" ",c.Tags));
                    Set("packages",string.Join(" ",c.Packages));Set("links",string.Join(" ",c.Links));
                    cmd.ExecuteNonQuery();count++;
                }
                tx.Commit();
            }
            File.Move(temp,path,true);
            return count;
        }
        finally{File.Delete(temp);}
    }

    public static Card[] Find(string path,Filter q)
    {
        if(q.Limit is <1 or >100 || q.Offset<0 || q.MaxV<q.MinV)throw new DomainError("INVALID_FILTER");
        using var db=Open(path,SqliteOpenMode.ReadOnly);
        using var cmd=db.CreateCommand();
        var clauses=new List<string>();
        var words=new List<string>();
        void Phrase(string column,string? value,bool prefix=false)
        {
            if(string.IsNullOrWhiteSpace(value))return;
            if(value.Length>160)throw new DomainError("FILTER_LENGTH");
            words.Add(column+"\""+value.Trim().Replace("\"","\"\"")+"\""+(prefix?"*":""));
        }
        if(q.Text?.Length>200)throw new DomainError("FILTER_LENGTH");
        foreach(var part in q.Text?.Split(' ',StringSplitOptions.RemoveEmptyEntries)??[])Phrase("",part,true);
        Phrase("purpose:",q.Function);Phrase("parts:",q.Component);Phrase("tags:",q.Tag);
        Phrase("packages:",q.Package);Phrase("links:",q.Uses);
        void Where(string clause,object? value)
        {
            if(value==null)return;
            string name="$p"+clauses.Count;
            cmd.Parameters.AddWithValue(name,value);clauses.Add(clause+name);
        }
        if(words.Count!=0)Where("keywords MATCH ",string.Join(" AND ",words));
        Where("kind=",q.Kind);Where("truth=",q.Truth);Where("origin=",q.Origin);Where("family=",q.Family);
        Where("digest=",q.Digest);
        Where("lo<=",(double?)(q.MinV??q.MaxV));Where("hi>=",(double?)(q.MaxV??q.MinV));
        cmd.CommandText="SELECT card FROM cards"+(words.Count==0?"":" JOIN keywords ON keywords.rowid=cards.rowid")
            +(clauses.Count==0?"":" WHERE "+string.Join(" AND ",clauses))+" ORDER BY cards.rowid LIMIT $n OFFSET $off";
        cmd.Parameters.AddWithValue("$n",q.Limit);cmd.Parameters.AddWithValue("$off",q.Offset);
        using var rows=cmd.ExecuteReader();
        var result=new List<Card>();
        while(rows.Read())result.Add(Wire.Decode<Card>(rows.GetString(0)));
        return [..result];
    }
}
