using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Workshop.Projects;

namespace Workshop;

// Desktop preferences belong to this user, never to a shared .mrlab file.
internal sealed class HomeProfile
{
    private sealed record State(bool Reopen,bool Closed,string[] Recent);
    internal static readonly StringComparer Paths=OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal;
    internal readonly string Folder;
    private readonly string file;
    internal bool Reopen {get;private set;}
    private bool closed;
    internal string? Resume=>Reopen && !closed?Recent.FirstOrDefault():null;
    internal readonly List<string> Recent=new();
    internal string Warning {get;private set;}="";
    internal static string Examples=>Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!,"examples");
    internal static bool IsExample(string path)=>Paths.Equals(Path.GetDirectoryName(path),Examples);
    internal static string[] Samples()=>Directory.Exists(Examples)?
        Directory.GetFiles(Examples,"*.mrlab").OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray():[];

    internal HomeProfile(string folder)
    {
        Folder=Path.TrimEndingDirectorySeparator(folder);
        file=Path.Combine(Folder,"home.json");
        try
        {
            if(File.Exists(file))
            {
                var state=JsonSerializer.Deserialize<State>(File.ReadAllText(file))??throw new JsonException();
                if(state.Recent==null)throw new JsonException();
                Reopen=state.Reopen;closed=state.Closed;
                foreach(string path in state.Recent)
                    if(!string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) &&
                       Path.GetExtension(path).Equals(".mrlab",StringComparison.OrdinalIgnoreCase) &&
                       !IsExample(path) && !Recent.Contains(path,Paths))Recent.Add(path);
                Trim();
                return;
            }
        }
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {Warning="Could not read Home settings. Using the project folder.";}
        try
        {
            Recent.AddRange(Directory.EnumerateFiles(Folder,"*.mrlab")
                .Where(p=>!File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                .OrderByDescending(File.GetLastWriteTimeUtc).Take(12));
            var legacy=Path.Combine(Folder,"last-project.txt");
            if(File.Exists(legacy))
            {
                var path=Path.Combine(Folder,ProjectFile.ProjectName(File.ReadAllText(legacy))+".mrlab");
                if(File.Exists(path))Promote(path);
            }
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or Workshop.Core.DomainError)
        {Warning="Use Open Project to browse for a saved project.";}
    }

    private void Trim(){if(Recent.Count>12)Recent.RemoveRange(12,Recent.Count-12);}
    private void Promote(string path)
    {
        Recent.RemoveAll(p=>Paths.Equals(path,p));
        Recent.Insert(0,path);Trim();
    }
    internal void Remember(string path){if(IsExample(path))return;Promote(path);closed=false;Save();}
    internal void Closed(){closed=true;Save();}
    internal void Startup(bool enabled){Reopen=enabled;closed=!enabled;Save();}
    internal void Forget(string path)
    {
        if(Recent.Count>0 && Paths.Equals(path,Recent[0]))closed=true;
        Recent.RemoveAll(p=>Paths.Equals(path,p));Save();
    }
    private void Save()
    {
        try
        {
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temp,JsonSerializer.Serialize(new State(Reopen,closed,Recent.ToArray())));
            File.Move(temp,file,true);
            Warning="";
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException)
        {Warning="Could not save Home settings. Check your project folder permissions.";}
    }
}
