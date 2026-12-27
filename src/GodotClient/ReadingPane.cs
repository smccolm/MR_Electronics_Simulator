using System;
using System.Linq;
using Godot;

namespace Workshop;

public partial class PanelView
{
    // Wide tools use the spare width for a live text view with larger row controls.
    // The PCB viewport and timing plots keep their native coordinate systems.
    private bool Advanced=>!OnWorkspace && !modulesOpen;
    private int readingSize=17;
    private float readingWidth;
    private PanelContainer? reader;
    private TextEdit? readout;
    private ItemList? rows;
    private string[] rowActions=[];
    private bool readingDrag;
    private float readingStart,readingBefore;
    private float Spare=>Math.Max(0,Workspace.Size.X-1440);
    private float ReaderWidth=>readingWidth<0?0:readingWidth>0?readingWidth:Spare>=172?Spare:0;

    internal void ArrangeTools()
    {
        bool active=Advanced && ReaderWidth>0;
        var shift=Workspace.Offset;
        if(active)shift.X=0;
        if(Position!=shift)Position=shift;
        if(active && reader==null)PrepareReader();
        if(reader!=null)reader.Visible=active;
        if(!active)readingDrag=false;
    }

    private static void StyleReadout(TextEdit field)
    {
        field.AddThemeColorOverride("font_readonly_color",new Color(Ink));
        var background=new StyleBoxFlat { BgColor=new Color(Face) };
        background.SetContentMarginAll(8);
        field.AddThemeStyleboxOverride("read_only",background);
    }

    private void PrepareReader()
    {
        if(reader!=null)return;
        reader=new PanelContainer();
        reader.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new Color(Dark) });
        AddChild(reader);
        var column=new VBoxContainer();
        reader.AddChild(column);
        var bar=new HBoxContainer();
        column.AddChild(bar);
        void Add(string name,string help,Action action)
        {
            var button=new Godot.Button {Text=name,TooltipText=help,AccessibilityName=help,
                SizeFlagsHorizontal=SizeFlags.ExpandFill,CustomMinimumSize=new(0,40)};
            bar.AddChild(button);
            button.Pressed+=()=>{action();QueueRedraw();};
        }
        Add("A−","Smaller text",()=>ChangeSize(-2));
        Add("A+","Larger text",()=>ChangeSize(2));
        Add("↔","Expand or fit reading pane",()=>readingWidth=readingWidth>Spare?0:Math.Max(Spare+100,450));
        Add("×","Hide reading pane · Ctrl+R",()=>readingWidth=-1);
        readout=new TextEdit {Editable=false,WrapMode=TextEdit.LineWrappingMode.Boundary,
            SizeFlagsVertical=SizeFlags.ExpandFill,AccessibilityName="Workspace details"};
        StyleReadout(readout);
        column.AddChild(readout);
        rows=new ItemList {SizeFlagsVertical=SizeFlags.ExpandFill,AccessibilityName="Rows · Enter to activate",
            MaxColumns=1,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
        rows.AddThemeConstantOverride("v_separation",14);
        rows.AddThemeColorOverride("font_color",new Color(Ink));
        rows.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=new Color(Face) });
        column.AddChild(rows);
        rows.ItemActivated+=i=>{
            var cmd=rowActions.ElementAtOrDefault((int)i);
            if(cmd==null || !Buttons.Any(b=>b.Command==cmd))return;
            ToolCommand(cmd);
            QueueRedraw();
        };
    }

    private void ToolCommand(string cmd)
    {
        if(ComputerOpen)CpuAct(cmd);
        else if(FirmwareOpen)FirmwareAction(cmd);
        else if(LibraryOpen)LibraryTry(()=>LibraryAction(cmd));
        else if(PcbOpen)
        {
            if(copperRev==State.Revision && renderedView==Lens)PcbAction(cmd);
            if(PcbOpen)SyncPcb();
        }
        else if(DigitalOpen)LogicAction(cmd);
        else if(StationOpen)StationCommand(cmd);
    }

    private void ChangeSize(int delta)
    {
        readingSize=Math.Clamp(readingSize+delta,14,30);
        if(FirmwareOpen)SourceEditor.AddThemeFontSizeOverride("font_size",readingSize);
        if(ComputerOpen)CpuEditor.AddThemeFontSizeOverride("font_size",readingSize);
    }

    internal bool ReadingInput(InputEvent e)
    {
        if(!Advanced)return false;
        if(e is InputEventKey {Pressed:true,CtrlPressed:true} key &&
            key.Keycode is Key.R or Key.Equal or Key.Minus or Key.KpAdd or Key.KpSubtract)
        {
            if(key.Keycode==Key.R)readingWidth=ReaderWidth>0?-1:Spare>=172?0:412;
            else
            {
                if(ReaderWidth==0)readingWidth=412;
                ChangeSize(key.Keycode is Key.Minus or Key.KpSubtract?-2:2);
            }
            QueueRedraw();GetViewport().SetInputAsHandled();return true;
        }
        if(reader is not {Visible:true})return false;
        if(e is InputEventMouse mouse)
        {
            if(readingDrag)
            {
                if(mouse is InputEventMouseButton {Pressed:false})readingDrag=false;
                else readingWidth=Math.Clamp(readingBefore+readingStart-mouse.Position.X,172,740);
                QueueRedraw();return true;
            }
            if(mouse is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} &&
                Math.Abs(mouse.Position.X-reader.Position.X)<8)
            {
                readingDrag=true;readingStart=mouse.Position.X;readingBefore=ReaderWidth;return true;
            }
            if(reader.GetRect().HasPoint(mouse.Position))return true;
            if(mouse is InputEventMouseButton {Pressed:true} && GetViewport().GuiGetFocusOwner() is {} focused && reader.IsAncestorOf(focused))
                focused.ReleaseFocus();
        }
        if(e is InputEventKey && (readout!.HasFocus() || rows!.HasFocus() ||
            GetViewport().GuiGetFocusOwner() is Godot.Button b && reader.IsAncestorOf(b)))
        {
            if(e is InputEventKey {Pressed:true,Keycode:Key.Escape})GetViewport().GuiGetFocusOwner().ReleaseFocus();
            return true;
        }
        return false;
    }

    private void DrawReader()
    {
        if(ReaderWidth==0)return;
        if(reader==null)return;
        var width=Math.Clamp(ReaderWidth,172,740);
        reader!.Position=new(Workspace.Size.X-width+6,4);
        reader.Size=new(width-10,892);
        string info;
        if(ComputerOpen)
        {
            var r=cpuTrace.Cursor.Registers;
            info=SlotDescription(RunCpu)+$"\nViewing edge {RunCpu.Cursor} · live {RunCpu.Edge}\n"+
                $"PC  0x{r.Pc:X2} = {r.Pc}\nA  0x{r.A:X2} = {r.A}\nX  0x{r.X:X2} = {r.X}\nLINK  0x{r.Link:X2} = {r.Link}\n"+
                CpuNote+"\n"+CpuEditor.Text;
        }
        else if(FirmwareOpen)info=FirmwareLegend+"\n"+RegisterSummary+"\n"+$"Viewing {fwPage.Control.Cursor} · live tick {fwPage.Control.Tick}\n"+FirmwareNote+"\n"+SourceEditor.Text;
        else if(LibraryOpen)info=review!=null?review.Manifest.Key+"\n"+string.Join("\n",review.Manifest.Warnings()):
            entry?.Info.Title+"\n"+entry?.Info.Function+"\n"+shelfNote;
        else if(PcbOpen)info=$"{Lens.Net} · {Lens.Mode}\n"+string.Join("\n",CheckBoard.Issues.Select(i=>i.Code))+"\n"+pcbNote;
        else if(DigitalOpen)info=analogMode?"Thresholds\n"+digitalNote:
            program.Module+"\nLast settled outputs\n"+string.Join("\n",HistoryTrace.Final.Select(p=>p.Key+"    "+p.Value))+"\n"+digitalNote;
        else info=RackSignal(Shot?.Setup??config)+"\n"+stationNote+
            (Shot==null?"":$"\nRevision {Shot.Revision}\n{Shot.Setup.Rate} Hz · {Shot.Setup.Count} samples\n"+
                string.Join("\n",Shot.Raw.A.Take(48).Select((v,i)=>$"{i}   {v:0.000} / {Shot.Raw.B[i]:0.000} V")));
        string full=Desk.Title+" · r"+State.Revision+"\nCtrl+R · hide pane\n\n"+info;
        if(readout!.Text!=full)
        {
            var scroll=readout.ScrollVertical;
            readout.Text=full;
            readout.ScrollVertical=scroll;
        }
        if(readout.GetThemeFontSize("font_size")!=readingSize)
            readout.AddThemeFontSizeOverride("font_size",readingSize);
        if(rows!.GetThemeFontSize("font_size")!=readingSize)
            rows.AddThemeFontSizeOverride("font_size",readingSize);
        var actions=Buttons.Select(b=>b.Command).Where(c=>c.StartsWith("row:") || c.StartsWith("addr/") ||
            c.StartsWith("edge/") || c.StartsWith("card/") || c.StartsWith("reveal:") || c.StartsWith("edit:")).Distinct().ToArray();
        rows.Visible=actions.Length>0;
        if(!rowActions.SequenceEqual(actions)){rows.Clear();rowActions=actions;}
        for(int i=0;i<actions.Length;i++)
        {
            var cmd=actions[i];
            string label=cmd;
            if(cmd.StartsWith("row:") && truth!=null)
            {
                int n=int.Parse(cmd[4..]);var row=truth.Rows[n];
                label=$"{tableOffset+n+1}  {row.Inputs} → {row.Outputs}";
            }
            else if(cmd.StartsWith("addr/"))label="Break · "+uint.Parse(cmd[5..]).ToString("X8");
            else if(cmd.StartsWith("edge/"))label="Edge "+cmd[5..];
            else if(cmd.StartsWith("card/"))label=cmd[5..];
            else if(cmd.StartsWith("reveal:"))label="Show L"+cmd[7..];
            if(rows.ItemCount<=i)rows.AddItem(label);
            else if(rows.GetItemText(i)!=label)rows.SetItemText(i,label);
        }
    }
}
