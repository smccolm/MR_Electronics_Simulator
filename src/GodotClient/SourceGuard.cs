using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Fw=Workshop.Firmware;
using Cpu=Workshop.Core.Bench8;

namespace Workshop;

public partial class Lab
{
    internal void ExitApplication()
    {
        if(panel==null || !panel.GuardSource("close the window",()=>GetTree().Quit()))GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        if(what==NotificationWMCloseRequest && IsInsideTree() && !GetTree().AutoAcceptQuit)
        {
            ExitApplication();
        }
    }
}

public partial class PanelView
{
    private sealed record LocalDraft(long Revision,string Main,string Other,string Profile,string Language);
    private ConfirmationDialog? decision;
    private Action<int>? decide;
    internal bool AwaitingChoice=>decision!=null;

    private void ConfirmChange(string title,string body,string primary,string? alternative,Action<int> action,string? comparison=null)
    {
        if(decision!=null)return;
        var dialog=new ConfirmationDialog {Title=title,DialogText=comparison==null?body:"",Exclusive=true,OkButtonText=primary};
        decision=dialog;decide=action;
        Lab.AttachDialog(this,dialog);
        if(comparison!=null)
        {
            var box=new VBoxContainer();
            box.AddChild(new Label {Text=body});
            var compare=new TextEdit {Text=comparison,Editable=false,AccessibilityName="Draft and saved source",
                CustomMinimumSize=new(820,410),WrapMode=TextEdit.LineWrappingMode.Boundary};
            StyleReadout(compare);
            box.AddChild(compare);dialog.AddChild(box);
        }
        dialog.Confirmed+=()=>ResolveChoice(1);
        dialog.Canceled+=()=>ResolveChoice(0);
        if(alternative!=null)dialog.AddButton(alternative,true,"alternate");
        dialog.CustomAction+=_=>ResolveChoice(2);
        dialog.PopupCentered();
        dialog.GetCancelButton().GrabFocus();
    }

    internal void ResolveChoice(int answer)
    {
        if(decision==null)return;
        var callback=decide;
        decision.Hide();decision.QueueFree();decision=null;decide=null;
        if(answer!=0)callback?.Invoke(answer);
        QueueRedraw();
    }

    private string DraftFile(bool cpu)=>ProjectSettings.GlobalizePath(
        $"user://draft-{Desk.View.ProjectId:N}-{(cpu?"computer":"firmware")}.json");
    internal string PendingDraft="";
    internal void CheckDraftFiles()
    {
        if(!Desk.Persistent)return;
        PendingDraft=File.Exists(DraftFile(false))?"Draft · F11":
            File.Exists(DraftFile(true))?"Draft · F12":"";
    }

    // Sidecars are per project identity, never written into a browsed project folder.
    // Publish the replacement atomically so an interrupted write leaves the last good edit.
    private void TrackDraft(bool cpu)
    {
        if(!Desk.Persistent)return;
        var path=DraftFile(cpu);
        try
        {
            if(cpu?CpuDirty:DirtySource)
            {
                var value=cpu?new LocalDraft(State.Revision,cpuDraft,"",draftProfile,draftLanguage):
                    new LocalDraft(State.Revision,draft.Main,draft.Io,draft.Profile,"firmware");
                File.WriteAllText(path+".tmp",JsonSerializer.Serialize(value));
                File.Move(path+".tmp",path,true);
            }
            else File.Delete(path);
            CheckDraftFiles();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            const string warning="Draft recovery unavailable. Save source before leaving.";
            if(cpu)CpuNote=warning;else FirmwareNote=warning;
        }
    }

    private void RestoreDraft(bool cpu)
    {
        if(!Desk.Persistent || !File.Exists(DraftFile(cpu)))return;
        try
        {
            var data=JsonSerializer.Deserialize<LocalDraft>(File.ReadAllText(DraftFile(cpu)));
            if(data==null || data.Main==null || data.Other==null ||
                (cpu?data.Language is not ("asm" or "byte") || data.Profile is not ("learn" or "compact"):
                    data.Language!="firmware" || data.Profile is not ("debug" or "fast")))throw new JsonException();
            if(cpu)
            {
                if(OsMode){CpuNote="Recover the suspended workspace to inspect your draft.";return;}
                cpuDraft=data.Main;draftProfile=data.Profile;draftLanguage=data.Language;
                cpuTab="Source";cpuConflict=CpuDirty && data.Revision!=State.Revision;
                ShowCpuSource();CpuNote="Recovered local draft. Save source or reload the project version.";
            }
            else
            {
                draft=draft with {Main=data.Main,Io=data.Other,Profile=data.Profile};
                sourceConflict=DirtySource && data.Revision!=State.Revision;
                PaintSource(true);FirmwareNote="Recovered local draft. Save source or reload the project version.";
            }
            if(!(cpu?CpuDirty:DirtySource))TrackDraft(cpu);
        }
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException)
        {
            if(cpu)CpuNote="Could not read the recovery file.";else FirmwareNote="Could not read the recovery file.";
        }
    }

    private void ReloadSource(bool cpu)
    {
        if(cpu){cpuTab="Source";SyncComputer(true);}
        else {draft=fwPage.Files;viewImage=false;sourceConflict=false;PaintSource(true);}
        TrackDraft(cpu);
    }

    private bool SaveDraft(bool cpu)
    {
        bool ok=cpu?CpuSend(new Cpu.Command("save",Source:cpuDraft,Language:draftLanguage,Profile:draftProfile)):
            IssueFirmware(new Fw.Command("save",Files:draft));
        if(ok)
        {
            string note=$"Source saved in {Desk.Title} · r{State.Revision}";
            if(cpu)CpuNote=note;else FirmwareNote=note;
        }
        return ok;
    }

    internal bool GuardSource(string reason,Action next)
    {
        if(AwaitingChoice)return true;
        if(!FirmwareOpen && !ComputerOpen)return false;
        bool cpu=ComputerOpen;
        if(!cpu)ReadDraft();
        if(!(cpu?CpuDirty || cpuConflict:DirtySource || sourceConflict))return false;
        var revision=State.Revision;
        bool conflict=cpu?cpuConflict:sourceConflict;
        string Format(Fw.SourceFiles files)=>files.Profile+"\nmain.s\n"+files.Main+"\nio.s\n"+files.Io;
        string local=cpu?draftLanguage+" / "+draftProfile+"\n"+cpuDraft:Format(draft);
        string saved=cpu?cpuPage.Language+" / "+cpuPage.Profile+"\n"+cpuPage.Source:Format(fwPage.Files);
        ConfirmChange($"Before you {reason}",conflict?"Project source changed. Compare both versions before replacing it.":
            $"Save the edited source in {Desk.Title} or discard these edits?",conflict?"Replace saved source":"Save draft","Discard local draft",answer=>{
                if(State.Revision!=revision)
                {
                    if(cpu)CpuNote="Project changed. Review source again.";else FirmwareNote="Project changed. Review source again.";
                    return;
                }
                if(answer==1 && !SaveDraft(cpu))return;
                if(answer==2)ReloadSource(cpu);
                next();
            },conflict?"LOCAL DRAFT\n"+local+"\n\nSAVED PROJECT\n"+saved:null);
        return true;
    }
}
