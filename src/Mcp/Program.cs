using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Workshop.Projects;
using Workshop.Instruments;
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
host.Services.AddMcpServer().WithStdioServerTransport().WithTools<LabTools>(Wire.Options);
await host.Build().RunAsync();
return 0;

public sealed record ProjectLocation(string Path);

[McpServerToolType]
public sealed class LabTools(ProjectLocation location)
{
    private string Run(Request q) => Wire.Encode(Bridge.Invoke(location.Path,q));

    [McpServerTool(Name="project_create"), Description("Create a project. Choose compact (420 sockets) or jameco3220 (4 sections and 7 rail pairs). Only the Jameco supports linkRails for ten removable jumpers. Existing files are protected.")]
    public string Create(string title="Lab A",string[]? tags=null,string? source=null,
        BreadboardType breadboard=BreadboardType.Compact,bool linkRails=false) =>
        Run(new Request(Operation.Create,Title:title,Tags:tags,Source:source){Breadboard=breadboard,LinkRails=linkRails});

    [McpServerTool(Name="project_inspect"), Description("Read projectId, revision, units, component IDs, locks and pinned blueprints. Missing circuit.board.breadboard means compact. On jameco3220 use A1-1 to J63-4, P1-1 to N50-7, VA/VB/VC/GND or their -L lugs. Regulated DC settings are on board.seats[id].supply and readbacks are under assembly.actual.power.")]
    public string Inspect() => Run(new(Operation.Inspect));

    [McpServerTool(Name="part_catalogue"), Description("Search offline parts by type, number, value, package or pin count. Returns up to 100 by default. Check simulated and placeable. Layout parts have nominal geometry and pin names only and block simulation. References cannot be placed. When lookup is true the source is a part search. Page with offset and limit. Flexible parts accept an optional second socket on mountPart. Default pin offsets are in grid pitches from pin 1. Multi-row packages require F at 0 turns or E at 2 turns. Transistors, MOSFETs, regulators and SCRs use three pins along a row. Read the ordered pin names per part. Logic pins use / for active low. For a slot sensor use actuate press to block and release to clear. Capacitor searches accept pF, nF and uF.")]
    public string Catalogue(string query="",int offset=0,int limit=100) => Wire.Encode(PartCatalogue.Search(query).Skip(Math.Max(0,offset)).Take(Math.Clamp(limit,1,250)).ToArray());

    [McpServerTool(Name="project_compare"), Description("Compare intended nets and actual contact groups. Report opens, shorts and missing models.")]
    public string Compare() => Run(new(Operation.Compare));

    [McpServerTool(Name="module_library"), Description("Offline module discovery and placement. search by project name, version, value, component, port or type. Scope all, here, saved, boards, groups or kits. preview the exact token for parts, connections, warnings, suggested local name and independent instance. import pins a copy. place imports if needed and places it in one undo step. Optional alias and instance are IDs. For writes pass projectId, baseRevision and a unique requestId.")]
    public string Modules(string action="search",string? query=null,string scope="all",int offset=0,int limit=24,
        string? token=null,string? alias=null,string? instance=null,Guid? projectId=null,long? baseRevision=null,string? requestId=null)=>
        Run(new(Operation.Modules,baseRevision,requestId,ProjectId:projectId,
            Modules:new(action,query,scope,offset,limit,token,alias,instance)));

    [McpServerTool(Name="assembly_boards"), Description("Inspect named boards, pinned module kits, qualified nets, cable continuity, warnings and probes. In project_edit use kind assembly, target boards, assembly object with action and id. Actions new, select, remove, port (first socket), removePort, save or saveGroup (id module name, optional source), place (module Name@1), connect (first and second Board/Port, optional hex color), open, close, removeCable, tap (id A/B/C/Ref, first Board/Port or Board/#socket, omit to detach), linked, local or demo (blank project).")]
    public string Boards()=>Run(new(Operation.Boards));

    [McpServerTool(Name="project_edit"), Description("Preview or apply one atomic edit group. Supply the observed project and revision. Use a fresh requestId per change. Example edits array is [{\"kind\":\"set\",\"target\":\"R1\",\"value\":1500,\"unit\":\"ohm\"}]. Kinds include set, rename, move, rewire, lock, unlock, unresolved, extract, fork, place, override and upgrade. For a schematic use draw with symbol, route with link, layout, rate, erase, probe, focus, protect or release. Probe A, B, C or Ref by member pin. Focus places a marker on the given member pin. Use mountPart to add or move a catalogue part (target, definition exact part number, version, first socket at pin 1, turns clockwise 0-3). Use actuate with target and text press or release. Use addSupply with target PS1, first positive and second return. Optional supply settings range (16,27,36), volts, amps, uvl, enabled and alarm. Defaults to off. Set with kind power, target PS1, member range, volts, amps or uvl and numeric value. Members on, off and reset take no value. Range changes disable output. Read actual.power and issues on preview. For board-first builds use addPart (target ID, member resistor, capacitor or step, value, unit ohm, uF or V respectively, first and second sockets). boardRate sets a value with its matching unit for a board-only part. fit moves it or places a linked symbol. jumper supports optional color #RRGGBB. recolor changes one target wire or target board with selection of wire IDs. Read electricalRevision to detect measurements that remain current after recoloring. fit and jumper take target, first and second sockets. Other physical edits include clamp, unclamp, unseat, clip (target A, B, C or Ref and first socket), keepBuild and recallBuild. Define a digital block with defineLogic, target name and text formula or block object. Use logic, target workspace and logic page to save inputs, timing and probe. For a PCB use kind pcb, target U1 and boardEdit with action package (value N, D or PW), place or move (x,y offsets in nm), via (absolute x,y nm), stack (layer 2 or 4), lock (layer), fault (value None, Ground, Power, Open) or plan (value Back, Front, Compact).")]
    public string Edit(Guid projectId,long baseRevision,string requestId,Edit[] edits,bool preview=true)
        => Run(new(preview ? Operation.Preview : Operation.Apply,baseRevision,requestId,edits,projectId));

    [McpServerTool(Name="schematic_example"), Description("Return the exact draw, route and probe edits for the loaded RC exercise. Use project_edit on an empty sheet to preview or apply them.")]
    public string Example() => Wire.Encode(Exercise.LoadedRc());

    [McpServerTool(Name="schematic_measure"), Description("Run a frozen drawing at the requested revision or current head. Return DC volts, transient samples, trigger, 63 percent time and generated SPICE decks. Optional save writes raw samples next to the configured project.")]
    public async Task<string> Measure(CancellationToken cancellationToken,long? revision=null,bool spice=false,
        bool save=false,double? threshold=null) =>
        (await Readings.Measure(location.Path,revision,spice,save,threshold,cancellationToken)).Json;

    [McpServerTool(Name="assembly_synchronize"), Description("Read-only two-way review of the current schematic and physical board. Inspect sync.toBoard and sync.toDrawing separately. Review findings, conflicts, before/after steps, and physical preview. Commit a single chosen direction or step via project_edit at exactly this project and revision. A generate/replace step replaces the entire drawing and needs explicit confirmation.")]
    public string Synchronize(Guid projectId,long baseRevision)=>Run(new(Operation.Synchronize,baseRevision,ProjectId:projectId));

    [McpServerTool(Name="assembly_generate"), Description("Preview an editable schematic derived from occupied sockets. Returns draft.sheet, network, paths with contacts and jumpers, changes vs the existing drawing, warnings and an optional edit. Read-only. After review, use project_edit at the same projectId and baseRevision with that one edit. Member replace explicitly replaces an existing unlocked sheet.")]
    public string Generate(Guid projectId,long baseRevision)=>Run(new(Operation.Generate,baseRevision,ProjectId:projectId));

    [McpServerTool(Name="assembly_blueprint"), Description("Show the bench Plan from the drawing, independent of wiring. Preview remains available on a conflict. Edits can only add missing parts or clips. No mutation.")]
    public string Blueprint(Guid projectId,long baseRevision) => Run(new(Operation.Blueprint,baseRevision,ProjectId:projectId));

    [McpServerTool(Name="assembly_plan"), Description("Propose repair against the current wiring, or a build on an empty board. No mutation. Apply proposal.edits with project_edit using the same projectId and baseRevision.")]
    public string Plan(Guid projectId,long baseRevision) => Run(new(Operation.Plan,baseRevision,ProjectId:projectId));

    [McpServerTool(Name="assembly_measure"), Description("Measure the actual occupied contacts with Ref and any of A, B, C, including open circuits. Returns the DC and transient responses. Runs the built-in solver unless spice is requested.")]
    public async Task<string> Actual(CancellationToken cancellationToken,long? revision=null,bool spice=false,
        bool save=false,double? threshold=null) =>
        (await Readings.Measure(location.Path,revision,spice,save,threshold,cancellationToken,true)).Json;

    [McpServerTool(Name="live_scope"), Description("Operation run, compare, latest or replay. Assembly defaults true. Run optionally takes revision, ticks (1..500000, 10 us each), hertz (0 for step, 5/10/20/50/100 for square), msDiv (0.1..10), edge (roll/A+/A-/B+/B-/C+/C-), level in volts and save. Compare against latest capture. Replay solves its original revision again. result.frame.head includes present channel volts and individual LED currents in amps. Start and length select up to 512 samples.")]
    public string Scope(ScopeRequest request,CancellationToken cancellationToken)=>
        ScopeTools.Execute(location.Path,Wire.Encode(request),cancellationToken).Json;

    [McpServerTool(Name="assembly_view"), Description("Save the bench camera without changing the circuit revision. Yaw in degrees, tilt from -90 to 90 degrees (0 is edge-on, negative is underneath), contact separation 0 to 1, zoom 0.45 to 12 and optional panX/panY in viewport units (each limited to ±480 times the larger of 1 and zoom).")]
    public string Orient(Guid projectId,long baseRevision,BenchView camera) =>
        Run(new(Operation.Orient,baseRevision,ProjectId:projectId,Camera:camera));

    [McpServerTool(Name="computer_lab"), Description("Bench-8 teaching computer. For Bench OS use read-only link with optional Byte source and profile. Use preview/apply with boot, launch (name Echo, Monitor, Byte, Landing, Overflow or Underflow, optional text), keys and run, reboot or recover. Inspect capture.system for prompt, service calls, return stack and client locations. For Byte use read-only operation compile or check (optional source, profile learn/compact, keys). Check compares the source evaluator with hardware, including both port transcripts. Use examples with language byte for Carry, Counter, Echo. To install a program use command compile (source, profile) or example (language byte, name). Seek to source with action seek and one-based line and column. Compiled source map in page.live.board.compiled.map. Inspect a project or historical revision with bit 0..7 to trace a gate and optional outputBit to trace a separate LED. Read examples (Carry, Monitor, Landing), fast or compare (from reset, count 1..4096). Preview or apply a batch with projectId, revision and fresh requestId for apply. Commands have action example (name), save/build (source), clock/cycle/step/run (count), keys (text), reset, cursor (edge), wire (bit 1..7, enabled), adder (name Full, Direct or logic block), store/recall (slot 1..3). Check page.error, capture.stop and capture.comparison.mismatch.")]
    public string ComputerLab(ComputerRequest request)=>ComputerTools.Execute(location.Path,Wire.Encode(request)).Json;

    [McpServerTool(Name="firmware_lab"), Description("Use operation review for unverified saved source without building or running it. Use inspect for the HiFive1 session or examples to list lessons. For preview or apply supply projectId, revision, fresh requestId and commands with action example (name Blink, Button, Timer, Serial), save or build (files main, io, profile debug/fast), step, run (count), reset, break (address or file and line), button (enabled), rx (text), loopback, bind (logic name) or cursor (tick). Inspect page.failed before assuming the active image changed. Address and length select a RAM window. Returns registers, mapped instructions, events and cursor state.")]
    public string Firmware(FirmwareRequest request)=>FirmwareTools.Execute(location.Path,Wire.Encode(request)).Json;

    [McpServerTool(Name="library_lab"), Description("Search the project folder library by filter, inspect or preview key id@version, compare key with other, or rebuild. Use review with info and format spice/kicad/circuit-json and document, fork and key/target/value, definition and key, drawing, layout or experiment. Only save with the returned review digest writes a version. Share returns reviewed data locally. Place or upgrade (target X1) returns proposed edits, apply via project_edit with observed revision.")]
    public string Library(Workshop.Catalogue.LibraryRequest request)=>
        Workshop.Catalogue.LibraryTools.Execute(location.Path,Wire.Encode(request)).Json;

    [McpServerTool(Name="pcb_lab"), Description("Inspect the Lab B XOR PCB, get copper diagnostics, compare plans, export KiCad or import a document for read-only comparison. Use request.operation inspect, check, plans, import or export and an optional preview array of boardEdit steps. All queries are read-only.")]
    public string Board(PcbRequest request)=>PcbTools.Execute(location.Path,Wire.Encode(request)).Json;

    [McpServerTool(Name="pcb_view"), Description("Set the board camera, layer masks and probe without changing copper or revision. Use bookmark A or B to save this view.")]
    public string ViewBoard(Guid projectId,long baseRevision,PcbView view,string? bookmark=null)=>
        Run(new(Operation.BoardView,baseRevision,ProjectId:projectId,View:view,Bookmark:bookmark));

    [McpServerTool(Name="logic_lab"), Description("Read a revision without mutation. Use request.operation catalog, inspect, table, run or bridge. Set page.module and optional vectors with ns, bits and expect, or expression for combinational preview. Run returns simultaneous net changes with delta cycles, samples and diagnostics. Supply start/length for event or table pages, timeNs to probe. Bridge converts points or an instrument record to threshold logic.")]
    public string Logic(LogicRequest request,CancellationToken cancellationToken) =>
        LogicTools.Execute(location.Path,Wire.Encode(request),cancellationToken).Json;

    [McpServerTool(Name="instrument_study"), Description("Instrument workspace. Send request.operation presets, run, sweep, list, read, replay, compare, cursor, samples, spectrum or export. Run and sweep require setup.target. Use assembly or drawing without drive to inherit project voltage. Filter is an independent example. Optional revision and save. For sweep provide axis and values. For saved captures pass id. Optional baseline is a saved ID. Cursor timeMs is relative to trigger or record start. Samples or spectrum pages use start and length up to 512. Export creates CSV beside the configured project.")]
    public string Instruments(Study request,CancellationToken cancellationToken) =>
        Studies.Execute(location.Path,Wire.Encode(request),cancellationToken).Json;

    [McpServerTool(Name="project_save"), Description("Checkpoint the current revision. Accepted edits are also saved automatically.")]
    public string Save(Guid projectId,long baseRevision) => Run(new(Operation.Save,baseRevision,ProjectId:projectId));

    [McpServerTool(Name="project_save_as"), Description("Save a complete independent project beside the configured file under an unused name. Returns the copy's projectId. This connection stays with the original.")]
    public string SaveAs(Guid projectId,long baseRevision,string title) =>
        Run(new(Operation.SaveAs,baseRevision,ProjectId:projectId,Title:title));

    [McpServerTool(Name="project_replay"), Description("Read an earlier revision without changing the current project.")]
    public string Replay(long atRevision) => Run(new(Operation.Replay,AtRevision:atRevision));

    [McpServerTool(Name="project_undo"), Description("Undo the last accepted group. Creates a new revision.")]
    public string Undo(Guid projectId,long baseRevision,string requestId) => Run(new(Operation.Undo,baseRevision,requestId,ProjectId:projectId));

    [McpServerTool(Name="project_redo"), Description("Redo one undone group. Creates a new revision.")]
    public string Redo(Guid projectId,long baseRevision,string requestId) => Run(new(Operation.Redo,baseRevision,requestId,ProjectId:projectId));
}
