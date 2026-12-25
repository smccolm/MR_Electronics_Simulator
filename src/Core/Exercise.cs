namespace Workshop.Core;

// This example uses only public drawing commands. It is also the reference
// for a separate Godot input test that starts on an empty sheet.
public static class Exercise
{
    public static Edit[] LoadedRc() =>
    [
        new(Change.Draw,"V1",Symbol:new(Shape.Step,new(-14,0),1,Value:5,Unit:"V")),
        new(Change.Draw,"R1",Symbol:new(Shape.Resistor,new(-7,-6),Value:1000,Unit:"ohm")),
        new(Change.Draw,"C1",Symbol:new(Shape.Capacitor,new(0,0),1,Value:10,Unit:"uF")),
        new(Change.Draw,"R2",Symbol:new(Shape.Resistor,new(13,0),1,Value:1000,Unit:"ohm")),
        new(Change.Draw,"G1",Symbol:new(Shape.Ground,new(0,6))),
        new(Change.Draw,"J1",Symbol:new(Shape.Dot,new(0,-6))),
        new(Change.Route,"W1",Link:new("R1.1","V1.1")),
        new(Change.Route,"W2",Link:new("R1.2","J1.1")),
        new(Change.Route,"W3",Link:new("J1.1","C1.1")),
        new(Change.Route,"W4",Link:new("J1.1","R2.1")),
        new(Change.Route,"W5",Link:new("G1.1","R2.2")),
        new(Change.Route,"W6",Link:new("G1.1","C1.2")),
        new(Change.Route,"W7",Link:new("G1.1","V1.2")),
        new(Change.Probe,"A",Member:"V1.1"),new(Change.Probe,"B",Member:"C1.1"),
        new(Change.Probe,"Ref",Member:"G1.1")
    ];
}
