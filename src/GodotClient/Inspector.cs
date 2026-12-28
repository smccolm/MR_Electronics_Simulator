using System;
using System.Linq;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

// The view retains the revision it actually displayed. Clicks never silently
// rebase onto a change that arrived on the pipe between frames.
internal sealed class Inspector : IDisposable
{
    private readonly Workshop.Projects.Owner? owner;
    private readonly Session? scratch;
    private Reply visible;
    public Reply View => visible;
    public string? File { get; }
    public Build Current => visible.Build!;
    public bool CanUndo => visible.CanUndo;
    public bool CanRedo => visible.CanRedo;
    public bool Locked(string id) => visible.Circuit!.Locks.Contains(id);
    public string Identity=>visible.ProjectId!.Value.ToString("N")[..8];
    public string? CopyOrigin {get;set;}
    public string? ExternalSummary {get;private set;}
    public string Title => visible.Title!;
    public string? Status { get; private set; }
    public int Findings => visible.Comparison!.Findings.Length;
    public string? Issue => visible.Comparison!.Findings.Length>0 ? visible.Comparison.Findings[0].Code : null;
    public bool Persistent => owner!=null;

    public Inspector SaveAs(string name,long revision)
    {
        if(owner==null)throw new DomainError("NO_FILE");
        var reply=owner.Dispatch(new(Operation.SaveAs,revision,ProjectId:visible.ProjectId,Title:name));
        if(!reply.Ok)throw new DomainError(reply.Code);
        var path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(File!)!,reply.Title+".mrlab");
        var next=new Inspector(path,false);
        if(next.View.ProjectId==reply.ProjectId)return next;
        next.Dispose();
        throw new DomainError("PROJECT_CONFLICT");
    }

    public static Inspector CreateProject(string folder,string title,BreadboardType breadboard=BreadboardType.Compact,bool linkRails=false)
    {
        string name=ProjectFile.ProjectName(title);
        string path=System.IO.Path.Combine(folder,name+".mrlab");
        foreach(string extension in new[]{"",".bak",".captures",".studies"})
            if(System.IO.File.Exists(path+extension) || System.IO.Directory.Exists(path+extension))
                throw new DomainError("ALREADY_EXISTS");
        return new Inspector(path,false,name,breadboard,linkRails);
    }

    public Inspector(string? path,bool createDefault,string? newProject=null,BreadboardType breadboard=BreadboardType.Compact,bool linkRails=false)
    {
        File=path;
        if (path==null)
        {
            scratch=new Session(Session.New(new(Operation.Create)));
            visible=scratch.Dispatch(new(Operation.Inspect));
            return;
        }
        owner=new Workshop.Projects.Owner(path);
        try
        {
            visible=newProject==null ? owner.Dispatch(new(Operation.Inspect))
                : owner.Dispatch(new(Operation.Create,Title:newProject,Tags:["Project"],Source:"New project"){Breadboard=breadboard,LinkRails=linkRails});
            if (createDefault && visible.Code=="NOT_FOUND") visible=owner.Dispatch(new(Operation.Create));
            if (!visible.Ok) throw new DomainError(visible.Code);
            owner.Listen();
        }
        catch { owner.Dispose(); throw; }
    }

    public bool Refresh()
    {
        if (owner==null || (owner.Revision==Current.Revision && owner.Camera==visible.Camera && owner.Views==visible.Views)) return false;
        var before=visible;
        visible=owner.Dispatch(new(Operation.Inspect));
        ExternalSummary=$"External change · r{before.Revision} → r{visible.Revision}";
        if(before.Revision!=visible.Revision)
        {
            try
            {
                var log=ProjectFile.Read(File!);
                var recent=log.Events.Skip((int)before.Revision).TakeLast(12);
                ExternalSummary+="\n"+string.Join("\n",recent.Select(r=>$"r{r.BaseRevision+1}   {r.Operation}   "+
                    string.Join(", ",(r.Edits??[]).Select(e=>$"{e.Kind} {e.Target}"))));
            }
            catch(Exception){ExternalSummary+=" · Details unavailable";}
        }
        else ExternalSummary+=" · View changed";
        Status="External edit";
        return true;
    }

    public string ModuleDirectory=>System.IO.Path.GetDirectoryName(File!)!;
    public void BrowseModules(string folder)=>owner!.SelectModuleFolder(folder);
    public (string Undo,string Redo) History=>owner?.History??("","");
    public Reply QueryModules(ModuleQuery query,Guid projectId,long revision)=>
        owner?.DesktopModules(new(Operation.Modules,revision,ProjectId:projectId,Modules:query))??new(false,"NO_FILE");

    public Reply ImportModule(ModuleQuery query,long revision)
    {
        var result=owner?.DesktopModules(new(Operation.Modules,revision,Guid.NewGuid().ToString("N"),
            ProjectId:visible.ProjectId,Modules:query))??new Reply(false,"NO_FILE");
        if(result.Ok){visible=result;Status=null;}
        return result;
    }

    public void Send(Operation operation,params Edit[] edits)
    {
        var request=new Request(operation,Current.Revision,Guid.NewGuid().ToString("N"),
            edits.Length==0 ? null : edits,visible.ProjectId);
        var reply=owner?.Dispatch(request) ?? scratch!.Dispatch(request);
        if (reply.Ok) visible=reply;
        else Refresh();
        Status=reply.Ok ? (operation==Operation.Save ? $"Project saved · {Title} · r{visible.Revision}" : null) : reply.Code;
    }

    public void BoardView(PcbView view,string? bookmark)
    {
        var q=new Request(Operation.BoardView,Current.Revision,ProjectId:visible.ProjectId,View:view,Bookmark:bookmark);
        var result=owner?.Dispatch(q) ?? scratch!.Dispatch(q);
        if(result.Ok)visible=result;else Refresh();
        Status=result.Ok ? null : result.Code;
    }

    public void Orient(BenchView camera)
    {
        var q=new Request(Operation.Orient,Current.Revision,ProjectId:visible.ProjectId,Camera:camera);
        var result=owner?.Dispatch(q) ?? scratch!.Dispatch(q);
        if(result.Ok)visible=result;
        Status=result.Ok ? null : result.Code;
    }

    public void Cycle(string id)
    {
        var p=visible.Circuit!.Parts[id];
        var kit=p.Unit=="ohm" ? Circuit.Resistors : Circuit.Capacitors;
        var next=kit[(kit.IndexOf(p.Value)+1)%kit.Length];
        Send(Operation.Apply,new Edit(Change.Set,id,next,p.Unit));
    }

    public void Dispose() => owner?.Dispose();
}
