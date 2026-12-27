using System;
using System.Linq;
using Workshop.Projects;
using Godot;

namespace Workshop;

public partial class PanelView
{
    private void ModuleField(float x,float y,float width,string field,string text,string placeholder)
    {
        if(!moduleEditors.TryGetValue(field,out var edit))
        {
            if(field!="search" && Highlighted is { } card && nameDrafts.TryGetValue(card.Token,out var draft))
            {
                var restored=field=="alias"?draft.Alias:draft.Instance;
                if(restored!=null && restored!=text){text=restored;namesEdited=true;}
            }
            edit=new LineEdit {Text=text,PlaceholderText=placeholder,MaxLength=field=="search"?100:48,
                AccessibilityName=field=="alias"?"Local module name":field=="instance"?"Board name":"Search modules"};
            edit.AddThemeFontSizeOverride("font_size",17);
            edit.FocusEntered+=()=>{moduleField=field;QueueRedraw();};
            edit.FocusExited+=()=>{if(moduleField==field)moduleField="";};
            edit.TextChanged+=_=>{if(field!="search")namesEdited=true;moduleNotice="";QueueRedraw();};
            edit.TextSubmitted+=_=>{moduleField=field;ApplyModuleField();};
            moduleEditors[field]=edit;AddChild(edit);
        }
        edit.Position=groupOffset+new Vector2(x,y);edit.Size=new(width,42);
        Buttons.Add((new Rect2(edit.Position,edit.Size),"modEdit/"+field));
        if(field=="search" && focusSearch){focusSearch=false;edit.GrabFocus();}
    }

    private void DrawModules()
    {
        float h=Workspace.Size.Y,w=Workspace.Size.X;
        const int rail=408;
        DrawAt(Workspace.TopLeft);
        Box(0,0,w,h,Paper);
        Box(0,0,w,66,"10212a");
        Button(17,15,109,"‹ "+ReturnSurface,"modBack");
        Text(149,41,"Module library",23);
        Text(rail+25,40,"Into",16,Muted);
        Text(rail+70,30,FitTip(Desk.Title,(int)w-rail-420,18),18);
        var path=moduleFolder??Desk.ModuleDirectory;
        LabelText(rail+70,52,w-rail-396,FitTip(path,(int)w-rail-398,14),14,Muted);
        if(live is {Held:false})Text(151,60,"Scope paused",14,Amber);
        Button(w-315,15,150,"Change folder…","modFolder");
        Button(w-155,15,136,"Refresh   F5","modRefresh");
        Box(0,66,rail,h-66,"0f1e26");
        Line(rail,66,rail,h);
        ModuleField(18,87,270,"search",moduleQuery,"Name, port, part or value");
        Button(295,87,95,"Search","modSearch",moduleField=="search",height:42);
        int x=18,yFilter=138;
        foreach(var (name,label,width) in new[]{("all","All in this folder",140),("saved","Named modules",135),("here","This project",97),
            ("boards","Boards",76),("groups","Groups",76),("kits","Kits",55)})
        {
            if(name=="boards"){x=18;yFilter+=36;}
            Button(x,yFilter,width,label,"modScope/"+name,moduleScope==name,height:31);
            x+=width+4;
        }
        if(moduleQuery!="")Button(242,174,148,"Clear search","modClear",height:31);
        Text(20,228,moduleTotal>0?$"Result {resultPage*ResultsPerPage+moduleRow+1} of {moduleTotal}":"0 results",15,Muted);
        float row=Math.Min(101,(h-320)/ResultsPerPage);
        for(int n=0;n<moduleHits.Length;n++)
        {
            var card=moduleHits[n];var pin=card.Pin;
            float y=239+n*row;
            bool selected=n==moduleRow;
            var rect=new Rect2(groupOffset+new Vector2(16,y),new Vector2(376,row-8));
            RegisterAction(rect,"modResult/"+n,pin.Title+" "+pin.Key,selected);
            var accent=pin.Kind switch{"kit"=>Amber,"board"=>"93b9fa","assembly" or "group"=>"c9abff",_=>Teal};
            Box(16,y,376,row-8,selected?"163b3c":rect.HasPoint(OwnerLab.Mouse)?"20353e":Face,8,selected?"43ad9b":Rule);
            Text(32,y+26,FitTip(pin.Key,237,18),18,selected?Teal:Ink);
            Center(283,y+25,102,pin.Kind.ToUpperInvariant(),13,accent);
            Text(32,y+49,FitTip(pin.Title+"   ·   "+(pin.Kind=="kit"?"built-in":"r"+pin.Revision),342,15),15,Muted);
            Text(32,y+70,$"{card.Boards} {(card.Boards==1?"board":"boards")}    /    {card.Parts} {(card.Parts==1?"part":"parts")}    /    {card.Ports} {(card.Ports==1?"port":"ports")}",14,Muted);
        }
        Pager(138,h-81,"modPage",resultPage,(moduleTotal+ResultsPerPage-1)/ResultsPerPage);
        Center(0,h-20,rail,moduleSkipped>0?$"{moduleSkipped} unreadable or oversized projects skipped":"Ctrl+F   Search      ↑ ↓   Select      Esc exits field / browser",
            14,moduleSkipped>0?Amber:Muted);
        DrawAt(Workspace.TopLeft+new Vector2(rail,0));w-=rail;
        if(moduleView is not { } view || Highlighted is not { } item)
        {
            Center(0,h*.47f,w,ModuleBusy?"Reading local projects…":moduleNotice!=""?moduleNotice:"No matching circuits",21,Ink);
            if(!ModuleBusy)
            {
                Center(0,h*.47f+41,w,"Try All in this folder or change the search folder.",16,Muted);
                Button(w/2-76,h*.47f+72,152,"Clear filters","modReset");
            }
            return;
        }
        var source=item.Pin;
        Text(30,113,FitTip(source.Key,(int)w-430,26),26);
        LabelText(30,145,w-56,FitTip(source.Title+"   /   r"+source.Revision+"     ·     "+item.Description,(int)w-58,16),16,Muted);
        float stat=w-365;
        foreach(var (label,count) in new[]{("Boards",item.Boards),("Parts",item.Parts),("Ports",item.Ports),("Cables",item.Cables)})
        {
            Center(stat,103,80,count.ToString(),19,Ink);
            Center(stat,124,80,label,13,Muted);stat+=84;
        }
        int index=0;
        foreach(var tab in new[]{"Preview","Parts","Connections"})
        {
            float left=26+index++*138;
            Button(left,170,130,tab,"modTab/"+tab,moduleTab==tab,true,36);
        }
        string pinText=source.Digest[..12];
        Text(w-206,194,"SHA-256",13,Muted,true);Text(w-143,194,pinText,14,Muted,true);
        float top=222,height=h-top-168;
        Box(25,top,w-50,height,"10212a",10,Rule);
        DrawAt(Workspace.TopLeft+new Vector2(rail+25,top));
        switch(moduleTab)
        {
            case "Preview":DrawModuleLayout(view,w-50,height);break;
            case "Parts":DrawModuleParts(view,w-50,height);break;
            default:DrawModuleConnections(view,w-50,height);break;
        }
        DrawAt(Workspace.TopLeft+new Vector2(rail,h-149));
        Line(26,0,w-26,0);
        float field=(w-442)*.5f;
        Text(27,28,"Local module name   ·   v"+view.LocalKey.Split('@').Last(),14,Muted);
        if(view.Installed || item.Local && source.Kind=="kit")
        {
            Box(26,41,field,42,Face,6,Rule);
            Text(39,68,FitTip(view.LocalKey,(int)field-28,16),16,Muted);
        }
        else ModuleField(26,41,field,"alias",view.LocalKey.Split('@')[0],"Module name");
        Text(40+field,28,"Board name",14,Muted);
        ModuleField(40+field,41,field,"instance",view.Instance,"Instance ID");
        bool editing=namesEdited;
        if(editing)Button(w-367,41,340,"Preview names   ↵","modConfirm",true,height:42);
        else
        {
            Button(w-367,41,168,view.Installed?"Available":"Add definition only","modImport",false,!view.Installed && view.ImportBlock==null,42);
            Button(w-190,41,164,$"Place {view.Destinations.Length} "+(view.Destinations.Length==1?"board":"boards"),"modPlace",true,view.PlaceBlock==null,42);
        }
        string info="PCB layers belong to the separate XOR example. The source stays unchanged.";
        if(editing)info="Preview both names before adding or placing. Esc leaves a name field. Closing clears drafts.";
        string notice=moduleNotice!=""?moduleNotice:view.PlaceBlock is { } block?ModuleProblem(block):
            view.Warnings.Length>0?view.Warnings[0].Code+"   ·   "+view.Warnings[0].Advice:"";
        LabelText(27,111,w-50,FitTip(notice==""?info:notice,(int)w-54,15),15,notice==""?Muted:Amber);
        LabelText(27,134,w-50,FitTip(editing?"Names pending preview":$"Definition   {view.LocalKey} · no boards added      /      Place   "+string.Join("    ·    ",view.Destinations),(int)w-54,14),14,Muted);
    }

    private static string PartName(ModulePart part)=>part.Model switch
    {
        "nand"=>"NAND","step"=>"Step source","supply"=>"Supply",_=>char.ToUpperInvariant(part.Model[0])+part.Model[1..]
    };

    private void DrawModuleParts(ModuleView v,float w,float h)
    {
        int rows=(int)((h-76)/46);
        Pager(w-149,17,"modDetail",detailPage,(v.Parts.Length+rows-1)/rows);
        Text(24,40,"Component list",18);
        Text(24,74,"BOARD / PART",13,Muted);Text(244,74,"TYPE",13,Muted);
        Text(374,74,"VALUE OR PACKAGE",13,Muted);Text(663,74,"SOCKETS",13,Muted);
        int i=0;
        foreach(var part in v.Parts.Skip(rows*detailPage).Take(rows))
        {
            float y=85+46*i++;
            Line(20,y,w-20,y);
            if(part.Color!=null)Dot(31,y+23,6,part.Color);
            Text(47,y+28,FitTip(part.Board+"/"+part.Id,185,16),16,Teal);
            Text(244,y+28,PartName(part),15);
            Text(374,y+28,FitTip(string.Join("  ",new[]{part.Rating,part.Number}.Where(t=>!string.IsNullOrEmpty(t))),275,15),15);
            Text(663,y+28,FitTip(part.Sockets.Length==0?"Drawing":string.Join("  ",part.Sockets),(int)w-696,15),15,Muted);
        }
    }

    private void DrawModuleConnections(ModuleView v,float w,float h)
    {
        var contacts=v.Ports.Select(p=>(p.Net,Name:p.Board+"/"+p.Name))
            .Concat(v.Parts.SelectMany(p=>p.Nets.Select((net,n)=>(Net:net,Name:p.Board+"/"+p.Id+"."+(n+1)))));
        var groups=contacts.GroupBy(p=>p.Net).SelectMany(net=>net.Select(p=>p.Name).Chunk(4).Select(chunk=>(net.Key,chunk))).ToArray();
        int rows=(int)((h-74)/59);
        int total=v.Cables.Count+groups.Length;
        Pager(w-149,15,"modDetail",detailPage,(total+rows-1)/rows);
        Text(22,38,"Cables and shared contacts",18);Text(322,38,"Pins with the same net label are connected.",14,Muted);
        for(int i=0;i<rows && detailPage*rows+i<total;i++)
        {
            int index=detailPage*rows+i;
            float y=86+59*i;
            if(index<v.Cables.Count)
            {
                var (id,k)=v.Cables.ElementAt(index);
                Text(24,y+5,FitTip(id,155,15),15,k.Color);
                Center(184,y+5,201,FitTip(k.First,194,15),15,Ink);
                Center(w-231,y+5,211,FitTip(k.Second,204,15),15,Ink);
                Line(399,y,w-250,y,k.Color,3);
                Dot(399,y,5,k.Color);Dot(w-250,y,5,k.Color);
                float x=(w+149)/2;
                Box(x-46,y-15,92,30,Dark,6,Rule);
                Center(x-45,y+5,90,k.Open?"Open":"Closed",14,k.Open?Amber:Teal);
                continue;
            }
            var (net,names)=groups[index-v.Cables.Count];
            Text(24,y+5,FitTip(net,158,15),15,Muted);
            float width=(w-216)/4;
            Line(191,y,191+width*(names.Length-1)+12,y,Teal,2);
            Dot(191,y,4,Teal);
            for(int n=0;n<names.Length;n++)
            {
                float x=204+width*n;
                Box(x,y-17,width-17,34,"16383a",6,"34605e");
                Center(x,y+5,width-17,FitTip(names[n],(int)width-31,15),15,Ink);
            }
        }
        if(total==0)Center(0,h/2,w,"No wired contacts on this board.",16,Muted);
    }
}
