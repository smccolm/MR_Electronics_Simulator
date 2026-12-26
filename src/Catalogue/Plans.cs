using Workshop.Core;
using Workshop.Ngspice;
using Workshop.Projects;

namespace Workshop.Catalogue;

public record Behavior(string Test,double? FinalV=null,double? At5Ms=null,double? T63Ms=null,string? Truth=null);
public record Difference(string Before,string After,string[] Changed,bool PortsMatch,Behavior Left,Behavior Right);
public record ProposalData(Edit[] Edits,Difference? Comparison=null);

public static class Plans
{
    public static Behavior Measure(Manifest item)
    {
        var m=item.Model;
        if(m.Truth!=null)return new("Truth table",Truth:m.Truth);
        if(item.Gaps is {Length:>0} || m.Devices==null || m.Ports is not {Length:3} ||
           !new[]{"IN","OUT","GND"}.All(m.Ports.Contains))return new("No common test fixture");
        if(item.Info.MinV>5 || item.Info.MaxV<5)return new("5 V outside declared range");
        try
        {
            // Same flattened block and grounded step solver as the drawing.
            var c=Circuit.LabA().Apply(item.Install() with {Dependencies=null});
            Edit[] fixture=[
                new(Change.Draw,"X1",Symbol:new(Shape.Block,default,Name:item.Key)),
                new(Change.Draw,"V1",Symbol:new(Shape.Step,new(-12,2),1,Value:5,Unit:"V")),
                new(Change.Draw,"G1",Symbol:new(Shape.Ground,new(-12,8))),
                new(Change.Draw,"Y",Symbol:new(Shape.Label,new(-5,8),Name:"OUT")),
                new(Change.Route,"W1",Link:new("X1.IN","V1.1")),
                new(Change.Route,"W2",Link:new("X1.GND","G1.1")),
                new(Change.Route,"W3",Link:new("V1.2","G1.1")),
                new(Change.Route,"W4",Link:new("X1.OUT","Y.1")),
                new(Change.Probe,"A",Member:"X1.IN"),new(Change.Probe,"B",Member:"X1.OUT"),
                new(Change.Probe,"Ref",Member:"G1.1")];
            foreach(var edit in fixture)c=c.Apply(edit);
            var run=Analysis.RunAsync(Guid.Empty,0,c).GetAwaiter().GetResult();
            return new("5 V step",run.Raw.DcB,run.Raw.At(5),run.T63Ms);
        }
        catch(DomainError e){return new(e.Code);}
    }

    public static Difference Compare(Manifest left,Manifest right)
    {
        var a=left.Model;var b=right.Model;
        string[] Signature(Model m)=>m.Ports?.Order(StringComparer.Ordinal).ToArray()??
            (m.Logic==null?[]:[..m.Logic.Inputs.Select(p=>"in/"+p),..m.Logic.Outputs.Select(p=>"out/"+p)]);
        var edits=new List<string>();
        foreach(var id in (a.Devices??[]).Concat(b.Devices??[]).Select(d=>d.Id).Distinct())
        {
            var old=a.Devices?.FirstOrDefault(d=>d.Id==id);var next=b.Devices?.FirstOrDefault(d=>d.Id==id);
            if(old!=next)edits.Add(id);
        }
        if(left.ModelHash!=right.ModelHash && edits.Count==0)edits.Add("model");
        if(Wire.Encode(left.Info.Packages)!=Wire.Encode(right.Info.Packages))edits.Add("packages");
        return new(left.Key,right.Key,[..edits],left.Kind==right.Kind && Signature(a).SequenceEqual(Signature(b)),
            Measure(left),Measure(right));
    }

    public static string NextRef(Sheet sheet)
    {
        int n=1;
        while(sheet.Symbols.ContainsKey("X"+n) || sheet.Links.ContainsKey("X"+n))n++;
        return "X"+n;
    }

    public static ProposalData Propose(Shelf shelf,Circuit circuit,Manifest item,string? target=null,Grid? at=null,bool upgrade=false)
    {
        var steps=new List<Edit>();
        Difference? diff=null;
        void Add(Edit edit){circuit=circuit.Apply(edit);steps.Add(edit);}
        if(item.Gaps is {Length:>0})throw new DomainError("UNSUPPORTED_MODEL");
        if(item.Model.Layout!=null && !upgrade)
        {
            if(circuit.Board.Seats.Count!=0 || circuit.Board.Clips.Count!=0)throw new DomainError("BOARD_NOT_EMPTY");
            foreach(var edit in item.Model.Layout)
            {
                if(edit.Kind==Change.Fit && Placement.Model(circuit.Drawing,edit.Target)!=edit.Member)
                    throw new DomainError("LAYOUT_MODEL_MISMATCH",edit.Target);
                Add(edit);
            }
        }
        else if(item.Model.Logic!=null && !upgrade)
        {
            Add(new(Change.Logic,"workspace",Logic:LogicDesign.Demo(circuit,item.Model.Logic.Name)));
        }
        else
        {
            var visited=new HashSet<string>();
            void Install(Manifest m)
            {
                if(!visited.Add(m.Key))return;
                if(visited.Count>120)throw new DomainError("DEPENDENCY_LIMIT");
                if(m.Kind!="circuit" || m.Gaps is {Length:>0})throw new DomainError("UNSUPPORTED_MODEL",m.Key);
                foreach(var link in m.Info.Dependencies??[])Install(shelf.Get(link));
                if(circuit.Library.TryGetValue(m.Key,out var found))
                {
                    if(Wire.Encode(found)!=Wire.Encode(Passive.Definition(m.Install())))throw new DomainError("PIN_CONFLICT",m.Key);
                }
                else Add(m.Install());
            }
            Install(item);
            var sheet=circuit.Drawing;
            if(upgrade)
            {
                var current=sheet.Symbols.GetValueOrDefault(Circuit.Key(target));
                if(current?.Shape!=Shape.Block)throw new DomainError("BLOCK_REQUIRED");
                var before=shelf.Get(current.Name!);
                Install(before);
                diff=Compare(before,item);
                Add(new(Change.Repin,target!,Definition:item.Key,Source:before.Key));
            }
            else
            {
                var position=at??new Grid(-10+10*(sheet.Symbols.Count%3),-6+10*(sheet.Symbols.Count/3));
                Add(new(Change.Draw,target??NextRef(sheet),Symbol:new(Shape.Block,position,Name:item.Key)));
            }
        }
        return new([..steps],diff);
    }
}
