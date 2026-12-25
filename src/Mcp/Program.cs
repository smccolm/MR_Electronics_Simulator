using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Workshop.Projects;
using Workshop.Core;

if (args is not ["--file",var path] || !Path.IsPathFullyQualified(path) ||
    !path.EndsWith(".mrlab",StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Usage: Mcp --file ABSOLUTE_PATH.mrlab");
    return 2;
}

var host=Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults=true });
host.Logging.ClearProviders();
host.Logging.AddConsole(o=>o.LogToStandardErrorThreshold=LogLevel.Trace).SetMinimumLevel(LogLevel.Error);
host.Services.AddSingleton(new ProjectLocation(path));
host.Services.AddMcpServer().WithStdioServerTransport().WithTools<LabTools>();
await host.Build().RunAsync();
return 0;

public sealed record ProjectLocation(string Path);

[McpServerToolType]
public sealed class LabTools(ProjectLocation location)
{
    private string Run(Request q) => Wire.Encode(Bridge.Invoke(location.Path,q));

    [McpServerTool(Name="project_create"), Description("Create Lab A at the configured path. Existing files are protected.")]
    public string Create(string title="Lab A",string[]? tags=null,string? source=null) =>
        Run(new(Operation.Create,Title:title,Tags:tags,Source:source));

    [McpServerTool(Name="project_inspect"), Description("Read projectId, revision, units, component IDs, locks and pinned blueprints.")]
    public string Inspect() => Run(new(Operation.Inspect));

    [McpServerTool(Name="project_compare"), Description("Compare intended nets and actual contact groups. Report opens, shorts and missing models.")]
    public string Compare() => Run(new(Operation.Compare));

    [McpServerTool(Name="project_edit"), Description("Preview or apply one atomic edit group. Supply the observed project and revision. Use a fresh requestId per change. Example editsJson is [{\"kind\":\"set\",\"target\":\"R1\",\"value\":1500,\"unit\":\"ohm\"}]. Kinds include set, rename, move, rewire, lock, unlock, unresolved, extract, fork, place, override and upgrade.")]
    public string Edit(Guid projectId,long baseRevision,string requestId,string editsJson,bool preview=true)
    {
        try { return Run(new(preview ? Operation.Preview : Operation.Apply,baseRevision,requestId,
            Wire.Decode<Edit[]>(editsJson),projectId)); }
        catch (System.Text.Json.JsonException) { return Wire.Encode(new Reply(false,"INVALID_EDIT")); }
    }

    [McpServerTool(Name="project_save"), Description("Checkpoint the current revision. Accepted edits are also saved automatically.")]
    public string Save(Guid projectId,long baseRevision) => Run(new(Operation.Save,baseRevision,ProjectId:projectId));

    [McpServerTool(Name="project_replay"), Description("Read an earlier revision without changing the current project.")]
    public string Replay(long atRevision) => Run(new(Operation.Replay,AtRevision:atRevision));

    [McpServerTool(Name="project_undo"), Description("Undo the last accepted group. Creates a new revision.")]
    public string Undo(Guid projectId,long baseRevision,string requestId) => Run(new(Operation.Undo,baseRevision,requestId,ProjectId:projectId));

    [McpServerTool(Name="project_redo"), Description("Redo one undone group. Creates a new revision.")]
    public string Redo(Guid projectId,long baseRevision,string requestId) => Run(new(Operation.Redo,baseRevision,requestId,ProjectId:projectId));
}
