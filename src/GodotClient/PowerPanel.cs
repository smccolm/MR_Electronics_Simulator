using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Workshop.Core;

namespace Workshop;

public partial class PanelView
{
    private string? supplyId,powerField,editingSupply;
    private BenchSupply draftSupply=new();
    private int signalPage;

    private string[] Supplies()=>Built.Seats.Where(s=>s.Value.Supply!=null).Select(s=>s.Key).ToArray();
    private string? ActiveSupply=>pendingModel=="supply"?null:
        Item?.Supply!=null?benchId:supplyId!=null && Built.Seats.GetValueOrDefault(supplyId)?.Supply!=null?
        supplyId:Supplies().FirstOrDefault();

    private void SetPower(string? id,string control,decimal? value=null)
    {
        if(id==null)
        {
            draftSupply=draftSupply.Adjust(control,value);
            message="";
            return;
        }
        var edit=new Edit(Change.Power,id,value,Member:control);
        Placement.Apply(Design,edit);
        if(Send(edit))
        {
            supplyId=id;
            var p=Built.Seats[id].Supply!;
            Feedback(!p.Alarm,p.Alarm?id+"   ·   Upper voltage limit tripped":
                control=="range"?"Range changed   ·   Output off":id+"   ·   Settings saved");
        }
    }

    private bool PowerAction(string command)
    {
        if(!command.StartsWith("ps/"))return false;
        var action=command[3..];
        var id=ActiveSupply;
        var settings=id==null?draftSupply:Built.Seats[id].Supply!;
        switch(action)
        {
            case "open":
                Dock.Hidden=false;Dock.Tab="Power";OwnerLab.ResizeWorkspace();break;
            case "add":
                if(id!=null)draftSupply=new();
                BeginPart("supply");break;
            case "next":case "prev":
                var ids=Supplies();
                if(ids.Length>0)
                {
                    int i=Array.IndexOf(ids,id);
                    SelectItem(ids[(i+(action=="next"?1:-1)+ids.Length)%ids.Length]);
                }
                break;
            case "volts":case "amps":case "uvl":
                powerField=action;editingSupply=id;
                var (name,value)=action switch
                {
                    "amps"=>("Current limit  ·  A",settings.Amps),
                    "uvl"=>("Upper voltage limit  ·  V",settings.Uvl),
                    _=>("Set voltage  ·  V",settings.Volts)
                };
                BeginField((id??"New supply")+"    /    "+name,value.ToString(CultureInfo.InvariantCulture));break;
            case "signalPrev":signalPage--;break;
            case "signalNext":signalPage++;break;
            case "16":case "27":case "36":
                int range=int.Parse(action,CultureInfo.InvariantCulture);
                if(range!=settings.Range)SetPower(id,"range",range);
                break;
            case "output":SetPower(id,settings.Alarm?"reset":settings.Enabled?"off":"on");break;
        }
        return true;
    }

    private bool AcceptPowerField(string name)
    {
        if(powerField==null || !name.StartsWith((editingSupply??"New supply")+"    /    "))return false;
        try
        {
            if(!decimal.TryParse(buffer,NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,out var number))throw new DomainError("POWER_VALUE","Enter a decimal number.");
            SetPower(editingSupply,powerField,number);
            activeEntry=powerField=editingSupply=null;
        }
        catch(DomainError ex){message=ex.Message;}
        return true;
    }

    private void PowerGuide()=>ReadDetails("Power and signals",
        "DC SUPPLY   ·   EXTECH 382260\n"+
        "The + and − jacks show the two sockets for the selected supply.\n"+
        "Set voltage is the goal. The large display reports the loaded output.\n"+
        "CV · constant voltage. Current changes with the load.\n"+
        "CC · constant current. Voltage falls to keep current at the limit.\n"+
        "The upper voltage limit trips on delivered voltage. A current-limited output\n"+
        "can stay below the limit even with a higher setting.\n\n"+
        "ALARM   ·   OUTPUT OFF\n"+
        "1. Check the load and lower Set voltage to the upper limit or below.\n"+
        "2. Reset alarm. The output stays off.\n"+
        "3. Turn output on when ready. Check the readback.\n\n"+
        "STEP INPUT AND RACK\n"+
        "The step has its own + and − sockets. F5 runs a single step.\n"+
        "Live repeats a square wave when a frequency is selected.\n"+
        "The rack tests a chosen circuit or example. Its source controls change\n"+
        "that test only. They do not turn the bench supply on.");

    private void DrawPowerPanel(float w,float height)
    {
        var ids=Supplies();
        var id=ActiveSupply;
        var seat=id==null?null:Built.Seats[id];
        var settings=seat?.Supply??draftSupply;
        bool pending=pendingModel=="supply",locked=id!=null && Built.Locked.Contains(id);
        var net=Mounted;
        var reading=net.Power?.FirstOrDefault(r=>r.Id==(Linked?Design.Boards!.Active+"/"+id:id));
        string mode=reading?.Mode??"SET";
        bool fault=mode is "ALM" or "FAULT";
        string accent=fault?"ff836c":mode=="CV"?Teal:mode=="CC"?Amber:Muted;
        Text(0,89,"DC supplies",22);
        Button(w-266,62,82,"CV / CC ?","powerHelp",height:38);
        Button(w-176,62,176,pending?"Placing leads…":"+   Extech 382260","ps/add",true,!pending,38);
        Box(0,117,w,433,Face,10,Rule);
        LabelText(16,148,99,FitTip(id??(pending?benchId!:"New unit"),99,19),19,Ink);
        Text(121,147,"EXTECH   382260",14,Muted,true);
        if(id!=null && ids.Length>1)
        {
            Button(w-123,125,32,"‹","ps/prev",height:29);
            Center(w-91,145,45,$"{Array.IndexOf(ids,id)+1}/{ids.Length}",13,Muted);
            Button(w-46,125,32,"›","ps/next",height:29);
        }
        float inner=w-32;
        Box(16,164,inner,116,"07151a",7,"29444c");
        Dot(33,186,4,accent);
        Text(46,191,mode switch{"CV"=>"CV   ·   Constant voltage","CC"=>"CC   ·   Current limit",
            "ALM"=>"ALM   ·   Output tripped","SET"=>"Output preview","FAULT"=>"Check wiring",_=>"Output off"},15,accent);
        string watts=reading is {Mode:"CV" or "CC"}?$"{reading.Watts:0.###} W":"— W";
        DrawString(mono,new(w-149,191),watts,HorizontalAlignment.Right,117,15,new Color(Muted));
        string v=reading==null?$"{settings.Volts:0.00}":fault || !settings.Enabled?"—":$"{reading.Volts:0.000}";
        string a=reading==null?$"{settings.Amps:0.000}":fault || !settings.Enabled?"—":$"{reading.Amps:0.000}";
        Line(w/2,206,w/2,263,"29444c");
        Center(16,246,inner/2,v+" V",28,mode is "OFF" or "FAULT" or "ALM"?Muted:Amber);
        Center(w/2,246,inner/2,a+" A",28,mode is "OFF" or "FAULT" or "ALM"?Muted:Teal);
        float span=(inner-12)/3;
        for(int i=0;i<3;i++)
        {
            int range=i==0?16:i==1?27:36;
            Button(16+i*(span+6),295,span,$"{range} V / {BenchSupply.MaxCurrent(range)} A","ps/"+range,
                settings.Range==range,!locked,33);
        }
        void Setting(int n,string label,string value,string control)
        {
            float x=16+n*(span+6);
            Center(x,359,span,label,14,Muted);
            Button(x,369,span,value,"ps/"+control,false,!locked,37);
        }
        Setting(0,"Set voltage",$"{settings.Volts:0.00##} V","volts");
        Setting(1,"Current limit",$"{settings.Amps:0.000##} A","amps");
        Setting(2,"Upper limit",$"{settings.Uvl:0.00##} V","uvl");
        bool exceeds=settings.Volts>settings.Uvl;
        if(!settings.Enabled && exceeds)
            LabelText(16,426,inner,$"Output off · {settings.Volts:0.####} V setting exceeds {settings.Uvl:0.####} V limit",14,Amber);
        else Line(16,423,w-16,423);
        void Jack(float x,string sign,string? hole,string color)
        {
            Dot(x,453,13,"08151a");Dot(x,453,10,color);Dot(x,453,5,"08151a");
            Text(x+18,458,sign+" "+(hole??"—"),15,Ink,true);
        }
        Jack(31,"+",seat?.First??(pending?firstHole:null),"f35e4d");
        Jack(132,"−",seat?.Second,"728798");
        Button(w-186,434,170,settings.Alarm?"Reset alarm":settings.Enabled?"Turn output off":"Turn output on",
            "ps/output",settings.Enabled || settings.Alarm,id!=null && !locked,39);

        var issue=net.Issues.FirstOrDefault(i=>i.Code is not ("PROBE_UNBOUND" or "PROBE_FLOATING" or "OUTPUT_OFF"));
        string hint=locked?"Locked   ·   Select the unit and unlock to edit.":pending?
            firstHole==null?"Click the positive socket first.":"Choose the return socket (−).":
            id==null?"Choose + Extech 382260 to place both leads.":settings.Alarm?
            exceeds?"1  Lower voltage   2  Reset alarm   3  Turn output on":
            "1  Reset alarm   2  Turn output on when ready.":
            !settings.Enabled && exceeds?"Lower set voltage before enabling to avoid a trip.":
            reading?.Mode=="CC" && reading.Volts<1e-8?"Short circuit   ·   Separate the terminals.":
            !settings.Enabled?"Output off   ·   Changing range disables output.":
            issue?.Advice??(mode=="CC"?"Voltage reduced to hold the current limit.":"Readings update as you edit the circuit.");
        // Long user-assigned IDs may fill the entire line. Keep the remedy
        // visible even at the minimum dock width.
        if(fault && font.GetStringSize(hint,fontSize:14).X>inner)
            hint=issue?.Code switch
            {
                "SOURCE_CONFLICT"=>"Source conflict. Turn one output off or rewire.",
                "SOURCE_BACKFEED"=>"Backfeed. Check polarity and other sources.",
                _=>hint
            };
        LabelText(16,500,inner,FitTip(hint,(int)inner,14),14,fault || issue!=null && settings.Enabled?Amber:Muted);
        if(id!=null)
        {
            Button(16,510,112,"Select leads","part:"+id,false,true,28);
            LabelText(141,530,w-155,settings.Alarm?"Reset leaves the output off.":
                $"Range 0–{settings.Range} V    ·    0–{BenchSupply.MaxCurrent(settings.Range)} A",14,Muted);
        }
        else Text(16,528,"Settings apply to the new unit.",14,Muted);

        Text(0,590,"Separate step input",19);
        Button(w-144,565,144,"Rack test only","sourceRack",height:32);
        var steps=Stock().Where(k=>(Built.Seats.GetValueOrDefault(k)?.Model??Placement.Model(Page,k))=="step").ToArray();
        Button(0,608,w,steps.Length==0?"+   5 V step":"+   5 V step    ·    one stimulus per board",
            "add/step",pendingModel=="step",steps.Length==0,36);
        if(steps.Length==0)
        {
            Text(0,673,"Add a rising edge alongside the DC rails.",15,Muted);
            Text(0,699,"Use F5 to capture both scope channels.",15,Muted);
        }
        else
        {
            int count=Math.Max(1,(int)((height-705)/42));
            signalPage=Math.Clamp(signalPage,0,(steps.Length-1)/count);
            float y=657;
            foreach(string step in steps.Skip(signalPage*count).Take(count))
            {
                var source=Built.Seats.GetValueOrDefault(step);
                string volts=source==null?"Unplaced":$"+ {source.First}   − {source.Second}";
                Button(0,y,w,$"{step}    ·    {source?.Value??Page.Symbols.GetValueOrDefault(step)?.Value} V step    ·    {volts}",
                    "part:"+step,benchId==step,height:35);
                y+=42;
            }
            if(steps.Length>count)
            {
                Button(0,y,96,"Previous","ps/signalPrev",false,signalPage>0);
                Button(w-96,y,96,"Next","ps/signalNext",false,(signalPage+1)*count<steps.Length);
            }
        }
    }
}
