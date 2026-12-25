using Microsoft.Data.Sqlite;
using Workshop.Projects;

namespace Workshop.Catalogue;

public sealed record Hit(string Id,string Title,string Tags,string Source,string File);
public static class Index
{
    public const string Name = ".mr-catalogue.sqlite";
    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=path, Mode=mode, Pooling=false }.ToString());
        db.Open();
        return db;
    }
    public static int Rebuild(string root)
    {
        string path=Path.Combine(root,Name), tmp=path+"."+Guid.NewGuid().ToString("N");
        int count=0;
        try
        {
            using (var db=Open(tmp,SqliteOpenMode.ReadWriteCreate))
            using (var tx=db.BeginTransaction())
            {
                using var cmd=db.CreateCommand();
                cmd.Transaction=tx;
                cmd.CommandText="CREATE VIRTUAL TABLE entries USING fts5(id UNINDEXED,title,tags,source,file UNINDEXED)";
                cmd.ExecuteNonQuery();
                cmd.CommandText="INSERT INTO entries VALUES($id,$title,$tags,$source,$file)";
                foreach (var file in Directory.EnumerateFiles(root,"*.mrlab").Order(StringComparer.Ordinal))
                {
                    var project=ProjectFile.Read(file);
                    var head=new Session(project).Dispatch(new(Operation.Inspect));
                    void Add(string id,string title,string source)
                    {
                        cmd.Parameters.Clear();
                        cmd.Parameters.AddWithValue("$id",id);
                        cmd.Parameters.AddWithValue("$title",title);
                        cmd.Parameters.AddWithValue("$tags",string.Join(" ",project.Tags));
                        cmd.Parameters.AddWithValue("$source",source);
                        cmd.Parameters.AddWithValue("$file",Path.GetFileName(file));
                        cmd.ExecuteNonQuery();
                        count++;
                    }
                    Add(project.ProjectId.ToString(),project.Title,project.Source);
                    foreach (var (key,def) in head.Circuit!.Library)
                        Add(project.ProjectId+"/"+key,def.Title,def.Source);
                }
                tx.Commit();
            }
            File.Move(tmp,path,true);
            return count;
        }
        finally { File.Delete(tmp); }
    }

    public static List<Hit> Search(string root,string text)
    {
        using var db=Open(Path.Combine(root,Name),SqliteOpenMode.ReadOnly);
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT * FROM entries WHERE entries MATCH $q ORDER BY rank,id LIMIT 100";
        cmd.Parameters.AddWithValue("$q","\""+text.Replace("\"","\"\"")+"\"");
        using var rows=cmd.ExecuteReader();
        var hits = new List<Hit>();
        while (rows.Read()) hits.Add(new(rows.GetString(0),rows.GetString(1),rows.GetString(2),rows.GetString(3),rows.GetString(4)));
        return hits;
    }
}
