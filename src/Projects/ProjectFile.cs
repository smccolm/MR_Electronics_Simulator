using System.Text;
using System.Text.Json;
using Workshop.Core;

namespace Workshop.Projects;

public static partial class ProjectFile
{
    private sealed record Legacy(int Schema, Guid ProjectId, string Title, string Lead);

    public static Project Read(string path)
    {
        using var input = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read | FileShare.Delete);
        using var reader = new StreamReader(input);
        return Parse(reader.ReadToEnd());
    }

    public static Project Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind!=JsonValueKind.Object || !doc.RootElement.TryGetProperty("schema",out var node)
                || node.ValueKind!=JsonValueKind.Number || !node.TryGetInt32(out int schema)) throw new JsonException();
            if (schema is >=2 and <=Session.CurrentSchema) return Wire.Decode<Project>(json) with { Schema=Session.CurrentSchema };
            if (schema!=1) throw new DomainError("UNSUPPORTED_SCHEMA");
            var old = Wire.Decode<Legacy>(json);
            if (old.Lead is not ("B10" or "B11")) throw new JsonException();
            return new(Session.CurrentSchema,old.ProjectId,old.Title,["RC"],"Lab A / schema 1",
                old.Lead=="B10" ? [] : [new(Operation.Apply,0,"migration-1",
                    [new(Change.Move,"J1",Text:old.Lead,Member:"J1.1")],old.ProjectId)]);
        }
        catch (JsonException) { throw new DomainError("INVALID_PROJECT"); }
    }

    internal static void Write(string path, Project data, bool create, bool recovery = false)
    {
        string tmp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var output = new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(output,data,Wire.Options);
                output.Flush(flushToDisk:true);
            }
            if (create) File.Move(tmp,path);
            else File.Replace(tmp,path,recovery ? null : path+".bak");
        }
        finally { File.Delete(tmp); }
    }
}

// Hold the lease for the Godot scene lifetime or one standalone transaction.
// Only the owner may load, validate, append to and replace the project.
public sealed class Owner : IDisposable
{
    private readonly FileStream lease;
    private readonly string path;
    private readonly object gate = new();
    private Session? session;
    private readonly CancellationTokenSource stop = new();
    private Task? server;

    public Owner(string file)
    {
        path = Path.GetFullPath(file);
        if (!path.EndsWith(".mrlab",StringComparison.OrdinalIgnoreCase)) throw new DomainError("PROJECT_EXTENSION");
        try { lease = File.Open(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
        catch (IOException) when (File.Exists(path+".lock")) { throw new DomainError("BUSY"); }
    }

    private void Save(Project data) => ProjectFile.Write(path,data,false);

    // A file-bound save-as keeps the source lease and revision stable. The
    // bridge stays bound to its original project, even after making a copy.
    private ModuleLibrary? modules,desktopModules;
    public void SelectModuleFolder(string folder)
    {
        lock(gate)desktopModules=new ModuleLibrary(path,Path.GetFullPath(folder));
    }
    public Reply DesktopModules(Request q)
    {
        lock(gate)
        {
            if(desktopModules==null)return Dispatch(q);
            if(q.Operation!=Operation.Modules || q.Transfer!=null)return new(false,"INVALID_MODULE_REQUEST");
            try{return desktopModules.Run(session!,q);}
            catch(DomainError e){return new(false,e.Code);}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){return new(false,"FILE_ERROR");}
        }
    }
    private long historyRevision=-1;
    private (string,string) history;
    public (string Undo,string Redo) History
    {
        get
        {
            lock(gate)
            {
                if(session!=null && historyRevision!=session.Revision)
                {history=session.History();historyRevision=session.Revision;}
                return history;
            }
        }
    }
    private Reply Handle(Request q)
    {
        if(q.Transfer!=null)throw new DomainError("INTERNAL_TRANSFER");
        if(q.Operation==Operation.Modules)
            return (modules??=new ModuleLibrary(path)).Run(session!,q);
        if(q.Modules!=null)throw new DomainError("INVALID_MODULE_REQUEST");
        if(q.Operation!=Operation.SaveAs)return session!.Dispatch(q);
        var copy=session!.Copy(q);
        string target=Path.Combine(Path.GetDirectoryName(path)!,copy.Title+".mrlab");
        if(File.Exists(target) || File.Exists(target+".bak"))throw new DomainError("ALREADY_EXISTS");
        using var destination=new Owner(target);
        var verified=new Session(copy);
        var reply=verified.Dispatch(new(Operation.Inspect));
        ProjectFile.PublishCopy(path,session.Id,target,copy);
        return reply with {Code="SAVED_AS"};
    }

    public Reply Dispatch(Request q)
    {
        lock (gate)
        {
            try
            {
                if (session!=null) return Handle(q);
                bool exists = File.Exists(path);
                if (q.Operation==Operation.Create)
                {
                    if (exists || File.Exists(path+".bak")) throw new DomainError("ALREADY_EXISTS");
                    var project = Session.New(q);
                    var next = new Session(project,Save);
                    ProjectFile.Write(path,project,true);
                    session=next;
                    return next.Dispatch(new(Operation.Inspect)) with { Code="CREATED" };
                }
                if (exists)
                {
                    try { session = new Session(ProjectFile.Read(path),Save); }
                    catch (DomainError e) when (q.Operation==Operation.Recover && e.Code!="UNSUPPORTED_SCHEMA") { }
                    if (session!=null) return Handle(q);
                }
                if (q.Operation!=Operation.Recover) throw new DomainError("NOT_FOUND");
                if (!File.Exists(path+".bak")) throw new DomainError("BACKUP_MISSING");
                var backup = ProjectFile.Read(path+".bak");
                var recovered = new Session(backup,Save);
                ProjectFile.Write(path,backup,!exists,true);
                session = recovered;
                return recovered.Dispatch(new(Operation.Inspect)) with { Code="RECOVERED" };
            }
            catch (DomainError e) { return new(false,e.Code,Detail:e.Message); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(false,"FILE_ERROR"); }
        }
    }

    public BoardViews? Views { get { lock (gate) return session?.Views; } }
    public BenchView? Camera { get { lock (gate) return session?.Camera; } }
    public long Revision { get { lock (gate) return session?.Revision ?? -1; } }

    public void Listen() => server ??= Task.Run(()=>Bridge.Serve(path,Dispatch,stop.Token));
    public void Dispose()
    {
        stop.Cancel();
        try { server?.GetAwaiter().GetResult(); }
        finally { stop.Dispose(); lease.Dispose(); }
    }
}
