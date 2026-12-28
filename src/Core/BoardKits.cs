using System.Collections.Immutable;

namespace Workshop.Core;

public static class BoardKits
{
    // These versioned recipes use the same mounting, clearance and sheet
    // generator as hand-built circuits. Keep released recipes immutable.
    public static readonly ImmutableSortedDictionary<string,Module> Library=BoardSet.Map<Module>()
        .Add("Divider@1",Kit("Divider","Two 1 kΩ resistors",false))
        .Add("LowPass@1",Kit("LowPass","1 kΩ and 10 µF low-pass",true))
        .Add("Step5V@1",Kit("Step5V","5 V step source",false,true));

    private static Module Kit(string id,string title,bool filter,bool source=false)
    {
        var c=Circuit.LabA();
        var ports=BoardSet.Map<string>();
        if(source)
        {
            c=c.Record(new(Change.AddPart,"V1",5,"V",Member:"step",First:"P1",Second:"N1"));
            ports=ports.Add("VIN","P2").Add("GND","N2");
        }
        else
        {
            c=c.Record(new(Change.AddPart,"R1",1000,"ohm",Member:"resistor",First:"A3",Second:"A8"));
            c=c.Record(filter?new(Change.AddPart,"C1",10,"uF",Member:"capacitor",First:"C8",Second:"C13"):
                new(Change.AddPart,"R2",1000,"ohm",Member:"resistor",First:"C8",Second:"C13"));
            ports=ports.Add("IN","B3").Add("OUT","B8").Add("GND","B13");
        }
        c=c.Record(new(Change.Generate,"sheet",Member:"create",Version:1));
        return new("MR Lab / "+title,BoardSet.Map<BoardUnit>().Add(id,new(new(ports),c)),BoardSet.Map<Cable>(),false);
    }

    public static Circuit Demo(Circuit c)
    {
        if(c.Boards!=null || c.Board!=Placement.Empty || c.Drawing!=Sheet.Empty || c.ExerciseCopy!=null ||
           c.Layout!=new PcbLayout() || c.Digital!=null || c.Firmware!=null || c.Computer!=null ||
           c.Library.Count!=0 || c.Instances.Count!=0 || c.LogicLibrary.Count!=0 || c.Locks.Count!=0)
            throw new DomainError("NEED_BLANK_PROJECT","Create a new project for the two-stage example.");
        // Retain the original board and any legacy content. Capture the stage
        // once and place two independent copies from that pinned definition.
        void Do(AssemblyStep s)=>c=BoardSet.Apply(c,s);
        Do(new("place","Seed",Module:"Divider@1"));
        Do(new("select","Seed"));
        Do(new("save","Stage",Source:"MR Lab / Divider@1"));
        Do(new("select","Main"));Do(new("remove","Seed"));
        c=c.Record(new(Change.AddPart,"V1",5,"V",Member:"step",First:"P1",Second:"N1"));
        c=c.Record(new(Change.Generate,"sheet",Member:"create",Version:1));
        Do(new("port","VIN","P2"));Do(new("port","GND","N2"));
        Do(new("place","A",Module:"Stage@1"));Do(new("place","B",Module:"Stage@1"));
        Do(new("connect","K1","Main/VIN","A/IN",Color:"ff796c"));
        Do(new("connect","K2","Main/GND","A/GND",Color:"6398ce"));
        Do(new("connect","K3","A/OUT","B/IN",Color:"ffbc58"));
        Do(new("connect","K4","A/GND","B/GND",Color:"6398ce"));
        Do(new("tap","A","A/OUT"));Do(new("tap","B","B/IN"));Do(new("tap","Ref","Main/GND"));
        return c;
    }
}
