using DbzLotss.RemakeRuntime;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Text;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcModLibrary
{
    internal sealed record Revision(string File,string Copy,string Hash,string Label);
    private sealed class Journal
    {
        public readonly Stack<Revision> Back=new(),Forward=new();
    }
    private readonly Dictionary<string,Journal> journals=new(StringComparer.OrdinalIgnoreCase);
    private Journal History(string dir)
    {
        if(!journals.TryGetValue(dir,out var j))journals[dir]=j=new();
        return j;
    }
    internal bool EnableHistory {get;set;}
    internal bool Drafting {get;private set;}
    internal void CaptureDraft(Action capture)
    {
        Drafting=true;
        try {capture();}finally{Drafting=false;}
    }
    private static string Digest(string file)
    {
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    internal string? HistoryFolder {get;set;}
    private string Archive(string dir)
    {
        var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dir).ToUpperInvariant())));
        return Path.Combine(HistoryFolder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DBZ-LotSS-Remake","studio-history"),key);
    }
    private static IEnumerable<(string File,string Label)> Documents(string dir)
    {
        var m=PcModFiles.Read<PcModManifest>(dir,"mod.json");
        if(m.Story!=null)yield return(m.Story,"Maps and cutscenes");
        if(m.Characters!=null)yield return(m.Characters,"Characters");
        if(m.Animations!=null)yield return(m.Animations,"Attacks");
        yield return(m.Stats,"Stats");
        yield return(m.Dialogue,"Dialogue");
    }
    private string Shelf(string dir,string file) =>
        Path.Combine(Archive(dir),Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(file))));
    private Revision Snapshot(string dir,string file)
    {
        var source=PcModFiles.FileIn(dir,file);
        var shelf=Directory.CreateDirectory(Shelf(dir,file));
        var saved=Path.Combine(shelf.FullName,Guid.NewGuid().ToString("N")+".backup");
        using(var input=File.OpenRead(source))
        using(var output=File.Create(saved))input.CopyTo(output);
        return new(file,saved,Digest(source),file);
    }
    private void StoreEdit<T>(string dir,string file,T value,bool validateOnly)
    {
        if(!EnableHistory){if(!validateOnly)Write(PcModFiles.FileIn(dir,file),value);return;}
        if(validateOnly && !Drafting)return;
        if(Drafting)
        {
            Directory.CreateDirectory(Shelf(dir,file));
            Write(Path.Combine(Shelf(dir,file),"draft.json"),value);
            return;
        }
        var undo=Snapshot(dir,file);
        Write(PcModFiles.FileIn(dir,file),value);
        var j=History(dir);
        j.Back.Push(undo with {Hash=Digest(PcModFiles.FileIn(dir,file))});
        j.Forward.Clear();
        try
        {
            var shelf=new DirectoryInfo(Shelf(dir,file));
            File.Delete(Path.Combine(shelf.FullName,"draft.json"));
            foreach(var old in shelf.GetFiles("*.backup").OrderByDescending(f=>f.LastWriteTimeUtc).Skip(32))
                if(!j.Back.Take(16).Any(r=>r.Copy==old.FullName))old.Delete();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { /* Save already committed. */ }
    }
    // An updated or deleted project's save stack no longer matches its files.
    // Backups stay after an update, so History can still restore earlier edits.
    private void Forget(string dir,bool keepBackups)
    {
        journals.Remove(dir);
        if(keepBackups || !EnableHistory)return;
        try{var archive=Archive(dir);if(Directory.Exists(archive))Directory.Delete(archive,true);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
    }
    internal bool HasDraft(string dir) => Documents(dir).Any(d => File.Exists(Path.Combine(Shelf(dir,d.File),"draft.json")));

    internal Revision[] Revisions(string dir)
    {
        var rows=new List<Revision>();
        foreach(var (file,name) in Documents(dir))
        {
            var shelf=new DirectoryInfo(Shelf(dir,file));
            if(!shelf.Exists)continue;
            foreach(var copy in shelf.GetFiles().Where(f=>f.Name=="draft.json" || f.Extension==".backup"))
                rows.Add(new(file,copy.FullName,"",$"{copy.LastWriteTime:yyyy-MM-dd HH:mm:ss}    {(copy.Name=="draft.json"?"Draft":"Backup")}    /    {name}"));
        }
        return rows.OrderByDescending(r=>r.Label).ToArray();
    }
    // Only the active manifest's editable documents are restorable. The asset
    // references must still resolve in a validated, staged project.
    internal void RestoreEdit(string dir,bool redo,Revision? selected=null)
    {
        var journal=History(dir);
        var from=redo?journal.Forward:journal.Back;
        if(selected==null && !from.TryPeek(out _))throw new InvalidOperationException("No saved changes in this direction.");
        var row=selected??from.Peek();
        var m=Validate(dir).Manifest;
        var target=PcModFiles.FileIn(dir,row.File);
        if(!Documents(dir).Any(d=>d.File==row.File) || Path.GetDirectoryName(row.Copy)!=Shelf(dir,row.File) || !File.Exists(row.Copy))
            throw new InvalidDataException("This backup is no longer available. Open History for recent copies.");
        if(selected==null && Digest(target)!=row.Hash)throw new IOException("The file changed outside Studio. Use History to choose a backup.");
        void Check<T>() => SaveFile(dir,row.File,PcModFiles.Read<T>(Shelf(dir,row.File),Path.GetFileName(row.Copy)),true);
        if(row.File==m.Story)Check<PcModStory>();
        else if(row.File==m.Animations)Check<PcModAnimation[]>();
        else if(row.File==m.Characters)Check<PcModCharacter[]>();
        else if(row.File==m.Stats)Check<PcModStats>();
        else Check<PcModDialogue>();
        var next=Snapshot(dir,row.File);
        var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.Copy(row.Copy,temp);File.Move(temp,target,true);}
        finally{File.Delete(temp);}
        // Once restored, a draft is the live document. Its previous version
        // is already backed up and can be retrieved through Undo save.
        if (selected != null && Path.GetFileName(row.Copy) == "draft.json")
        {
            try { File.Delete(row.Copy); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        if(selected==null)from.Pop();else journal.Forward.Clear();
        (selected!=null || redo ? journal.Back : journal.Forward).Push(next with {Hash=Digest(target)});
    }
}

internal sealed partial class PcModStudio
{
    private readonly System.Windows.Forms.Timer drafts=new(){Interval=20000};
    private void Draft()
    {
        drafts.Stop();
        if(page?.Dirty!=true || start!=null || selected==null)return;
        if(!Enabled){drafts.Start();return;}
        try{library.CaptureDraft(()=>page.SaveChanges(true));status.Text="Recovery draft saved. Ctrl+S to apply changes.";}
        catch(Exception ex) when(ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {status.Text="Draft pending    /    "+ex.Message;}
    }
    private void TravelHistory(bool redo,PcModLibrary.Revision? revision=null)
    {
        if(selected==null)return;
        if(revision==null && page?.Dirty==true)throw new InvalidOperationException("Save or discard this editor's changes before restoring.");
        string tab=section;
        library.RestoreEdit(Root,redo,revision);
        LoadProject(selected);
        if(tab!="")OpenPage(tab);
        status.Text="Restored and checked. Ctrl+Shift+Z undoes a saved change. Ctrl+Shift+Y reapplies it.";
    }
    private void HistoryDialog()
    {
        if(selected==null || !CanLeave())return;
        var rows=library.Revisions(Root);
        using var dialog=new StudioForm{Text="Project history   /   "+selected.Name,ClientSize=new(626,400),
            BackColor=Ink,ForeColor=TextColor,Font=Body,StartPosition=FormStartPosition.CenterParent};
        var list=new ListBox{Dock=DockStyle.Fill,BackColor=Ink,ForeColor=TextColor,Font=Body};
        foreach(var row in rows)list.Items.Add(row.Label);
        if(rows.Length>0)list.SelectedIndex=0;
        var bar=Bar(Tool("Undo save",()=>{TravelHistory(false);dialog.Close();}),
            Tool("Redo save",()=>{TravelHistory(true);dialog.Close();}),
            Tool("Restore selected",()=>{
                if(list.SelectedIndex<0)return;
                if(MessageBox.Show(dialog,"Restore this document? Studio will back up the current version.","Restore",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                TravelHistory(false,rows[list.SelectedIndex]);dialog.Close();
            },Blue));
        bar.Dock=DockStyle.Bottom;
        dialog.Controls.AddRange([list,Heading("Validated drafts and previous saves    /    Ctrl+Shift+Z  Undo     Ctrl+Shift+Y  Redo"),bar]);
        dialog.ShowDialog(this);
    }
}
