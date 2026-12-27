using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Workshop.Core;

namespace Workshop.Projects;

public static partial class ProjectFile
{
    // Accept a display name only. In particular a bridge request cannot pick
    // a directory, write a stream or address a Windows device.
    public static string ProjectName(string? title)
    {
        var name=title?.Trim()??"";
        if(name.EndsWith(".mrlab",StringComparison.OrdinalIgnoreCase))name=name[..^6].TrimEnd();
        if(name.Length is 0 or >80 || name[0]=='.' || name[^1]=='.' ||
            name.Any(c=>char.IsControl(c) || "<>:\"/\\|?*".Contains(c)) ||
            Regex.IsMatch(name.Split('.')[0].TrimEnd(),@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9¹²³]|LPT[0-9¹²³])$",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            throw new DomainError("INVALID_PROJECT_NAME");
        return name;
    }

    // Archived measurements carry their project ID both in the filename
    // and in the record. Retain record IDs, baseline links and history order.
    public static long ValidateBackup(string path)
    {
        using var lease = new Owner(path);
        return new Session(Read(path+".bak")).Revision;
    }

    // Desktop-only. The user picks a local example or a locked project's backup.
    // Never replace the source, lease the destination and replay before publishing.
    public static string OpenCopy(string path, string folder, string title, bool backup=false)
    {
        using var lease = backup ? new Owner(path) : null;
        var data = Read(backup ? path+".bak" : path);
        var original = new Session(data);
        var copy = original.Copy(new(Operation.SaveAs,original.Revision,ProjectId:original.Id,Title:title));
        var target = Path.Combine(folder,copy.Title+".mrlab");
        using var destination = new Owner(target);
        _ = new Session(copy);
        PublishCopy(path,original.Id,target,copy);
        return target;
    }

    private static void CopyArchive(string source,Guid previous,string target,Guid next,bool rack)
    {
        if(!Directory.Exists(source))return;
        if(File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint))throw new DomainError("INVALID_ARCHIVE");
        foreach(string file in Directory.EnumerateFiles(source,$"{previous:N}-*.json"))
        {
            var info=new FileInfo(file);
            if(info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.Length>(rack?4000000:16000000))
                throw new DomainError("INVALID_ARCHIVE");
            JsonObject record;
            try
            {
                record=JsonNode.Parse(File.ReadAllBytes(file)) as JsonObject ?? throw new JsonException();
                var data=rack?record["data"] as JsonObject:record;
                if(data==null || data["projectId"] is not JsonValue value ||
                    !value.TryGetValue<Guid>(out var id) || id!=previous)throw new JsonException();
                data["projectId"]=next;
            }
            catch(Exception ex) when(ex is JsonException or ArgumentException)
            {throw new DomainError("INVALID_ARCHIVE");}
            Directory.CreateDirectory(target);
            var dest=Path.Combine(target,next.ToString("N")+info.Name[32..]);
            File.WriteAllText(dest,record.ToJsonString(Wire.Options));
            File.SetLastWriteTimeUtc(dest,info.LastWriteTimeUtc);
        }
    }

    internal static void PublishCopy(string source,Guid previous,string target,Project copy)
    {
        string[] folders=[".captures",".studies"];
        if(File.Exists(target) || File.Exists(target+".bak") || Directory.Exists(target) ||
            folders.Any(ext=>Directory.Exists(target+ext) || File.Exists(target+ext)))
            throw new DomainError("ALREADY_EXISTS");

        // Publish the project last so a failed archive copy never becomes an
        // openable project. The target lease prevents a competing workshop save.
        string stage=Path.Combine(Path.GetDirectoryName(target)!,".copy-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var moved=new List<string>();
        try
        {
            foreach(var ext in folders)
                CopyArchive(source+ext,previous,Path.Combine(stage,ext),copy.ProjectId,ext==".studies");
            foreach(var ext in folders)
            {
                var folder=Path.Combine(stage,ext);
                if(!Directory.Exists(folder))continue;
                Directory.Move(folder,target+ext);
                moved.Add(ext);
            }
            Write(target,copy,true);
        }
        catch
        {
            foreach(var ext in moved)Directory.Move(target+ext,Path.Combine(stage,ext));
            throw;
        }
        finally { Directory.Delete(stage,true); }
    }
}
