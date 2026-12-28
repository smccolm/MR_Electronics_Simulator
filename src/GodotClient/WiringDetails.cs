using System.Collections.Generic;
using System.Linq;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    internal string ExplainIssue(Issue issue)
    {
        var lines=new List<string> {issue.Target+"   /   "+issue.Code,issue.Advice};
        var group=Report.Contacts.Where(p=>issue.Code=="OPEN"?p.Intended==issue.Target:
            issue.Code=="SHORT"?p.Actual==issue.Target:p.Pin==issue.Target || p.Pin.StartsWith(issue.Target+".")).ToArray();
        string Strip(string socket)=>BoardMap.Get(socket).Strip;
        if(issue.Code=="OPEN")lines.Add("The drawing joins these pins. The board leaves them on separate electrical nets.");
        if(issue.Code=="SHORT")lines.Add("The board connects pins that the drawing keeps separate.");
        foreach(var p in group)
            lines.Add($"{p.Pin} at {p.Socket} · strip {Strip(p.Socket)} · measured net {p.Actual} · drawing {p.Intended??"—"}");
        if(issue.Code!="OPEN")return string.Join("\n",lines);

        // Test one endpoint at a time against the full wiring checker. No project edit,
        // no assumed canonical socket, and no unbounded layout search on the UI thread.
        var strips=group.Select(p=>Strip(p.Socket)).Distinct().ToArray();
        int checks=0;
        var moves=new List<string>();
        foreach(var (id,seat) in Built.Seats)
        {
            if(checks>=64)break;
            if(seat.Model!="jumper" || Built.Locked.Contains(id))continue;
            foreach(bool first in new[]{true,false})
            {
                string from=first?seat.First:seat.Second,keep=first?seat.Second:seat.First;
                var net=Report.Contacts.FirstOrDefault(q=>q.Socket==keep)?.Actual;
                if(!group.Any(p=>p.Actual==net))continue;
                foreach(string strip in strips)
                {
                    if(Strip(from)==strip || Strip(keep)==strip)continue;
                    var free=Built.Layout.Points.Where(h=>h.Strip==strip && Built.Occupant(h.Id)==null)
                        .OrderByDescending(h=>h.Id[0]==from[0]).Select(h=>h.Id).ToArray();
                    if(free.Length==0)continue;
                    if(++checks>64)break;
                    try
                    {
                        var moved=first?seat with {First=free[0]}:seat with {Second=free[0]};
                        var test=Design with {Board=Built.Insert(id,moved)};
                        if(!Continuity.Inspect(test).Matches)continue;
                        moves.Add($"{id} · keep {keep}. Move {from} ({Strip(from)}) to {free[0]} ({strip}).");
                    }
                    catch(DomainError){ /* Occupied or physically incompatible. */ }
                }
            }
        }
        lines.Add(moves.Count==0?"No single verified wire move found. Review the intended wiring and preview repair.":
            "\nVerified single moves · choose one\n"+string.Join("\n",moves));
        return string.Join("\n",lines);
    }
}
