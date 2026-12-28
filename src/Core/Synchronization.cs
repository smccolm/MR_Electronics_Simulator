namespace Workshop.Core;

public sealed record SyncStep(string Action,string Target,string Before,string After,Edit[] Edits);
public sealed record SyncPlan(SyncStep[] Steps,Issue[] Conflicts,Placement? Board=null,Sheet? Drawing=null)
{
    public Edit[] Edits=>Steps.SelectMany(s=>s.Edits).ToArray();
    public bool ReplacesDrawing=>Steps.Any(s=>s.Edits.Any(e=>e.Kind==Change.Generate && e.Member=="replace"));
}
public sealed record SyncReview(SyncPlan ToBoard,SyncPlan ToDrawing,Issue[] Findings,bool Equivalent,int Attempts);

public static class Synchronization
{
    // Only transfer the rating or model state of a part with the same identity.
    // A package's physical rotation never changes symbol orientation or pin order.
    internal static Circuit CopyPart(Circuit c,Edit edit)
    {
        string id=edit.Target;
        var old=c.Board.Seats.GetValueOrDefault(id);
        if(edit.Version!=1 || !c.Drawing.Symbols.TryGetValue(id,out var symbol) || !BoardRouter.DeviceSymbol(symbol) ||
            old!=null && !BoardRouter.Compatible(symbol,old))throw new DomainError("PACKAGE_CONFLICT",id);
        if(edit.Member=="board")
        {
            if(symbol.Package!=null)throw new DomainError("FIXED_PACKAGE",id);
            var seat=new Seat(BoardMap.Get(edit.First).Id,BoardMap.Get(edit.Second).Id,
                symbol.Shape.ToString().ToLowerInvariant(),symbol.Value,Supply:symbol.Supply);
            return BenchSupply.Protect(c with {Board=c.Board.Insert(id,seat)});
        }
        if(edit.Member!="drawing" || old?.Value==null)throw new DomainError("SYNC_DIRECTION",id);
        if(c.Drawing.Locked.Contains(id))throw new DomainError("LOCKED",id);
        var next=symbol with {Value=old.Value.Value,Supply=old.Supply,
            Package=symbol.Package==null?null:symbol.Package with {Pressed=old.Package!.Pressed}};
        return c with {Drawing=c.Drawing with {Symbols=c.Drawing.Symbols.SetItem(id,next.Validate(c.Library))}};
    }

    private static string Part(Seat? seat)
    {
        if(seat==null)return "Not placed";
        string name=seat.Package?.Number??seat.Model;
        string spec=seat.Supply!=null?Power(seat.Supply):seat.Model=="switch"?seat.Package!.Pressed?"held":"open":
            seat.Model=="slot"?seat.Package!.Pressed?"blocked":"clear":
            seat.Value!=null?Rate(seat.Model,seat.Value.Value):"";
        return $"{name} {spec}   {seat.First} – {seat.Second}".Trim();
    }
    private static string Power(BenchSupply p)=>$"{p.Volts:G29} V / {p.Amps:G29} A  {(p.Alarm?"alarm":p.Enabled?"on":"off")}  ·  {p.Range} V range, UVL {p.Uvl:G29} V";
    private static string Rate(string model,decimal value)=>model switch
    {
        "resistor"=>$"{value:G29} Ω","capacitor"=>$"{value:G29} µF","nand" or "and" or "or" or "xor" or "bjt" or "mosfet" or "driver" or "regulator" or "logic" or "comparator" or "sequence" or "display" or "layout" or "timer" or "opamp" or "scr" or "opto"=>"",_=>$"{value:G29} V"
    };
    private static string Setting(Symbol s)=>s.Supply!=null?Power(s.Supply):s.Shape==Shape.Switch?
        s.Package!.Pressed?"Held":"Open":s.Shape==Shape.Slot?s.Package!.Pressed?"Blocked":"Clear":Rate(s.Shape.ToString().ToLowerInvariant(),s.Value);

    public static SyncReview Review(Circuit c)
    {
        var report=Continuity.Inspect(c);
        var proposal=BoardRouter.Plan(c,true);
        var toBoard=BoardSteps(c,proposal);
        var toDrawing=DrawingSteps(c,report);
        var findings=new List<Issue>();
        if(report.EquivalentNets!=null && report.Matches)
            findings.Add(new("EQUIVALENT","board","Equivalent connections. Keep the placement and interchangeable resistor leads."));
        if(toDrawing.ReplacesDrawing && report.Differences.Any(i=>i.Code is "OPEN" or "SHORT"))
            findings.Add(new("AMBIGUOUS_WIRING","drawing","No unique pin move preserves the layout. Review a complete replacement or repair the board."));
        findings.AddRange(report.Differences);
        findings.AddRange(report.Actual.Issues);
        if(proposal.Preview is { } next)
            foreach(var issue in Continuity.Inspect(c with {Board=next}).Actual.Issues)
                if(!findings.Contains(issue))findings.Add(issue);
        return new(toBoard,toDrawing,[..findings],report.EquivalentNets!=null && report.Matches,proposal.Attempts);
    }

    private static SyncPlan BoardSteps(Circuit c,Proposal proposal)
    {
        if(proposal.Preview is not { } next)return new([],proposal.Constraints);
        var steps=new List<SyncStep>();
        // Group paired unseat/reseat and press events. Where two placements
        // depend on freeing each other's sockets, retain the atomic batch.
        foreach(var group in proposal.Edits.GroupBy(e=>(e.Target,Clip:e.Kind==Change.Clip)))
        {
            var id=group.Key.Target;
            if(group.Key.Clip)
            {
                steps.Add(new("Probe",id,c.Board.Clips.GetValueOrDefault(id)??"Unbound",
                    next.Clips.GetValueOrDefault(id)??"Unbound",[..group]));
                continue;
            }
            var before=c.Board.Seats.GetValueOrDefault(id);
            var after=next.Seats.GetValueOrDefault(id);
            string action=before==null?after?.Model=="jumper"?"Wire":"Place":after==null?"Remove":
                before.First==after.First && before.Second==after.Second?"Update":"Move";
            steps.Add(new(action,id,Part(before),Part(after),[..group]));
        }
        try
        {
            var board=steps.SelectMany(s=>s.Edits).Aggregate(c,(trial,e)=>trial.Apply(e)).Board;
            if(!board.Seats.SequenceEqual(next.Seats))throw new DomainError("DEPENDENCY");
        }
        catch(DomainError)
        {
            steps=[new("Move together",string.Join(", ",steps.Select(s=>s.Target)),
                "Shared sockets must be cleared together.","See green placements on the board.",proposal.Edits)];
        }
        return new([..steps],[],next);
    }

    private static SyncPlan DrawingSteps(Circuit c,Inspection report)
    {
        if(c.Board.Seats.Count==0)
            return new([],[new("EMPTY_BOARD","board","Place parts before reading a drawing from the board.")]);
        var steps=new List<SyncStep>();
        var conflicts=new List<Issue>();
        var trial=c;
        foreach(var (id,seat) in c.Board.Seats)
        {
            if(seat.Value==null || !c.Drawing.Symbols.TryGetValue(id,out var s) || !BoardRouter.Compatible(s,seat))continue;
            if(seat.Value==s.Value && seat.Supply==s.Supply && seat.Package?.Pressed==s.Package?.Pressed)continue;
            if(c.Drawing.Locked.Contains(id))
            {
                conflicts.Add(new("LOCKED",id,"Unlock the schematic symbol before copying this value."));
                continue;
            }
            var edit=new Edit(Change.SyncPart,id,Member:"drawing");
            trial=trial.Apply(edit);
            steps.Add(new("Update",id,Setting(s),Setting(trial.Drawing.Symbols[id]),[edit]));
        }
        var check=Continuity.Inspect(trial);
        var physical=check.Contacts.Where(p=>!p.Pin.Contains('/')).ToArray();
        bool sameParts=report.HasDrawing && trial.Drawing.Symbols.Where(p=>BoardRouter.DeviceSymbol(p.Value)).All(p=>
            trial.Board.Seats.TryGetValue(p.Key,out var seat) && BoardRouter.Compatible(p.Value,seat)) &&
            physical.All(p=>p.Intended!=null) && !trial.Drawing.Symbols.Values.Any(s=>s.Shape is Shape.Missing or Shape.Block);
        if(sameParts && check.EquivalentNets==null && check.Differences.Any(i=>i.Code is "OPEN" or "SHORT" or "SWAPPED_PINS"))
        {
            if(TryRewire(trial,physical,out var routes))
            {
                steps.Add(new("Reconnect","Wiring",string.Join(", ",routes.Where(e=>e.Kind==Change.Erase).Select(e=>e.Target)),
                    string.Join(", ",routes.Where(e=>e.Link!=null).Select(e=>e.Link!.A+" → "+e.Link.B)),routes));
                trial=routes.Aggregate(trial,(state,e)=>state.Apply(e));
                check=Continuity.Inspect(trial);
            }
            else sameParts=false;
        }
        if(sameParts)
        {
            var net=Network.Resolve(trial);
            foreach(var (channel,pin) in new[]{("A",trial.Drawing.ChannelA),("B",trial.Drawing.ChannelB),("C",trial.Drawing.ChannelC),("Ref",trial.Drawing.Reference)})
            {
                var contact=check.Contacts.FirstOrDefault(p=>p.Pin=="clip/"+channel);
                if(contact==null && pin==null)continue;
                if(contact!=null && pin!=null && !check.Differences.Any(i=>i.Code=="PROBE_MISMATCH" && i.Target==channel))continue;
                string? at=null;
                if(contact!=null)
                {
                    string? matched=check.EquivalentNets?.GetValueOrDefault(contact.Actual);
                    at=check.Contacts.FirstOrDefault(p=>!p.Pin.Contains('/') &&
                        (matched==null?p.Actual==contact.Actual:net.Nets[p.Pin]==matched))?.Pin;
                    if(at==null){sameParts=false;break;}
                }
                var e=new Edit(Change.Probe,channel,Member:at);
                trial=trial.Apply(e);
                steps.Add(new("Probe",channel,pin??"Unbound",at??"Unbound",[e]));
            }
        }
        if(sameParts && steps.Sum(s=>s.Edits.Length)<=128)return new([..steps],[..conflicts],Drawing:trial.Drawing);
        // Structural edits that cannot retain intent go through the B6
        // replacement preview. Never silently replace an existing drawing.
        try
        {
            var draft=BoardDrawing.Preview(c);
            if(draft.Edit==null)return new([],[new("LOCKED","drawing","Review locked symbols and wires before regenerating.")]);
            return new([new(draft.Edit.Member=="create"?"Create":"Replace","Schematic",
                $"{c.Drawing.Symbols.Count} symbols, {c.Drawing.Links.Count} wires",
                $"{draft.Sheet.Symbols.Count} symbols, {draft.Sheet.Links.Count} wires. Review layout before applying.",[draft.Edit])],
                [],Drawing:draft.Sheet);
        }
        catch(DomainError e){return new([],[new(e.Code,"drawing",e.Message)]);}
    }

    // A moved pin on a branched net can usually transfer its single wire
    // without disturbing junctions, labels or the positions of any symbols.
    // Reject ambiguous splits and require a complete fresh pin comparison.
    private static bool TryRewire(Circuit c,ContactBinding[] pins,out Edit[] routes)
    {
        routes=[];
        var moves=new List<Edit>();
        var page=c.Drawing;
        var nets=Network.Resolve(c);
        var anchors=new Dictionary<string,string>();
        foreach(var group in pins.GroupBy(p=>p.Intended!))
        {
            var votes=group.GroupBy(p=>p.Actual).OrderByDescending(g=>g.Count()).ToArray();
            if(votes.Length>1 && votes[0].Count()==votes[1].Count())return false;
            if(!anchors.TryAdd(votes[0].Key,group.Key))return false;
        }
        try
        {
            foreach(var pin in pins)
            {
                if(!anchors.TryGetValue(pin.Actual,out var target))return false;
                if(pin.Intended==target)continue;
                var adjacent=page.Links.Where(p=>p.Value.A==pin.Pin || p.Value.B==pin.Pin).ToArray();
                if(adjacent.Length!=1 || page.Locked.Contains(pin.Pin.Split('.')[0]))return false;
                var (id,wire)=adjacent[0];
                var anchor=nets.Nets.Where(p=>p.Value==target && page.Symbols[p.Key.Split('.')[0]].Shape==Shape.Dot)
                    .Select(p=>p.Key).FirstOrDefault()??pins.First(p=>p.Actual==pin.Actual && p.Intended==target).Pin;
                var remove=new Edit(Change.Erase,id);
                var add=new Edit(Change.Route,id,Link:new(pin.Pin,anchor,wire.VerticalFirst));
                page=page.Apply(remove,c.Library).Apply(add,c.Library);
                moves.Add(remove);moves.Add(add);
            }
        }
        catch(DomainError){return false;}
        if(moves.Count==0 || moves.Count>128)return false;
        var trial=c with {Drawing=page};
        if(Network.Resolve(trial).Issues.Any(i=>i.Code=="DANGLING") ||
           Continuity.Inspect(trial).Differences.Any(i=>i.Code is "OPEN" or "SHORT" or "SWAPPED_PINS"))return false;
        routes=[..moves];
        return true;
    }
}
