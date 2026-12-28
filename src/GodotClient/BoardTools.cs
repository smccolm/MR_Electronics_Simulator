using System;
using System.Linq;
using System.Collections.Generic;
using Workshop.Core;
using Godot;

namespace Workshop;

public partial class PanelView
{
    private void DrawLinkTools(BoardSet w,float h)
    {
        Box(0,58,472,h-58,"10212a");
        int i=0;
        foreach(var t in new[]{"Boards","Ports","Cables","Probes"})
            Button(16+i++*112,78,104,t,"linkTab/"+t,t==linkTab);
        Text(19,153,FitTip(w.Active,270,22),22);
        Button(299,128,157,"Edit this board","mapExit");
        Line(17,178,455,178);
        string note="";
        if(linkTab=="Boards")
        {
            Button(16,194,133,"+   New board","linkEdit/new",true,w.Others.Count<7);
            Button(157,194,151,"Save module…","linkEdit/save");
            Button(316,194,140,"Save group…","linkEdit/saveGroup");
            var keys=ModuleKeys();
            kitPage=Math.Min(kitPage,(keys.Length-1)/5);
            Text(18,269,"Quick place",18);
            Button(166,242,148,"Browse all…","modules",false,Desk.Persistent);
            Pager(327,246,"kitPage",kitPage,(keys.Length+4)/5);
            i=0;
            foreach(var key in keys.Skip(kitPage*5).Take(5))
            {
                var module=w.Modules.GetValueOrDefault(key)??BoardKits.Library[key];
                float y=287+i++*64;
                Box(16,y,440,59,Face,6,Rule);
                Text(28,y+24,FitTip(key,292,16),16,Ink);
                Text(28,y+45,FitTip(module.Source,291,14),14,Muted);
                Button(326,y+12,118,"+   Place","linkEdit/place/"+key,false,w.Others.Count+module.Units.Count<8);
            }
            Button(16,620,250,"Two-stage demo","mapDemo",false,Design.Boards==null && EmptyBench);
            Button(277,620,179,"Remove board…","linkEdit/remove",false,w.Others.Count>0);
            Button(16,667,211,"Save board as project…","mapCopy",false,Desk.Persistent);
            if(placedBoard!=null && MapOrder().Contains(placedBoard))
                Button(236,667,220,FitTip("Open "+placedBoard,200,15),"openPlaced");
            Text(18,726,w.BoardInfo.Ports.Count==0?"Save module requires a named port.":"Save group keeps boards and cables.",15,Muted);
            note="Place a module, then select its header to edit.";
        }
        else if(linkTab=="Ports")
        {
            Text(19,216,"Named contacts",19);
            Text(19,246,"Name a socket on the active breadboard.",15,Muted);
            Text(19,271,"The port follows its strip as the wiring changes.",15,Muted);
            Button(17,295,184,"+   Add port…","linkEdit/port",true,w.BoardInfo.Ports.Count<12);
            Text(19,369,"PORT                     SOCKET          STRIP",14,Muted,true);
            i=0;
            foreach(var (key,at) in w.BoardInfo.Ports.Skip(portPage*4).Take(4))
            {
                float y=390+52*i++;
                Line(17,y-6,454,y-6);
                Text(20,y+24,FitTip(key,161,16),16);
                Text(202,y+24,at,16,Muted,true);
                Text(319,y+24,BoardMap.Get(at).Strip,16,Teal,true);
                Button(381,y,74,"Delete","delPort/"+key);
            }
            note="Disconnect a port before deleting it.";
        }
        else if(linkTab=="Cables")
        {
            Text(19,216,"Patch cables",19);
            cablePage=Math.Max(0,Math.Min(cablePage,(w.Cables.Count-1)/6));
            Pager(327,193,"cablePage",cablePage,(w.Cables.Count+5)/6);
            Text(19,250,cableStart==null?"Click two ports on different boards.":FitTip("From "+cableStart+"   ·   Choose the other end",425,15),15,Muted);
            for(int j=0;j<CableTints.Length;j++)
            {
                float x=18+j*49;
                Button(x,267,42,"","linkTint/"+j,j==linkTint);
                Dot(x+21,284,9,CableTints[j]);
            }
            if(cableStart!=null)Button(321,267,133,"Cancel","linkCancel");
            i=0;
            var list=w.Cables.Skip(cablePage*6).Take(6).ToArray();
            if(list.All(pair=>pair.Key!=pickedCable))pickedCable=list.FirstOrDefault().Key;
            foreach(var (name,wire) in list)
            {
                float y=325+i++*46;
                Button(16,y,440,"","pickWire/"+name,name==pickedCable,true,40);
                Dot(35,y+20,5,wire.Color);
                Text(53,y+26,FitTip(name,68,15),15,Ink);
                Text(130,y+26,FitTip(wire.First+"   →   "+wire.Second,238,15),15,Ink);
                if(wire.Open)Text(390,y+26,"OPEN",14,Amber,true);
            }
            if(pickedCable!=null && w.Cables.TryGetValue(pickedCable,out var k))
            {
                var check=Desk.View.Linked!.Connections.Single(p=>p.Id==pickedCable);
                Button(16,620,264,FitTip((k.Open?"Reconnect ":"Open ")+pickedCable,238,15),"toggleWire/"+pickedCable,true);
                Button(291,620,165,"Unplug","dropWire/"+pickedCable);
                Text(18,688,check.Continuous?k.Open?"Another path connects these ports":"Continuity confirmed":"Open circuit across this cable",17,k.Open?Amber:Teal);
                Text(18,718,FitTip(check.LeftNet+"    /    "+check.RightNet,430,15),15,Muted);
            }
            note="Open a cable and measure both sides with F5.";
        }
        else
        {
            Text(19,216,"Scope across boards",19);
            Text(19,249,"Choose a clip, then click any named port.",15,Muted);
            i=0;
            foreach(var name in new[]{"A","B","C","Ref"})
            {
                float y=281+i++*52;
                var target=w.Probes.GetValueOrDefault(name);
                Button(17,y,82,name,"linkProbe/"+name,linkProbe==name);
                Text(117,y+22,FitTip(target??"Unassigned",220,16),16,SignalColor(name));
                Button(350,y,106,"Detach","detachProbe/"+name,false,target!=null);
            }
            Text(19,502,"All channels share one reference.",15,Muted);
            Text(19,530,"Use the breadboard to clip individual sockets.",15,Muted);
            note="F5 solves all boards. Open Oscilloscope to see traces.";
        }
        var issue=Linked?Desk.View.Linked!.Network.Issues.FirstOrDefault():null;
        Line(18,h-125,454,h-125);
        Text(18,h-91,FitTip(issue?.Code??(Linked?"LINKED MEASUREMENT":"LOCAL MEASUREMENT"),426,15),15,issue!=null?Amber:Teal);
        Text(18,h-61,FitTip(issue?.Advice??note,426,15),15,Muted);
        if(message!="")Text(18,h-30,FitTip(message,427,14),14,Amber);
        if(linkField=="")return;
        Buttons.Clear();accessActions.Clear();
        Box(0,58,472,h-58,"091219eb");
        Box(14,186,444,283,Face,11,"41646b");
        string prompt=linkField switch
        {
            "port"=>"Port name","socket"=>"Socket for "+linkPort,"save"=>"Save board as module",
            "saveGroup"=>"Save all boards as module","remove"=>"Remove "+w.Active,
            "new"=>"New board name",_=>"Place "+linkField[6..]
        };
        Text(34,233,FitTip(prompt,401,21),21);
        Text(34,266,linkField switch
        {
            "socket"=>StationBoard?"Enter a socket such as A3-1, P2-5 or N12-7.":"Enter a socket such as A3, P2 or N12.",
            "port"=>"For example IN, OUT or GND.",
            "remove"=>"Type the exact board name to remove it.",
            "save" or "saveGroup"=>"Reuse a name to save the next version.",
            _=>"Choose a unique ID starting with a letter."
        },15,Muted);
        Box(34,291,405,48,Dark,6,Teal);
        if(linkField=="socket" && Built.Layout.Points.Any(p=>p.Id==linkValue.ToUpperInvariant()))
            Text(34,448,"Selected socket  "+linkValue.ToUpperInvariant()+"  ·  "+BoardMap.Get(linkValue.ToUpperInvariant()).Strip,16,Teal);
        Text(47,321,FitTip(linkValue+"│",378,18),18);
        Text(34,366,FitTip(message,399,14),14,Amber);
        Button(34,393,156,"Cancel","linkCancel");
        Button(204,393,235,linkField=="port"?"Next   →":"Confirm   ↵","linkEnter",true,linkValue!="");
    }
}
