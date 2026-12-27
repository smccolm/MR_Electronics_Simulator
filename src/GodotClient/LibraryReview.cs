using System;
using System.Linq;
using Workshop.Catalogue;

namespace Workshop;

public partial class PanelView
{
    private void DrawDifference(Difference change)
    {
        Text(971,305,"MATCHED CONDITIONS",14,Muted,true);
        void Column(float x,string key,Behavior value,string tone)
        {
            LabelText(x,345,192,key,20,tone);
            LabelText(x,379,192,value.Test,15,Muted);
            if(value.Truth!=null)LabelText(x,421,194,value.Truth,18,Ink);
            if(value.FinalV==null)return;
            Text(x,430,$"{value.FinalV:0.###} V",27,Ink);
            Text(x,455,"Steady output",14,Muted);
            Text(x,495,$"{value.At5Ms:0.###} V",22,tone);
            Text(x,519,"At 5 ms",14,Muted);
            Text(x,559,value.T63Ms!=null?$"{value.T63Ms:0.###} ms":"—",22,tone);
            Text(x,584,"Time to 63%",14,Muted);
        }
        Column(971,change.Before,change.Left,Muted);Column(1198,change.After,change.Right,Teal);
        Line(1176,329,1176,586);
        Line(971,603,1390,603);
        LabelText(971,633,416,"Changed    /    "+string.Join(", ",change.Changed),16,Ink);
        LabelText(971,661,416,change.PortsMatch?"Port names match":"Different port names",15,change.PortsMatch?Teal:Amber);
    }

    private void DrawReview()
    {
        bool fork=draftMode=="fork",exchange=draftMode is "spice" or "kicad" or "circuit-json";
        Text(26,127,fork?"Fork a pinned circuit":exchange?"Review an import":"Save a reusable "+draftMode,26);
        if(exchange)
        {
            Button(760,99,166,"Divider example","draft/spice");
            Button(938,99,185,"Unsupported parts","gaps");
            Button(1135,99,281,"Paste SPICE, PCB or Circuit JSON","paste",true);
        }
        Box(24,158,790,633,Face,10,Rule);
        Box(834,158,582,633,Face,10,Rule);
        Text(49,196,"01   /   "+draftMode.ToUpperInvariant(),14,Teal,true);
        Text(49,237,"Library ID",16,Ink);
        LibraryField(49,252,340,"id",draftId,"Unique name");
        if(fork)
        {
            Text(415,237,"Member",16,Ink);Text(567,237,"New value",16,Ink);
            LibraryField(415,252,139,"member",draftMember,"R1");
            LibraryField(567,252,220,"value",draftValue,"Source units");
        }
        else
        {
            Text(412,237,"Source or citation",16,Ink);
            LibraryField(412,252,375,"source",draftSource,"Optional for local use");
        }
        Box(49,319,738,390,"0a171f",7,Rule);
        if(exchange)
        {
            var lines=draftText.Replace("\r","").Split('\n',16);
            for(int i=0;i<Math.Min(14,lines.Length);i++)
            {
                Text(68,350+25*i,(i+1).ToString("D2"),14,Muted,true);
                string line=lines[i].Trim();
                bool unknown=line.Length>0 && !".RC*".Contains(char.ToUpperInvariant(line[0]));
                LabelText(106,350+i*25,655,line,17,line.StartsWith('.') || unknown?Amber:line.StartsWith('*')?Muted:Ink);
            }
            if(lines.Length>14)Text(105,694,"…  excerpt only",14,Muted);
        }
        else if(draftMode=="drawing")
        {
            Text(76,370,"PASSIVE CIRCUIT",16,Teal,true);
            Text(76,417,"Use labels to name the ports of a flat R/C drawing.",17,Ink);
            Text(76,456,"A grounded step defines IN. Probe B defines OUT.",17,Ink);
            Text(76,495,"The reference node becomes GND. Explicit labels take priority.",17,Ink);
            Text(76,562,"Only resistors, capacitors and connections enter the block.",16,Muted);
            Text(76,598,"The source, probes and layout stay in this project.",16,Muted);
        }
        else if(fork && entry!=null)
        {
            Text(78,366,"PARENT   /   "+entry.Key,16,Muted,true);
            var parts=entry.Model.Devices!;
            for(int i=0;i<Math.Min(parts.Length,8);i++)
            {
                var p=parts[i];
                LabelText(78,420+i*32,670,$"{p.Id}     {p.A} — {p.B}     {p.Value:0.###} {p.Unit}"+
                    (p.Id==draftMember?"     →     "+draftValue+" "+p.Unit:""),17,p.Id==draftMember?Teal:Ink);
            }
        }
        else
        {
            Text(76,370,draftMode=="experiment"?"CURRENT INSTRUMENTS":"CURRENT BREADBOARD",16,Teal,true);
            if(draftMode=="experiment")
            {
                Text(76,424,$"{config.Target}    /    {config.Rate} Hz    /    {config.Count} samples",20);
                Text(76,466,"Includes source, probes, meter, trigger and acquisition settings.",16,Muted);
                Text(76,498,"Captured traces remain in the project.",16,Muted);
            }
            else
            {
                Text(76,424,$"{Built.Seats.Count} placements    /    {Built.Clips.Count} probes",20);
                LabelText(76,466,670,string.Join("   ·   ",Built.Seats.Keys),16,Muted);
                Text(76,502,"Reuse on an empty board with matching schematic references.",16,Muted);
            }
        }
        Text(50,753,exchange?"Text only   /   No includes, commands or network access":"A new version leaves the project unchanged.",15,Muted);
        Text(861,196,"02   /   MAPPING & RIGHTS",14,Teal,true);
        if(review!=null)
        {
            var m=review.Manifest;
            LabelText(861,245,514,m.Key,23,Ink);
            var marks=Preview.Draw(m);
            DrawSketch(856,274,marks,CardTone(m.Kind));
            Text(1137,308,m.Kind.ToUpperInvariant(),14,Teal,true);
            Text(1137,341,review.Report.Entry.References.Length+" references",16);
            Text(1137,371,review.Report.Candidates.Length+" duplicate candidates",16,Muted);
            Line(861,410,1389,410);
            Text(861,444,m.SourceHash!=null?"SOURCE   /   SHA-256":"MODEL   /   SHA-256",13,Muted,true);
            Text(861,474,(m.SourceHash??m.ModelHash)[..36]+"…",16,Ink,true);
            Text(861,519,"LOCAL ONLY",14,Amber,true);
            var gaps=m.Gaps??[];
            var credit=m.Warnings().Except(gaps).ToArray();
            LabelText(861,550,514,$"Electrical omissions   {gaps.Length}    ·    Devices retained   {m.Model.Devices?.Length??0}",16,gaps.Length==0?Teal:Amber);
            LabelText(861,578,514,FitTip(string.Join("   ",gaps),511,15),15,Amber);
            Text(861,619,$"Credit and usage   {credit.Length}",16,Ink);
            LabelText(861,645,514,FitTip(string.Join("   ",credit),510,14),14,Muted);
            Button(861,673,255,"All issues and source","importDetails");
            Button(1125,673,244,"Edit attribution…","editCredit");
            LabelText(861,757,520,exchange?"Compare before saving. Original text stays outside the library.":"Local use only.",15,Muted);
        }
        else Text(860,275,"Review your changes before saving.",17,Muted);
        LabelText(25,848,825,shelfNote==""?"Local entries are available to other projects in the same folder.":shelfNote,16,
            shelfNote==""?Muted:Amber);
        Button(874,816,129,"Cancel","cancelDraft",false,true,45);
        Button(1015,816,169,"Review changes","review",false,true,45);
        Button(1196,816,220,review?.Manifest.Gaps?.Length>0?"Save partial draft":"Save locally","keep",true,review!=null,45);
    }
}
