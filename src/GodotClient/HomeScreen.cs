using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Workshop.Core;
using Workshop.Projects;

namespace Workshop;

internal sealed partial class HomeScreen : Control
{
    private enum Page { Recent, Examples, Exercises, Settings }
    private readonly Lab lab;
    private readonly HomeProfile profile;
    private Page page;
    private int offset;
    private string note;
    private Control content=null!;
    private LineEdit? field;
    private Label? feedback;
    private string? example;
    private bool lesson;
    private BreadboardType breadboard;
    private bool linkRails;

    private readonly Dictionary<string,Button> actions=new();
    private const string Ink="edf5f6",Soft="a1b9c1",Teal="65ebd1",Line="28414b",Base="0b161d";
    private static readonly Color Accent=new(Teal);
    private static Font Font=>ThemeDB.FallbackFont;

    internal HomeScreen(Lab owner,HomeProfile settings,string error)
    {
        lab=owner;profile=settings;note=error;
    }

    public override void _Ready()
    {
        Resized+=Layout;
        Layout();
    }

    internal static string Explain(Exception e)=>e switch
    {
        DomainError {Code:"BUSY"}=>"This project is already open. Close its other window and try again.",
        DomainError {Code:"ALREADY_EXISTS"}=>"That name is taken. Choose a different project name.",
        DomainError {Code:"INVALID_PROJECT_NAME"}=>"Enter a project name without a path or reserved characters.",
        DomainError {Code:"NOT_FOUND"} or FileNotFoundException or DirectoryNotFoundException=>
            "File missing. Use Open Project to locate it, or remove it from Recent Projects.",
        UnauthorizedAccessException=>"No access to this folder. Check the file permissions.",
        _=>"Could not open this project. The original file is unchanged. "+e.Message
    };

    private void ShowError(Exception e)
    {
        note=Explain(e);
        if(feedback!=null)feedback.Text=note;
    }

    private void Open(string path)
    {
        if(HomeProfile.IsExample(path)){NameProject(path);return;}
        Inspector next;
        try
        {
            if(!File.Exists(path))throw new FileNotFoundException();
            next=new Inspector(path,false);
        }
        catch(Exception e)
        {
            if(File.Exists(path+".bak") && e is not DomainError {Code:"BUSY"})
                lab.RecoverFromHome(path,e);
            else ShowError(e);
            return;
        }
        lab.FromHome(next);
    }

    private void Browse()=>lab.BrowseProject(Open);

    private void Go(Page to)
    {
        page=to;offset=0;note="";field=null;example=null;lesson=false;
        Layout();
    }

    private void NameProject(string? source=null,bool startLesson=false)
    {
        note="";example=source;lesson=startLesson;
        breadboard=BreadboardType.Compact;linkRails=false;
        field=new LineEdit();
        Layout();
    }

    private void Create()
    {
        if(field==null || !Visible)return;
        Inspector? next=null;
        try
        {
            string name=ProjectFile.ProjectName(field.Text);
            next=example==null?Inspector.CreateProject(profile.Folder,name,breadboard,linkRails):
                new Inspector(ProjectFile.OpenCopy(example,profile.Folder,name),false);
            if(lesson)
            {
                next.Send(Operation.Apply,Exercise.LoadedRc());
                if(next.Status!=null)throw new DomainError(next.Status);
            }
        }
        catch(Exception e){next?.Dispose();ShowError(e);field.GrabFocus();return;}
        lab.FromHome(next);
    }

    public override void _Input(InputEvent e)
    {
        if(!Visible)return;
        if(e is InputEventKey {Pressed:true,Echo:false} key)
        {
            if(key.CtrlPressed && key.Keycode==Key.N)NameProject();
            else if(key.CtrlPressed && key.Keycode==Key.O)Browse();
            else if(key.Keycode==Key.Escape && field!=null)Go(page);
            else if(key.Keycode==Key.Escape && page!=Page.Recent)Go(Page.Recent);
            else if(key.Keycode==Key.Pageup && actions.TryGetValue("previous",out var prev))prev.EmitSignal(BaseButton.SignalName.Pressed);
            else if(key.Keycode==Key.Pagedown && actions.TryGetValue("next",out var next))next.EmitSignal(BaseButton.SignalName.Pressed);
            else return;
            GetViewport().SetInputAsHandled();
        }
    }

    // Native buttons keep Tab, Enter, pointer and accessibility actions together.
    private Button ActionButton(string id,Rect2 area,string label,Action invoke,string face="",bool selected=false)
    {
        var b=new Button {Position=area.Position,Size=area.Size,AccessibilityName=label,
            MouseDefaultCursorShape=CursorShape.PointingHand,FocusMode=FocusModeEnum.All,ClipContents=true};
        var empty=new StyleBoxEmpty();
        foreach(var state in new[]{"normal","hover","pressed","focus","hover_pressed"})b.AddThemeStyleboxOverride(state,empty);
        b.Draw+=()=>
        {
            bool hover=b.IsHovered() || b.HasFocus();
            var box=new Rect2(Vector2.Zero,b.Size);
            if(face!="")Plate(b,box,hover?(face==Teal?"88f8df":"203943"):face,selected?Teal:hover?"50717b":Line);
            else if(hover || selected)Plate(b,box,selected?"143930":"182c35","");
            if(b.HasFocus())b.DrawRect(box.Grow(-3),new Color(face==Teal?Base:Teal),false,2);
        };
        b.Pressed+=invoke;
        actions.Add(id,b);content.AddChild(b);
        return b;
    }

    private static void Plate(CanvasItem on,Rect2 area,string face,string border="",int radius=9)
    {
        using var box=new StyleBoxFlat {BgColor=new Color(face),BorderColor=new Color(border==""?face:border)};
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border==""?0:1);
        on.DrawStyleBox(box,area);
    }
    private static void Text(CanvasItem on,float x,float y,string value,int size,string color=Ink,float limit=-1)
    {
        if(limit>0 && Font.GetStringSize(value,fontSize:size).X>limit)
        {
            while(value.Length>0 && Font.GetStringSize(value+"…",fontSize:size).X>limit)value=value[..^1];
            value+="…";
        }
        on.DrawString(Font,new(x,y),value,HorizontalAlignment.Left,-1,size,new Color(color));
    }
    private void Caption(float x,float y,string value,int size=18,string color=Ink,float width=-1)
    {
        content.Draw+=()=>Text(content,x,y,value,size,color,width);
    }

    private void Command(string id,float x,float y,float w,string title,Action run,string glyph="",string key="",bool primary=false,bool active=false)
    {
        var b=ActionButton(id,new Rect2(x,y,w,50),title,run,primary?Teal:id is "open" or "cancel" or "previous" or "next"?"142731":"",active);
        b.Draw+=()=>
        {
            var ink=primary?Base:active?Teal:Ink;
            if(glyph!="")Icon(b,glyph,new(27,25),new Color(ink));
            Text(b,glyph==""?18:52,31,title,17,ink);
            if(key!="")Text(b,w-68,30,key,14,primary?"214b48":Soft);
        };
    }

    private static void Icon(Control b,string glyph,Vector2 o,Color color)
    {
        void Stroke(params Vector2[] points)=>b.DrawPolyline(points.Select(p=>o+p).ToArray(),color,1.9f,true);
        switch(glyph)
        {
            case "plus":Stroke(new(-8,0),new(8,0));Stroke(new(0,-8),new(0,8));break;
            case "folder":Stroke(new(-10,7),new(-10,-8),new(-3,-8),new(0,-5),new(9,-5),new(9,-1));
                Stroke(new(-10,7),new(-7,-1),new(11,-1),new(8,7),new(-10,7));break;
            case "recent":b.DrawArc(o,9,-2.7f,2*Mathf.Pi-3.1f,36,color,1.8f,true);
                Stroke(new(-10,-9),new(-10,-3),new(-4,-3));Stroke(new(0,-5),new(0,0),new(4,2));break;
            case "grid":foreach(int x in new[]{-9,2})foreach(int y in new[]{-9,2})b.DrawRect(new(o+new Vector2(x,y),new(7,7)),color,false,1.6f);break;
            case "book":Stroke(new(0,8),new(-5,6),new(-10,6),new(-10,-8),new(-5,-8),new(0,-6),new(5,-8),new(10,-8),new(10,6),new(5,6),new(0,8),new(0,-6));break;
            case "settings":for(int i=-1;i<=1;i++){Stroke(new(-9,i*7),new(9,i*7));b.DrawCircle(o+new Vector2(i==0?4:-4,i*7),3,color);}break;
            case "exit":Stroke(new(0,-8),new(-8,-8),new(-8,8),new(0,8));Stroke(new(-3,0),new(10,0));Stroke(new(5,-5),new(10,0),new(5,5));break;
            case "arrow":Stroke(new(-7,0),new(8,0));Stroke(new(2,-6),new(8,0),new(2,6));break;
        }
    }

    private void BoardChoices(float x,float y,float width)
    {
        bool large=breadboard==BreadboardType.Jameco3220;
        float span=(width-14)*.5f;
        void Card(string key,float left,string title,string detail,bool station)
        {
            bool active=large==station;
            var button=ActionButton(key,new(left,y,span,98),title+", "+detail,()=>
            {
                breadboard=station?BreadboardType.Jameco3220:BreadboardType.Compact;
                if(!station)linkRails=false;
                Layout();actions[key].GrabFocus();
            },active?"153e39":"11242d",active);
            button.ToggleMode=true;button.SetPressedNoSignal(active);
            button.Draw+=()=>
            {
                float start=span>=300?101:14;
                if(start>20)
                {
                    if(station)Plate(button,new(12,15,76,68),"080f13","415059",5);
                    int count=station?4:1;
                    for(int i=0;i<count;i++)
                    {
                        float top=station?21+14*i:28;
                        float h=station?12:42;
                        Plate(button,new(17,top,station?53:66,h),station?"eae3c9":"c1cfcc","",2);
                        for(int j=0;j<10;j++)
                        for(int k=0;k<(station?2:6);k++)
                            button.DrawCircle(new(20+j*(station?4.9f:6.5f),top+(station?4+k*4:6+6*k)),station?.85f:1.45f,new Color("39464a"));
                        button.DrawLine(new(19,top+1),new(station?68:81,top+1),new Color("5284bb"),1.5f);
                        button.DrawLine(new(19,top+h-1),new(station?68:81,top+h-1),new Color("d24c40"),1.5f);
                    }
                    if(station)
                        for(int j=0;j<4;j++)button.DrawCircle(new(79,39+j*11),3,new Color(new[]{"ec4237","f5bc39","2f9bca","64686a"}[j]));
                }
                Text(button,start,41,title,19,active?Teal:Ink,span-start-11);
                Text(button,start,68,detail,15,Soft,span-start-11);
            };
        }
        Card("compact",x,"Compact","420 sockets  ·  30 rows",false);
        Card("jameco",x+span+14,"Jameco ValuePro","3,220 sockets  ·  4 × 63 rows",true);
        if(!large){Caption(x,y+137,"Four independent continuous power rails",16,Soft,width);return;}
        var link=ActionButton("railLinks",new(x,y+108,width,43),"Link the five rail pairs with ten removable jumpers",
            ()=>{linkRails=!linkRails;Layout();actions["railLinks"].GrabFocus();},"11242d",linkRails);
        link.ToggleMode=true;link.SetPressedNoSignal(linkRails);
        link.Draw+=()=>
        {
            Plate(link,new(12,12,19,19),linkRails?Teal:Base,linkRails?Teal:Soft,4);
            if(linkRails)Text(link,15,28,"✓",16,Base);
            Text(link,44,28,"Link the five rail pairs with 10 removable jumpers",16,Ink,width-55);
        };
    }

    private void Layout()
    {
        if(!IsInsideTree() || Size.X<800 || Size.Y<500)return;
        var typed=field?.Text;
        if(content!=null){content.Hide();content.QueueFree();}
        actions.Clear();
        content=new Control {Size=Size,MouseFilter=MouseFilterEnum.Ignore};
        AddChild(content);
        float gutter=Math.Max(0,(Size.X-1720)/2);
        float left=gutter+30,top=Math.Max(0,(Size.Y-960)/2);
        float x=gutter+375,y=top+68,w=Size.X-gutter-x-63;
        content.Draw+=()=>
        {
            content.DrawRect(new Rect2(Vector2.Zero,Size),new Color(Base));
            content.DrawRect(new Rect2(0,0,gutter+314,Size.Y),new Color("101f27"));
            content.DrawLine(new(gutter+314,0),new(gutter+314,Size.Y),new Color(Line));
            var o=new Vector2(left+4,top+54);
            Plate(content,new(o,new(46,46)),"16443e","33766a",12);
            content.DrawPolyline(new[]{o+new Vector2(7,24),o+new Vector2(14,24),o+new Vector2(19,11),
                o+new Vector2(26,35),o+new Vector2(31,24),o+new Vector2(39,24)},Accent,2.6f,true);
            Text(content,left+66,top+74,"MR Electronics",23);
            Text(content,left+67,top+98,"Simulator",18,Soft);
            content.DrawLine(new(left,top+308),new(left+254,top+308),new Color(Line));
        };
        Command("new",left,top+157,254,"New Project",()=>NameProject(),"plus","Ctrl+N",true);
        Command("open",left,top+220,254,"Open Project",Browse,"folder","Ctrl+O");
        bool Is(Page p)=>field==null && page==p;
        Command("recent",left,top+342,254,"Recent Projects",()=>Go(Page.Recent),"recent",active:Is(Page.Recent));
        Command("examples",left,top+401,254,"Examples",()=>Go(Page.Examples),"grid",active:Is(Page.Examples));
        Command("lessons",left,top+460,254,"Guided Exercises",()=>Go(Page.Exercises),"book",active:Is(Page.Exercises));
        Command("settings",left,Size.Y-150,254,"Settings",()=>Go(Page.Settings),"settings",active:Is(Page.Settings));
        Command("exit",left,Size.Y-94,254,"Exit",lab.ExitApplication,"exit");
        void Heading(string h,string detail)
        {
            Caption(x,y+24,h,36);
            Caption(x,y+65,detail,18,Soft,w);
        }
        float row=y+112;
        if(field!=null)
        {
            Heading(example!=null?"Copy Example":lesson?"Start Lab A":"New Project",
                example!=null?"Save an editable copy. The original example stays unchanged.":
                lesson?"Build a loaded RC circuit from a schematic and compare the two scope traces.":
                "Choose a breadboard for your project.");
            Caption(x,row+38,"Project name",18);
            // Reuse the input and its text when the window changes size.
            if(field.GetParent()!=null)field.Reparent(content,false);
            else
            {
                field.PlaceholderText="Enter a project name";
                field.AccessibilityName="Project name";
                field.MaxLength=80;
                field.AddThemeFontSizeOverride("font_size",21);
                var style=new StyleBoxFlat {BgColor=new Color("152932"),BorderColor=Accent,ContentMarginLeft=15,ContentMarginRight=15};
                style.SetBorderWidthAll(1);style.SetCornerRadiusAll(6);
                field.AddThemeStyleboxOverride("normal",style);
                field.Text=example!=null?Path.GetFileNameWithoutExtension(example)+" copy":lesson?"Lab A exercise":typed??"";
                field.TextSubmitted+=_=>Create();
                content.AddChild(field);field.GrabFocus();field.SelectAll();
            }
            field.Position=new(x,row+58);field.Size=new(Math.Min(780,w),60);
            if(example==null && !lesson)
            {
                BoardChoices(x,row+144,Math.Min(780,w));
                row+=190;
            }
            Caption(x,row+159,"Saved in "+profile.Folder,16,Soft,w);
            Command("create",x,row+212,202,example!=null?"Save As":"Create Project",Create,"plus",primary:true);
            Command("cancel",x+216,row+212,103,"Cancel",()=>Go(page));
        }
        else if(page==Page.Settings)
        {
            Heading("Settings","Choose what opens when you start the simulator.");
            var b=ActionButton("startup",new Rect2(x,row,w,102),"Reopen last project on startup",()=>{
                profile.Startup(!profile.Reopen);Layout();actions["startup"].GrabFocus();
            },"11242d");
            b.ToggleMode=true;b.SetPressedNoSignal(profile.Reopen);
            b.Draw+=()=>
            {
                Text(b,26,41,"Reopen last project on startup",21);
                Text(b,26,74,profile.Reopen?"Close Project returns you to Home, including on the next launch.":"The simulator starts on Home.",17,Soft);
                Plate(b,new(w-92,35,60,32),profile.Reopen?Teal:"425962","",16);
                b.DrawCircle(new(w-(profile.Reopen?49:75),51),11,new Color(profile.Reopen?Base:Ink),true,-1,true);
            };
            Caption(x,row+177,"Project folder",21);
            Caption(x,row+215,profile.Folder,17,Soft,w);
        }
        else if(page==Page.Exercises)
        {
            Heading("Guided Exercises","Choose a circuit to explore. Each exercise starts in its own project.");
            Guide(x,row,w,"01","Lab A   ·   Charging a capacitor",
                "Follow the green plan. Fit the parts, then press F5 and compare A with B.",
                "Look for the curved rise as the capacitor charges.",()=>NameProject(startLesson:true));
            string counter=Path.Combine(HomeProfile.Examples,"555-CD4026-counter.mrlab");
            if(File.Exists(counter))Guide(x,row+192,w,"02","Count with a 555 timer",
                "Choose Oscilloscope → Live. Watch each rising edge on A advance the digit.",
                "Predict when B changes and which digits turn off the middle bar on C.",()=>NameProject(counter));
            string blink=Path.Combine(HomeProfile.Examples,"555-DC-blinker.mrlab");
            if(File.Exists(blink))Guide(x,row+384,w,"03","Change the blink rate",
                "Choose Oscilloscope → Live. Watch the LED while the capacitor charges.",
                "Double the capacitance, then run Live again. What happens to the period?",()=>NameProject(blink));
        }
        else
        {
            bool samples=page==Page.Examples;
            string[] list;
            try{list=samples?HomeProfile.Samples():profile.Recent.ToArray();}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException)
            {list=[];note="Could not read the example folder.";}
            int count=list.Length;
            bool fresh=!samples && count==0;
            Heading(samples?"Examples":fresh?"Welcome to the workbench":"Recent Projects",
                samples?"Choose an example to copy into your project folder.":fresh?
                "Create a project, open one from disk, or try a working circuit.":"Open a project to pick up where you left off.");
            if(fresh)
            {
                string demo=Path.Combine(HomeProfile.Examples,"555-CD4026-counter.mrlab");
                if(File.Exists(demo))Card(demo,x,row,w,308,true,true);
                else Guide(x,row,w,"01","Start Lab A","Build a resistor and capacitor circuit.","Use the green plan to place the parts.",()=>NameProject(startLesson:true));
            }
            else if(samples)
            {
                if(count==0)Caption(x,row+55,"Examples are included in the desktop package.",19,Soft);
                float cw=(w-20)/2;
                for(int i=0;i<6 && offset+i<count;i++)
                    Card(list[offset+i],x+(i%2)*(cw+20),row+(i/2)*188,cw,168,true,false);
                Pages(count,6,x,row+578,w);
            }
            else
            {
                if(offset>=count)offset=0;
                Card(list[offset],x,row,w,308,false,true);
                float cw=(w-20)/2;
                for(int i=1;i<3 && offset+i<count;i++)
                    Card(list[offset+i],x+(i-1)*(cw+20),row+389,cw,174,false,false);
                if(count>1)Caption(x,row+363,"More projects",21);
                Pages(count,3,x,row+579,w);
            }
            if(!samples && count<=1)
            {
                Caption(x,row+363,"Explore examples",21);
                float cw=(w-20)/2;
                int i=0;
                foreach(string name in fresh?new[]{"555-DC-blinker","Loaded-RC"}:new[]{"555-CD4026-counter","555-DC-blinker"})
                {
                    var path=Path.Combine(HomeProfile.Examples,name+".mrlab");
                    if(File.Exists(path))Card(path,x+i++*(cw+20),row+389,cw,174,true,false);
                }
                if(i==0)Command("guide",x,row+389,250,"Start Lab A",()=>NameProject(startLesson:true),"book");
            }
        }
        feedback=new Label {Position=new(x,field!=null?row+290:Size.Y-79),Size=new(w,70),
            Text=note==""?profile.Warning:note,AutowrapMode=TextServer.AutowrapMode.WordSmart};
        feedback.AddThemeColorOverride("font_color",new Color("ffbf74"));
        feedback.AddThemeFontSizeOverride("font_size",16);content.AddChild(feedback);
    }

    private void Pages(int count,int step,float x,float y,float w)
    {
        if(count<=step)return;
        Caption(x,y+31,$"{offset+1} – {Math.Min(offset+step,count)} of {count}",17,Soft);
        if(offset>0)Command("previous",x+w-227,y,116,"Previous",()=>{offset-=step;Layout();});
        if(offset+step<count)Command("next",x+w-100,y,100,"Next",()=>{offset+=step;Layout();});
    }

    private void Guide(float x,float y,float w,string n,string title,string first,string second,Action run)
    {
        var b=ActionButton("guide/"+n,new(x,y,w,172),title,run,"12252e");
        b.Draw+=()=>
        {
            Text(b,28,54,n,25,Teal);Text(b,95,54,title,24);
            Text(b,95,95,first,18,Ink,w-175);Text(b,95,130,second,18,Soft,w-175);
            Icon(b,"arrow",new(w-46,86),Accent);
        };
    }

    private static string SampleName(string path)=>Path.GetFileNameWithoutExtension(path) switch
    {
        "555-CD4026-counter"=>"555 + CD4026 counter",
        "555-DC-blinker"=>"555 LED blinker",
        "Loaded-RC"=>"Loaded RC circuit",
        "Open-load"=>"Open load",
        var name=>name
    };

    private void Card(string path,float x,float y,float w,float h,bool sample,bool large)
    {
        string title=sample?SampleName(path):Path.GetFileNameWithoutExtension(path);
        var key=(sample?"sample/":"project/")+path;
        var b=ActionButton(key,new Rect2(x,y,w,h),title,()=>Open(path),"12262f");
        b.TooltipText=path;
        var preview=Preview(path);
        b.Draw+=()=>
        {
            float tw=large?w*.44f:w*.53f;
            float pad=large?38:21;
            float space=tw-pad-9;
            if(large)
            {
                for(float i=tw+6;i<w-16;i+=18)
                    for(float j=17;j<h-12;j+=18)b.DrawCircle(new(i,j),1,new Color("28444d"));
            }
            string name=sample?title:preview.Title??title;
            Text(b,pad,large?52:39,large?(sample?"FEATURED EXAMPLE":offset==0?"LAST OPENED":"PROJECT"):sample?"EXAMPLE":"PROJECT",14,Teal);
            Text(b,pad,large?113:76,name,large?33:18,Ink,space);
            Text(b,pad,large?152:106,preview.Info,large?18:15,Soft,space);
            if(large)
            {
                Text(b,pad,184,sample?"Copy this circuit to try it yourself.":preview.Modified,16,Soft,space);
                Plate(b,new(pad,222,186,48),Teal);
                Text(b,pad+17,252,sample?"Copy Example":"Open Project",17,Base);
                Icon(b,"arrow",new(pad+159,246),new Color(Base));
            }
            else Text(b,pad,143,sample?"Copy  →":"Open  →",16,Teal);
            if(preview.Image!=null)
            {
                float pw=Math.Min(w-tw-12,(h-8)*1.86f);
                b.DrawTextureRect(preview.Image,new Rect2(tw+(w-tw-pw)/2,(h-pw/1.86f)/2,pw,pw/1.86f),false);
            }
            else if(preview.Done)Icon(b,"folder",new(tw+(w-tw)/2,h/2),new Color(Soft));
        };
        if(sample)return;
        var forget=ActionButton("forget/"+path,new Rect2(x+w-41,y+6,34,34),"Remove "+title+" from Recent Projects",
            ()=>{profile.Forget(path);Layout();});
        forget.TooltipText="Remove from Recent Projects. Keep the file.";
        forget.Draw+=()=>Text(forget,10,24,"×",21,Soft);
    }
}
