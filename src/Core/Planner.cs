namespace Workshop.Core;

public sealed record Proposal(bool Complete,Edit[] Edits,Issue[] Constraints,int Attempts,Placement? Preview);

// Small, deterministic search. It tries a single jumper correction first,
// then the lesson footprint, then a strip assignment with bounded backtracking.
public static class Planner
{
    public const int Budget=4096;

    // The blueprint is a reference from the drawing alone. Its optional
    // build steps may fill gaps, never reroute a lead or replace a clip.
    public static Proposal Blueprint(Circuit c)
    {
        var plan=Propose(c with {Board=Placement.Empty});
        if(!plan.Complete || c.Board.Seats.Count==0 && c.Board.Clips.Count==0)return plan;
        if(Continuity.Inspect(c).Matches)return plan with {Edits=[]};

        var additions=plan.Edits.Where(e=>e.Kind==Change.Clip
            ? !c.Board.Clips.ContainsKey(e.Target) : !c.Board.Seats.ContainsKey(e.Target)).ToArray();
        Proposal ReferenceOnly(string target)=>plan with {
            Complete=false,Edits=[],Constraints=[new("PLAN_CONFLICT",target,
                "The blueprint is for reference. Choose Propose repair to check the current wiring.")]};
        var trial=c;
        foreach(var edit in additions)
        {
            try {trial=Placement.Apply(trial,edit);}
            catch(DomainError){return ReferenceOnly(edit.Target);}
        }
        return Continuity.Inspect(trial).Matches ? plan with {Edits=additions} : ReferenceOnly("board");
    }

    public static Proposal Propose(Circuit c)
    {
        var n=Network.Resolve(c);
        var current=c.Board;
        int attempts=0;
        Proposal Reject(string code,string id,string hint)=>new(false,[],[new(code,id,hint)],attempts,null);
        Proposal Finish(Placement target)
        {
            // Preserve insulation even when a multi-part repair must temporarily
            // unseat a wire to make room for the other moves.
            foreach(var (id,wire) in target.Seats)
                if(wire.Model=="jumper" && current.Seats.GetValueOrDefault(id)?.Color is string color)
                    target=target with {Seats=target.Seats.SetItem(id,wire with {Color=color})};
            var changes=new List<Edit>();
            foreach(var (id,old) in current.Seats)
                if(!target.Seats.ContainsKey(id))changes.Add(new(Change.Unseat,id));
            var changed=target.Seats.Where(p=>current.Seats.GetValueOrDefault(p.Key)!=p.Value).ToArray();
            // Free moved seats before reseating to avoid order-dependent collisions.
            foreach(var (id,seat) in changed)
                if(current.Seats.TryGetValue(id,out var previous) && (changed.Length>1 || previous.Model!=seat.Model))changes.Add(new(Change.Unseat,id));
            foreach(var (id,p) in changed)
                changes.Add(new(p.Model=="jumper"?Change.Jumper:Change.Fit,id,First:p.First,Second:p.Second,Color:p.Color));
            foreach(var (id,p) in target.Clips)
                if(current.Clips.GetValueOrDefault(id)!=p)changes.Add(new(Change.Clip,id,First:p));
            return new(true,[..changes],[],attempts,target);
        }
        if(c.Drawing.Symbols.Count==0)return Reject("EMPTY","sheet","Draw a circuit or load Lab A.");
        if(c.Drawing.Symbols.Values.Any(s=>s.Supply!=null || s.Package!=null))
            return Reject("FIXED_PACKAGE","sheet","Automatic placement of supplies and catalogue parts is unavailable.");
        if(current.Seats.Any(p=>p.Value.Value!=null))
            return Reject("BOARD_ONLY","board","Repair would replace board-only parts. Keep them or remove them manually.");
        if(n.Issues.Length>0)return new(false,[],n.Issues,0,null);
        if(n.Devices.Any(d=>d.Id.Contains('/')))return Reject("NO_PACKAGE","block","Use individual two-terminal symbols.");
        if(n.Devices.Length>10 || current.Seats.Count>32)
            return Reject("PLAN_LIMIT","board","Automatic placement supports ten devices and 32 occupied pairs.");
        bool Matches(Placement p)=>Continuity.Inspect(c with {Board=p},n).Matches;
        if(Matches(current))return Finish(current);
        var source=n.Devices.Single(d=>d.Model=="step");
        foreach(var (id,seat) in current.Seats)
        {
            if(seat.Model!="jumper" || current.Locked.Contains(id))continue;
            foreach(bool first in new[]{true,false})
            {
                var from=BoardMap.Get(first?seat.First:seat.Second);
                foreach(var hole in BoardMap.Holes.OrderBy(from.Distance).Take(48))
                {
                    attempts++;
                    if(hole.Strip==from.Strip || current.Occupant(hole.Id)!=null)continue;
                    var moved=current.Insert(id,first ? seat with {First=hole.Id}:seat with {Second=hole.Id});
                    if(Matches(moved))return Finish(moved);
                }
            }
        }

        foreach(var id in current.Locked)
        {
            var seat=current.Seats[id];
            if(seat.Model!="jumper" && seat.Model!=Placement.Model(c.Drawing,id))
                return Reject("LOCK_CONFLICT",id,"Unlock the obsolete package before planning.");
        }
        var anchored=current with {Seats=current.Seats.RemoveRange(current.Seats.Keys.Where(k=>!current.Locked.Contains(k)))};
        if(n.Devices.Length==4 && n.Devices.Count(x=>x.Model=="resistor")==2 &&
            n.Devices.Count(x=>x.Model=="capacitor")==1)
        {
            var cap=n.Devices.Single(d=>d.Model=="capacitor");
            var high=n.Devices.FirstOrDefault(d=>d.Model=="resistor" && d.A==source.A && d.B==cap.A);
            var low=n.Devices.FirstOrDefault(d=>d.Model=="resistor" && d.A==cap.A && d.B==source.B);
            if(high!=null && low!=null && cap.B==source.B && n.A==source.A && n.B==cap.A && n.Reference==source.B)
            {
                attempts++;
                try
                {
                    var next=anchored;
                    void Add(string id,Seat suggested)
                    {
                        if(next.Locked.Contains(id))return;
                        var old=current.Seats.GetValueOrDefault(id);
                        if(old!=null && old.Model==suggested.Model &&
                            BoardMap.Get(old.First).Strip==BoardMap.Get(suggested.First).Strip &&
                            BoardMap.Get(old.Second).Strip==BoardMap.Get(suggested.Second).Strip)suggested=old;
                        next=next.Insert(id,suggested);
                    }
                    Add(source.Id,new("P1","N1","step"));
                    Add(high.Id,new("P5","A10","resistor"));
                    Add(cap.Id,new("C10","N8","capacitor"));
                    Add(low.Id,new("D12","N15","resistor"));
                    if(Placement.Model(c.Drawing,"J1")==null)Add("J1",new("B10","C12","jumper"));
                    next=next with {Clips=next.Clips.SetItem("A","P3").SetItem("B","D10").SetItem("Ref","N2")};
                    if(Matches(next))return Finish(next);
                }
                catch(DomainError){ /* Try a different strip assignment below. */ }
            }
        }

        var devices=n.Devices.OrderBy(d=>d.Model=="step"?0:1).ThenBy(d=>d.Id,StringComparer.Ordinal).ToArray();
        string conflict="";
        // Try retaining the learner's partial assembly before relaxing unlocked positions.
        foreach(var retain in new[]{true,false})
        {
            var start=retain?current:anchored;
            if(start.Seats.Any(p=>p.Value.Model!="jumper" && Placement.Model(c.Drawing,p.Key)!=p.Value.Model))continue;
            var groups=BoardMap.Holes.Select(h=>h.Strip).Distinct().ToDictionary(s=>s,s=>s);
            foreach(var wire in start.Seats.Values.Where(v=>v.Model=="jumper"))
            {
                string a=groups[BoardMap.Get(wire.First).Strip],b=groups[BoardMap.Get(wire.Second).Strip];
                foreach(var k in groups.Keys.Where(k=>groups[k]==b).ToArray())groups[k]=a;
            }
            string Group(Hole h)=>groups[h.Strip];
            var required=new Dictionary<string,string>();
            bool Bind(string net,string socket)
            {
                string g=Group(BoardMap.Get(socket));
                if(required.TryGetValue(net,out var old))return g==old;
                if(required.ContainsValue(g))return false;
                required[net]=g;return true;
            }
            bool consistent=true;
            foreach(var d in devices)
                if(start.Seats.TryGetValue(d.Id,out var seat) && (!Bind(d.A,seat.First) || !Bind(d.B,seat.Second)))
                {conflict=d.Id;consistent=false;break;}
            if(!consistent)continue;
            var inner=new[]{"AE10","AE6","AE14","AE3","AE12","FJ9","FJ14","FJ5","AE18","FJ18","AE22","FJ22"};
            foreach(string net in devices.SelectMany(d=>new[]{d.A,d.B}).Distinct())
            {
                if(required.ContainsKey(net))continue;
                var order=net==source.A ? inner.Prepend("PL") : net==source.B ? inner.Prepend("NL") : inner;
                string? free=order.Select(s=>groups[s]).FirstOrDefault(g=>!required.ContainsValue(g));
                if(free==null){consistent=false;break;}
                required[net]=free;
            }
            if(!consistent)continue;
            var slots=required.ToDictionary(p=>p.Key,p=>BoardMap.Holes.Where(h=>Group(h)==p.Value).ToArray());
            var todo=devices.Where(d=>!start.Seats.ContainsKey(d.Id)).ToArray();
            int limit=retain ? Math.Max(attempts,Budget/2):Budget;
            Placement? Search(Placement board,int i)
            {
                if(i==todo.Length)
                {
                    var clips=board.Clips;
                    foreach(var (name,net) in new[]{("A",n.A!),("B",n.B!),("Ref",n.Reference!)})
                    {
                        if(clips.TryGetValue(name,out var socket) && Group(BoardMap.Get(socket))==required[net])continue;
                        var free=slots[net].FirstOrDefault(h=>board.Occupant(h.Id)==null)??slots[net][0];
                        clips=clips.SetItem(name,free.Id);
                    }
                    var complete=board with {Clips=clips};
                    return Matches(complete)?complete:null;
                }
                var d=todo[i];
                foreach(var a in slots[d.A])
                foreach(var b in slots[d.B].OrderBy(a.Distance))
                {
                    if(attempts>=limit)return null;
                    attempts++;
                    Placement next;
                    try {next=board.Insert(d.Id,new(a.Id,b.Id,d.Model));}
                    catch(DomainError){continue;}
                    var solution=Search(next,i+1);
                    if(solution!=null)return solution;
                }
                return null;
            }
            var found=Search(start,0);
            if(found!=null)return Finish(found);
        }
        if(conflict!="" && current.Locked.Count>0)
            return Reject("LOCK_CONFLICT",conflict,"Locked strips disagree. Bridge matching nets or move a conflicting part.");
        return Reject("NO_FIT","board","No fit in the search budget. Check locks, bridge split strips or place more parts manually.");
    }
}
