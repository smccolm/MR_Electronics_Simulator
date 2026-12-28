using System;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private ColorRect? connections;
    private LineEdit? address;
    private ItemList? socketList;
    private Label? socketHint;
    private Godot.Button? useSocket;
    private TextEdit? connectionText;
    private string? returnControl;

    private string ReadingText()
    {
        if(running!=null)return "Measuring.";
        if(trace==null)return "No measurement yet.";
        return ScopeState+". "+(PreviousResult?CurrentPins+". Run again for current readings. Previous capture. ":"")+
            "DC "+string.Join(" ",Network.Channels.Select(ch=>trace.Raw.Dc(ch) is double v?
                $"{ch} at {trace.Label(ch)} is {v:0.000} V.":$"{ch} has no signal."))+" Reference "+trace.Reference+".";
    }

    private string PlacementPrompt()
    {
        if(Drawing)return "";
        if(clip!=null)return "Place probe "+clip+".";
        if(mounting is {Rigid:false})return mounting.Name+(firstHole==null?" · Choose pin 1":" · "+firstHole+" → choose pin 2");
        if(mounting!=null)return mounting.Name+" · "+PinExample();
        if(placing)
        {
            bool polar=(pendingModel??Item?.Model??Placement.Model(Page,benchId!)) is "step" or "supply" or "capacitor";
            if(firstHole==null)return polar?$"{benchId} · Click positive (+) first, then negative (−).":
                $"{benchId} · Click lead 1, then lead 2 on another strip.";
            return $"{benchId} · {firstHole} set. Click "+(polar?"negative (−)":"lead 2")+" on another strip.";
        }
        return "Choose a part or probe, then Ctrl+L for socket entry.";
    }

    private void OpenConnections()
    {
        if(connections!=null)return;
        var focus=GetViewport().GuiGetFocusOwner();
        returnControl=accessButtons.FirstOrDefault(p=>p.Value==focus).Key??"menu/View";
        connections=new ColorRect {Position=Workspace.TopLeft,Size=Workspace.Size,Color=new Color("031019ce"),
            MouseFilter=MouseFilterEnum.Stop};
        AddChild(connections);
        var box=new PanelContainer {Position=Workspace.Size/2-new Vector2(385,318),Size=new Vector2(770,636)};
        var style=new StyleBoxFlat{BgColor=new Color(Face),BorderColor=new Color("578e8c")};
        style.SetCornerRadiusAll(12);style.SetBorderWidthAll(1);
        foreach(var side in new[]{Side.Left,Side.Top,Side.Right,Side.Bottom})style.SetContentMargin(side,24);
        box.AddThemeStyleboxOverride("panel",style);
        connections.AddChild(box);
        var body=new VBoxContainer();
        body.AddThemeConstantOverride("separation",12);
        box.AddChild(body);
        var heading=new Label {Text=Drawing?"Schematic nets and readings":"Breadboard sockets and readings"};
        heading.AddThemeFontSizeOverride("font_size",23);body.AddChild(heading);
        if(!Drawing)
        {
            socketHint=new Label {AccessibilityLive=AccessibilityServer.AccessibilityLiveMode.Polite,
                AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new Vector2(0,54)};
            body.AddChild(socketHint);
            var row=new HBoxContainer();body.AddChild(row);
            address=new LineEdit {PlaceholderText=StationBoard?"Socket and section, for example B10-3":"Socket address, for example B10",AccessibilityName="Socket address",
                MaxLength=5,SizeFlagsHorizontal=SizeFlags.ExpandFill,CustomMinimumSize=new Vector2(0,40)};
            address.TextSubmitted+=UseAddress;
            row.AddChild(address);
            useSocket=new Godot.Button {CustomMinimumSize=new Vector2(195,40)};
            useSocket.Pressed+=()=>UseAddress(address.Text);row.AddChild(useSocket);
            socketList=new ItemList {AccessibilityName="Sockets by row, strip and occupant",CustomMinimumSize=new Vector2(0,163)};
            socketList.ItemSelected+=i=>address.Text=Built.Layout.Points[(int)i].Id;
            socketList.ItemActivated+=i=>UseAddress(Built.Layout.Points[(int)i].Id);
            body.AddChild(socketList);
        }
        connectionText=new TextEdit {Editable=false,AccessibilityName=Drawing?"Nets, pins and readings":"Installed parts and readings",
            WrapMode=TextEdit.LineWrappingMode.Boundary,SizeFlagsVertical=SizeFlags.ExpandFill};
        body.AddChild(connectionText);
        var done=new Godot.Button {Text="Return to "+(Drawing?"schematic":"breadboard")+"    Esc",CustomMinimumSize=new Vector2(0,40)};
        done.Pressed+=CloseConnections;body.AddChild(done);
        RefreshConnections();
        if(address!=null)address.GrabFocus();else connectionText.GrabFocus();
        QueueRedraw();
    }

    private string DescribeSocket(Hole h)
    {
        var probes=Built.Clips.Where(p=>p.Value==h.Id).Select(p=>p.Key);
        return h.Id+"   ·   strip "+h.Strip+"   ·   "+(Built.Occupant(h.Id)??"empty")+
            string.Concat(probes.Select(name=>"   ·   probe "+name));
    }

    private void RefreshConnections(string notice="")
    {
        if(connections==null)return;
        if(socketList!=null)
        {
            int index=0;
            foreach(var h in Built.Layout.Points)
            {
                string entry=DescribeSocket(h);
                if(index>=socketList.ItemCount)socketList.AddItem(entry);
                else if(socketList.GetItemText(index)!=entry)socketList.SetItemText(index,entry);
                index++;
            }
            while(socketList.ItemCount>index)socketList.RemoveItem(index);
            useSocket!.Text=placing || clip!=null?"Use socket":"Inspect socket";
            socketHint!.Text=PlacementPrompt()+"  "+notice;
        }
        var lines=Drawing ? Net.Nets.GroupBy(n=>n.Value).Select(g=>"Net "+g.Key+"   ·   "+string.Join(", ",g.Select(n=>n.Key))) :
            Built.Seats.Select(s=>s.Key+"   "+s.Value.Model+"   "+string.Join(", ",s.Value.Sockets()));
        var rows=lines.DefaultIfEmpty(Drawing?"No schematic connections.":"No parts installed.");
        var issue=CircuitUnderTest.Issues.FirstOrDefault();
        connectionText!.Text=ReadingText()+"\n"+(issue==null?"":issue.Target+"   "+issue.Advice+"\n")+"\n"+string.Join("\n",rows);
    }

    private void UseAddress(string value)
    {
        var id=value.Trim().ToUpperInvariant();
        var hole=Built.Layout.Points.FirstOrDefault(h=>h.Id==id);
        if(hole==null)
        {
            socketHint!.Text=StationBoard?"Use A1-1 to J63-4, P1-1 to N50-7 or VA, VB, VC, GND and their -L lugs.":"Unknown socket. Use A to J or rail P, N, Q or S, followed by 1 to 30.";
        }
        else
        {
            socketList!.Select(Built.Layout.Points.IndexOf(hole));
            socketList.EnsureCurrentIsVisible();
            if(placing || clip!=null){PickManual(id);RefreshConnections(message);}
            else RefreshConnections(DescribeSocket(hole));
        }
        address!.GrabFocus();address.SelectAll();
    }

    private void CloseConnections()
    {
        if(connections==null)return;
        connections.Hide();connections.QueueFree();connections=null;
        socketList=null;address=null;socketHint=null;useSocket=null;connectionText=null;
        focusAfterDraw=returnControl;QueueRedraw();
    }
}
