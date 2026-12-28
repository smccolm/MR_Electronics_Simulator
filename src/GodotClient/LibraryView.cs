using Godot;
using System;
using System.Linq;
using Workshop.Catalogue;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private static string CardTone(string kind)=>kind switch
    {
        "logic"=>"a0baff","layout"=>"ffbf79","experiment"=>"cfabff","board"=>"aada85",_=>Teal
    };

    private void DrawSketch(float x,float y,Mark[] marks,string tone)
    {
        for(int a=0;a<18;a++)
        for(int b=0;b<8;b++)Dot(x+8+a*14,y+6+b*14,1,"233a45");
        foreach(var mark in marks)
        {
            string color=mark.Ink switch{"wire"=>tone,"part"=>Amber,"text"=>Ink,"value"=>Muted,_=>tone};
            float left=x+mark.X,top=y+mark.Y;
            if(mark.Caption!=null)LabelText(left,top,Math.Min(256-mark.X,mark.Ink=="text"?50:240),mark.Caption,12,color);
            else if(mark.Ink=="node")Dot(left,top,3.2f,color);
            else Line(left,top,x+mark.X2,y+mark.Y2,color,2);
        }
    }

    private void LibraryField(float x,float y,float w,string name,string value,string hint)
    {
        bool here=fieldName==name;
        Box(x,y,w,42,"0b1921",7,here?Teal:"365262");
        LabelText(x+14,y+27,w-26,(value==""&&!here?hint:value)+(here?"│":""),16,
            here && replaceField?Teal:value==""?Muted:Ink);
        Zone(x,y,w,42,"edit/"+name);
    }

    private void DrawLibrary()
    {
        Box(0,0,1440,900,"0b151e");Box(0,0,1440,76,"11212b");Line(0,76,1440,76);
        Box(24,16,44,44,"153e3d",9,"397971");
        for(int i=0;i<3;i++)
        {
            int y=26+i*7;
            Line(33,y+5,46,y,Teal,2);Line(46,y,59,y+5,Teal,2);
            Line(33,y+5,46,y+10,Teal,2);Line(46,y+10,59,y+5,Teal,2);
        }
        Text(83,46,"Blueprint library",24);
        Line(319,22,319,54,"37515c");
        LabelText(342,45,253,Desk.Title,17,Muted);
        if(draftMode=="" && Desk.Persistent && Board.IsWorkbench)
            Button(601,21,168,"Module library","modules");
        Text(790,44,"REV  "+State.Revision.ToString("D3"),14,Teal,true);
        if(draftMode!="")
        {
            Button(1230,21,185,"Back to library","cancelDraft");
            DrawReview();return;
        }
        Button(910,21,78,"Undo","undo",false,Desk.CanUndo);Button(998,21,78,"Redo","redo",false,Desk.CanRedo);
        Button(1089,21,131,"Schematic","sheet");
        Button(1230,21,185,"Return    F10","exit",true);
        LibraryField(24,98,548,"query",searchText,"Search by name, part, package or tag    /");
        Button(581,102,68,"Clear","clear");Button(658,102,113,"Rebuild","reindex");
        Button(780,99,143,"Import  +","draft/spice",true,true,40);
        string[] kinds=["","circuit","logic","layout","experiment","board","reference"];
        string[] labels=["All","Circuits","Logic","Layouts","Experiments","Boards","References"];
        int[] widths=[55,92,77,95,126,85,112];int xx=24;
        for(int i=0;i<kinds.Length;i++)
        {
            Button(xx,157,widths[i],labels[i],"category/"+kinds[i],category==kinds[i]);xx+=widths[i]+8;
        }
        Button(784,157,38,"‹","previous",false,libraryOffset>0);
        Center(824,180,57,(libraryOffset/6+1).ToString("D2"),16,Ink);
        Button(885,157,38,"›","next",false,hasMore);
        for(int i=0;i<cards.Length;i++)
        {
            var card=cards[i];int x=24+304*(i%3),y=213+236*(i/3);
            string tone=CardTone(card.Kind);
            bool active=entry?.Key==card.Key;
            bool hover=new Rect2(x,y,290,222).HasPoint(OwnerLab.Mouse);
            Box(x,y,290,222,active?"18353a":hover?"1f3341":"14242f",10,active?Teal:hover?"58717a":"2e4653");
            Zone(x,y,290,222,"card/"+card.Key);
            Dot(x+19,y+20,4,tone);
            Text(x+30,y+25,card.Kind.ToUpperInvariant(),12,tone,true);
            LabelText(x+192,y+25,84,"v"+card.Key.Split('@')[1],13,Muted);
            if(active){Dot(x+269,y+20,7,Teal);Dot(x+269,y+20,3,Dark);}
            Box(x+10,y+37,270,118,"0b1821",6);
            DrawSketch(x+17,y+40,sketches[i],tone);
            LabelText(x+16,y+182,256,card.Title,19,Ink);
            LabelText(x+16,y+205,259,card.Function+"   ·   "+string.Join("  /  ",card.Tags.Take(2)),13,Muted);
        }
        if(cards.Length==0)
        {
            Box(24,213,898,458,Face,10,Rule);
            Center(24,403,898,"No matching blueprints",24,Ink);
            Center(24,439,898,"Try tag:rc   ·   pkg:PDIP-14   ·   truth:0110   ·   v:3.3",16,Muted);
            Button(387,472,170,"Reset filters","clear",true);
        }
        LabelText(26,701,890,"Try    part:R1    ·    tag:rc    ·    fn:filter    ·    pkg:SOIC-14    ·    truth:0110    ·    v:1-5",14,Muted);
        Box(24,722,898,151,"12212b",9,Rule);
        Text(45,752,"ON THE SHEET",14,Teal,true);
        Button(408,735,159,"Save drawing","draft/drawing",false,Page.Symbols.Count>0);
        Button(579,735,147,"Save layout","draft/layout",false,Built.Seats.Count>0);
        Button(736,735,167,"Save experiment","draft/experiment");
        var pinned=Page.Symbols.Where(s=>s.Value.Shape==Shape.Block).ToArray();
        if(pinned.Length==0)Text(45,800,"Place a circuit to pin its version here. Select a pin to review an upgrade.",16,Ink);
        pinStart=Math.Clamp(pinStart,0,Math.Max(0,(pinned.Length-1)/4*4));
        if(pinned.Length>4)
        {
            Button(207,735,48,"‹","pinsPrev",false,pinStart>0);
            Center(262,757,72,$"{pinStart/4+1} / {(pinned.Length+3)/4}",15,Muted);
            Button(342,735,48,"›","pinsNext",false,pinStart+4<pinned.Length);
        }
        int k=0;
        foreach(var pair in pinned.Skip(pinStart).Take(4))
        {
            var name=pair.Key+"   "+pair.Value.Name;
            Button(45+k++*217,783,208,name.Length<=21?name:name[..19]+"…","pins/"+pair.Key,upgradeTarget==pair.Key);
        }
        LabelText(45,850,846,shelfNote!=""?shelfNote:pinned.Length>4?"Select a placed block to inspect its version or review an upgrade.":
            "Stored beside your projects   /   Library changes never rewrite placed blocks",14,shelfNote!=""?Amber:Muted);
        Box(945,98,471,775,"14242f",10,"324958");
        if(entry!=null && info!=null)DrawInfo(entry,info);
        else Center(945,482,471,"Select a blueprint",18,Muted);
    }

    private void DrawInfo(Manifest m,InspectionReport report)
    {
        var c=report.Entry;string tone=CardTone(c.Kind);
        Text(971,132,"INSPECT   /   "+c.Kind.ToUpperInvariant(),14,tone,true);
        LabelText(971,171,418,c.Title,26,Ink);
        LabelText(971,197,418,c.Key+"   ·   "+m.Format+"   ·   "+c.Origin,15,Muted);
        Button(971,219,132,"Overview","detail/Overview",detail=="Overview");
        Button(1112,219,129,"Compare","detail/Compare",detail=="Compare",delta!=null);
        Button(1250,219,140,"Review","detail/Review",detail=="Review");
        Line(970,271,1391,271);
        if(detail=="Compare" && delta!=null)DrawDifference(delta);
        else if(detail=="Review")
        {
            var source=m.Info.Credit;
            Text(971,305,"SOURCE RECORD",14,Muted,true);
            LabelText(971,337,416,source?.Source??"No source recorded",16,Ink);
            LabelText(971,365,416,(source?.Author??"Author unknown")+"   ·   "+(source?.Revision??"No revision"),15,Ink);
            LabelText(971,393,416,(source?.Licence??"Licence unknown")+"   /   "+(source?.Reuse??"local"),15,Amber);
            Text(971,440,"MODEL   /   SHA-256",14,Muted,true);
            Text(971,468,c.Digest[..32],15,Ink,true);Text(971,490,c.Digest[32..],15,Ink,true);
            Text(971,534,"REVIEW FINDINGS    "+report.Warnings.Length,14,Muted,true);
            for(int i=0;i<Math.Min(report.Warnings.Length,5);i++)
                LabelText(971,564+i*24,417,report.Warnings[i],15,Amber);
        }
        else
        {
            var model=m.Model;
            Text(971,303,"INTERFACE",14,Muted,true);
            string pins=model.Logic!=null?string.Join("   ",model.Logic.Inputs)+"    →    "+string.Join("   ",model.Logic.Outputs):
                model.Ports!=null?string.Join("      ",model.Ports):model.Experiment!=null?
                model.Experiment.Target+"   ·   "+model.Experiment.Rate+" Hz":m.Kind=="layout"?"Bench sockets   /   A, B, C, Ref":"Inspection only";
            LabelText(971,336,417,pins,20,Ink);
            LabelText(971,363,417,c.MinV!=null?$"Declared  {c.MinV}–{c.MaxV} V   /   "+string.Join("  ·  ",c.Packages):
                c.Key=="Xor@1"?string.Join("   ",Pcb.Packages.Select(p=>p.Name)):
                string.Join("   ",c.Packages.Length>0?c.Packages:c.Components),15,Muted);
            Line(971,384,1391,384);
            Text(971,415,"CONTENTS",14,Muted,true);
            string[] lines=model.Devices?.Select(p=>$"{p.Id}    {p.Model}    {p.Value:0.###} {p.Unit}    {p.A} – {p.B}").ToArray()
                ?? model.Logic?.Cells.Select(g=>g.Id+"    "+g.Type+"    "+string.Join("  ",g.Pins)).ToArray()
                ?? model.Layout?.Select(b=>b.Target+"     "+b.First+"    "+b.Second).ToArray()
                ?? model.Board?.Pads.Select(p=>p.Pin+"    "+p.Net).ToArray()??[m.Info.Function];
            for(int i=0;i<Math.Min(4,lines.Length);i++)LabelText(971,445+i*25,418,lines[i],16,Ink);
            LabelText(971,561,414,measured?.FinalV is {} final?$"5 V step    /    {final:0.###} V steady    ·    {measured.T63Ms:0.##} ms to 63%":
                c.Truth!=null?"Truth   /   "+c.Truth:c.References.Length+" references",16,tone);
            Text(971,600,"RELATED   /   "+report.Candidates.Length+" DUPLICATE CANDIDATES",13,Muted,true);
            var links=c.Links.Concat(report.UsedBy.Select(v=>v.Key)).Concat(report.Versions.Select(v=>v.Key))
                .Concat(report.Candidates.Select(v=>v.Key)).Where(key=>key!=c.Key).Distinct().Take(3).ToArray();
            for(int i=0;i<links.Length;i++)
                Button(971+i*141,621,133,links[i].Length<=14?links[i]:links[i][..12]+"…","card/"+links[i]);
            if(links.Length==0)Text(971,645,"No linked designs",15,Muted);
        }
        Box(969,685,424,72,report.Shareable?"153e38":"312c25",7);
        string rights=report.Shareable?Teal:Amber;
        Text(984,711,report.Shareable?"REVIEW COMPLETE":"LOCAL ONLY",14,rights,true);
        LabelText(984,738,394,m.Format=="workshop"?"Built-in lesson   ·   No redistribution licence":
            report.Warnings.FirstOrDefault()?.Replace("_"," ")??"All dependencies reviewed",14,Ink);
        bool canUse=m.Gaps is not {Length:>0} && c.Kind is "circuit" or "layout" or "experiment" or "logic";
        string action=c.Kind switch{"logic"=>"Open logic","experiment"=>"Run experiment","layout"=>"Fit to drawing",_=>"Place "+Plans.NextRef(Page)+" on schematic"};
        Button(970,782,255,upgradeTarget!=""?"Upgrade   "+upgradeTarget:action,upgradeTarget!=""?"upgrade":"use",true,canUse,46);
        Button(1236,782,157,"Fork design","draft/fork",false,canUse && c.Kind=="circuit",46);
        LabelText(972,853,420,c.Kind=="layout"?"Use a matching drawing with an empty board.":
            "Project edits support undo. Sharing is a separate step.",13,Muted);
    }
}
