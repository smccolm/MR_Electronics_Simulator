using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private string? pendingModel;
    private decimal pendingValue;
    private bool repeatingWire;
    private readonly HashSet<string> paintSelection=new(StringComparer.Ordinal);
    private static readonly (string Name,string Hex)[] Insulation=[
        ("Red","e84836"),("Black","191f28"),("Orange",Seat.Orange),("Yellow","ffda38"),
        ("Green","37ae56"),("Blue","297ada"),("Purple","9556d8"),("White","f1f3f0"),
        ("Brown","92522b"),("Grey","85939f")];

    private static string ColorName(string hex)=>
        Insulation.FirstOrDefault(p=>p.Hex==hex).Name??"#"+hex.ToUpperInvariant();

    private Symbol? LocalPart=>pendingModel=="supply"?null:pendingModel==null?Item?.Part():new Seat("","",pendingModel,pendingValue).Part();

    private void BeginPart(string model)
    {
        var (prefix,value)=model switch
        {
            "resistor"=>("R",1000m),"capacitor"=>("C",10m),"step"=>("V",5m),"supply"=>("PS",draftSupply.Volts),
            _=>throw new DomainError("NO_PACKAGE")
        };
        int number=1;
        while(Built.Seats.ContainsKey(prefix+number) || Page.Symbols.ContainsKey(prefix+number) ||
            Page.Links.ContainsKey(prefix+number))number++;
        SelectItem(prefix+number);
        pendingModel=model;pendingValue=value;
    }

    private bool FreeBuildAction(string command)
    {
        if(PowerAction(command) || PartsCommand(command))return true;
        if(command.StartsWith("add/")){BeginPart(command[4..]);return true;}
        if(command.StartsWith("color/")){Dock.WireColor=command[6..];return true;}
        if(command.StartsWith("check/"))
        {
            var id=command[6..];
            if(placing)CancelTool();
            if(!paintSelection.Add(id))paintSelection.Remove(id);
            return true;
        }
        switch(command)
        {
            case "wireCustom":
                BeginField("Wire color  ·  #RRGGBB","#"+Dock.WireColor.ToUpperInvariant());return true;
            case "wireEdit":
                if(Item?.Model=="jumper")
                {
                    Dock.Hidden=false;Dock.Tab="Jumpers";Dock.WireColor=Item.Color??Seat.Orange;
                    paintSelection.Clear();paintSelection.Add(benchId!);OwnerLab.ResizeWorkspace();
                }
                return true;
            case "clearWires":paintSelection.Clear();return true;
            case "paint":
                var ids=PaintTargets();
                if(ids.Length>0 && Send(new Edit(Change.Recolor,"board",Selection:ids,Color:Dock.WireColor)))
                {
                    Feedback(true,$"{ColorName(Dock.WireColor)}    ·    {ids.Length} updated");
                    paintSelection.Clear();
                }
                return true;
            case "boardValue":
                if(LocalPart is { } part)
                    BeginField("Value for "+benchId+"  ·  "+part.Unit,part.Value.ToString(CultureInfo.InvariantCulture));
                return true;
            default:return false;
        }
    }

    private string[] PaintTargets()=>paintSelection.Order(StringComparer.Ordinal).ToArray();

    private bool AcceptBuildField(string id)
    {
        if(AcceptPowerField(id))return true;
        if(id.StartsWith("Find parts"))
        {
            CancelTool();partFilter=buffer.Trim();activeEntry=null;
            selectedPart=PartCatalogue.Search(partFilter).FirstOrDefault()??selectedPart;
            partTurns=0;
            return true;
        }
        if(id.StartsWith("Wire color"))
        {
            try{Dock.WireColor=Seat.WireColor(buffer.Trim());activeEntry=null;message="";}
            catch(DomainError e){message=e.Message;}
            return true;
        }
        if(!id.StartsWith("Value for ") || LocalPart is not { } part)return false;
        try
        {
            if(!decimal.TryParse(buffer,NumberStyles.Float,CultureInfo.InvariantCulture,out var value))
                throw new DomainError("INVALID_RATING");
            (part with {Value=value}).Validate(Design.Library);
            if(pendingModel!=null){pendingValue=value;activeEntry=null;message="";}
            else if(Send(new Edit(Change.BoardRate,benchId!,value,part.Unit)))activeEntry=null;
        }
        catch(DomainError)
        {
            message=part.Shape switch
            {
                Shape.Resistor=>"Enter 1 to 10,000,000 ohms.",
                Shape.Step=>"Enter 0.01 to 100 volts.",
                _=>"Enter 0.001 to 10,000 µF."
            };
        }
        return true;
    }

    private void DrawWirePalette(float w)
    {
        // Two named rows also keep black and dark custom insulation visible.
        float span=w/5;
        for(int i=0;i<Insulation.Length;i++)
        {
            var (name,hex)=Insulation[i];
            float x=(i%5)*span,y=134+(i/5)*31;
            var rect=new Rect2(groupOffset+new Vector2(x,y),new Vector2(span-3,28));
            bool chosen=hex==Dock.WireColor;
            RegisterAction(rect,"color/"+hex,name+" wire",chosen);
            Box(x,y,span-3,28,chosen?"18463f":rect.HasPoint(OwnerLab.Mouse)?"254550":Face,5,chosen?Teal:Rule);
            Dot(x+14,y+14,9,Ink);Dot(x+14,y+14,8,hex);
            if(chosen)
            {
                string stroke=new Color(hex).Luminance>.35f?Dark:Ink;
                Line(x+9,y+14,x+13,y+18,stroke,2);Line(x+13,y+18,x+19,y+10,stroke,2);
            }
            Center(x+24,y+19,span-29,name,13,chosen?Teal:Ink);
        }
        Dot(9,216,10,Ink);Dot(9,216,8,Dock.WireColor);
        Text(26,221,ColorName(Dock.WireColor),15,Ink);
        Button(w-282,198,107,"Custom…","wireCustom");
        Button(w-165,198,165,"+  Add jumper   W","jumper",repeatingWire);
        var targets=PaintTargets();
        LabelText(0,266,w-247,targets.Length>0?$"{targets.Length} selected":"Select wires below",14,Muted);
        Button(w-241,244,70,"Clear","clearWires",false,paintSelection.Count>0);
        Button(w-163,244,163,targets.Length==1?"Recolor 1 wire":$"Recolor {targets.Length} wires","paint",false,targets.Length>0);
    }
}
