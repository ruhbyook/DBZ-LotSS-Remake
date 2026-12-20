using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyManagedSaves(PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh managed-save evidence.");
        Directory.CreateDirectory(output); var checks = 0; var saves = 0; var loads = 0;
        void Check(bool ok, string why) { checks++; if (!ok) throw new InvalidDataException(why); }
        var profile = Path.Combine(output, "isolated player profile");
        using var host = new PcGameHost(content, "", saveDirectory: profile);
        var store = host.playerSaves;
        Check(!Directory.Exists(profile) && !store.HasSave, "Constructing the host touches no save directory.");
        Check(!host.TitleHasSave,"Empty profile offers Continue.");
        host.SelectTitleAction(false,true);
        Check(host.titleSelection==0,"Empty profile selected Continue.");
        host.Save();
        Check(!Directory.Exists(profile), "Save on the title screen never overwrites a player's progress.");
        host.title = false; host.session = PcSession.New(content, skipOpening:true); host.session.State.TestAssisted = true;
        var first = host.session.Save(); host.Save(); saves++;
        Check(!host.paused && host.SaveButtonLabel == "Saved", "The actual Save handler confirms success without a dialog.");
        Check(File.ReadAllText(store.LatestPath) == first && host.session.Save() == first, "First automatic save has the exact live snapshot.");
        Check(!File.Exists(store.PreviousPath), "The first save does not invent a backup.");
        host.session.State.Zeni++; var second = host.session.Save(); host.Save(); saves++;
        Check(File.ReadAllText(store.LatestPath) == second && File.ReadAllText(store.PreviousPath) == first, "Second save atomically rotates the previous complete snapshot.");
        host.session.State.Zeni++; var third = host.session.Save(); host.Save(); saves++;
        Check(File.ReadAllText(store.LatestPath) == third && File.ReadAllText(store.PreviousPath) == second, "Repeated saves keep the latest and exactly one previous save.");
        Check(Directory.GetFiles(profile).Length == 2 && !Directory.GetFiles(profile,"*.tmp").Any(), "Save storage stays bounded with no abandoned temporary files.");
        using var nextBuild = new PcGameHost(content, "another build/content/game.pcdata", saveDirectory:profile);
        nextBuild.AdvanceGraphicalTitle(0,false);
        for (int i=0;i<20000 && !nextBuild.TitleMenuVisible;i++) nextBuild.AdvanceGraphicalTitle(1d/60,false);
        Check(nextBuild.TitleMenuVisible && nextBuild.TitleHasSave && nextBuild.titleSelection==0,"Saved game menu was not available.");
        for (int i=0;i<1200;i++) nextBuild.AdvanceGraphicalTitle(1d/60,false);
        Check(nextBuild.TitleMenuVisible,"Save menu vanished into attract playback.");
        Check(nextBuild.titleSequencePresentation?.Flat.FlatComponentFinished != false,"Save menu froze the title animation.");
        var titlePicture = nextBuild.titleSequencePresentation != null
            ? nextBuild.titleSequencePresentation.Render(content.Data.Title!)
            : PcTitleRenderer.Render(content.Data.Title!,nextBuild.GraphicalTitle);
        var menuPicture = PcFieldMenuRenderer.ComposeTitleMenu(titlePicture,0,true);
        Check(titlePicture.AsSpan(7*1024,176*1024).SequenceEqual(menuPicture.AsSpan(0,176*1024)),"Title menu covered the artwork.");
        File.WriteAllBytes(Path.Combine(output,"title-menu.rgba"),menuPicture);
        nextBuild.SelectTitleAction(false,true);
        var continueFrame = PcFieldMenuRenderer.ComposeTitleMenu(titlePicture,nextBuild.titleSelection,true);
        Check(menuPicture.Length==224*1024 && menuPicture[196*1024+24*4]==255 &&
            continueFrame[196*1024+24*4]==0 && continueFrame[196*1024+136*4]==255,"Title cursor did not move to Continue.");
        nextBuild.AdvanceGraphicalTitle(1d/60,true);
        Check(nextBuild.title && nextBuild.slots?.Cursor == 0, "F9 opens the old save as slot 1.");
        nextBuild.HandleSlots(new(Confirm:true)); loads++;
        Check(!nextBuild.title && !nextBuild.paused && nextBuild.session.Save() == third, "The real Load handler resumes the managed save across build directories without a picker.");

        using (var titleHost = new PcGameHost(content,"",saveDirectory:profile))
        {
            _ = titleHost.TitleHasSave;
            titleHost.titleSelection=1;
            titleHost.SelectTitleAction(true,false);
            Check(titleHost.titleSelection==0,"Cannot choose New Game.");
            titleHost.ChooseTitleAction();
            Check(!titleHost.title && File.ReadAllText(store.LatestPath)==third,"New Game overwrote saved progress.");
        }
        var backupProfile=Path.Combine(output,"backup-only");
        var backupStore=new PcPlayerSaveStore(backupProfile).Slot(5);
        Directory.CreateDirectory(backupStore.DirectoryPath);
        File.Copy(store.LatestPath,backupStore.PreviousPath);
        using (var backupTitle=new PcGameHost(content,"",saveDirectory:backupProfile))
        {
            Check(backupTitle.TitleHasSave,"Backup in slot 5 was missed.");
            backupTitle.titleSelection=1;
            backupTitle.ChooseTitleAction();
            Check(backupTitle.slots?.Cursor==4,"Continue did not find slot 5.");
            backupTitle.HandleSlots(new(Confirm:true));
            Check(!backupTitle.title && backupTitle.session.Save()==third,"Continue did not recover backup.");
        }

        var before = host.session.Save(); var backup = File.ReadAllBytes(store.PreviousPath); var latest = File.ReadAllBytes(store.LatestPath);
        using (var held = new FileStream(store.LatestPath,FileMode.Open,FileAccess.Read,FileShare.None)) host.Save();
        Check(host.paused && host.notice.StartsWith("Save failed") && host.SaveButtonLabel == "Save", "A locked destination shows a recoverable error instead of a false Saved message.");
        Check(File.ReadAllBytes(store.LatestPath).SequenceEqual(latest) && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup) && host.session.Save() == before, "A refused save preserves both files and live progress.");
        var attributes = File.GetAttributes(store.LatestPath); File.SetAttributes(store.LatestPath,attributes|FileAttributes.ReadOnly);
        try { host.paused=false;host.Save();Check(host.paused && host.session.Save()==before,"Read-only saving leaves the running game available."); }
        finally { File.SetAttributes(store.LatestPath,attributes); }
        Check(File.ReadAllBytes(store.LatestPath).SequenceEqual(latest) && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup), "Read-only failure retains current and previous bytes.");
        Check(!Directory.GetFiles(profile,"*.tmp").Any(), "Refused saves leave no temporary sibling.");

        host.paused=false;
        using (var held=new FileStream(store.PreviousPath,FileMode.Open,FileAccess.Read,FileShare.None)) host.Save();
        Check(host.paused && host.session.Save()==before,"A locked backup refuses saving without changing the live session.");
        Check(File.ReadAllBytes(store.LatestPath).SequenceEqual(latest) && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup),"Failed backup rotation preserves both original files.");

        File.WriteAllText(store.LatestPath,"{broken"); nextBuild.LoadManagedSave(); loads++;
        Check(nextBuild.session.Save()==second && nextBuild.paused && nextBuild.notice.Contains("previous save"), "Damaged latest-save recovery loads the previous save and visibly explains the recovery.");
        Check(File.ReadAllText(store.LatestPath)=="{broken" && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup), "Recovery reads both input files without rewriting either.");
        nextBuild.Save(); saves++;
        Check(File.ReadAllText(store.LatestPath)==second && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup), "Saving after recovery keeps the good backup instead of rotating the damaged file over it.");
        // Syntactically valid JSON can still contain invalid gameplay state.
        // Recovery must handle validation failures and retain the valid backup.
        foreach (var corruption in new[]{"invalid-phase", "null-card", "null-hand"})
        {
            var damaged=System.Text.Json.Nodes.JsonNode.Parse(second)!.AsObject();
            if(corruption=="invalid-phase") damaged[nameof(PcSave.Phase)]=999;
            else if(corruption=="null-card") damaged[nameof(PcSave.Hand)]!.AsArray()[0]=null;
            else damaged[nameof(PcSave.Hand)]=null;
            var invalid=damaged.ToJsonString();
            File.WriteAllText(store.LatestPath,invalid);nextBuild.LoadManagedSave();loads++;
            Check(nextBuild.session.Save()==second && nextBuild.notice.Contains("previous save"),
                "Invalid gameplay structure recovers the valid backup: "+corruption);
            Check(File.ReadAllText(store.LatestPath)==invalid && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup),
                "Recovery preserves original files: "+corruption);
            nextBuild.Save();saves++;
            Check(File.ReadAllText(store.LatestPath)==second && File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup),
                "Saving after validation recovery preserves the good backup: "+corruption);
        }
        var validBefore=File.ReadAllBytes(store.LatestPath);
        var validHand=nextBuild.session.State.Hand;
        nextBuild.session.State.Hand=[null!,..validHand.Skip(1)];
        nextBuild.Save();
        Check(nextBuild.paused && nextBuild.notice.StartsWith("Save failed") &&
            File.ReadAllBytes(store.LatestPath).SequenceEqual(validBefore) &&
            File.ReadAllBytes(store.PreviousPath).SequenceEqual(backup),
            "A malformed live hand cannot overwrite either valid managed save.");
        nextBuild.session.State.Hand=validHand;
        File.Delete(store.LatestPath); nextBuild.LoadManagedSave(); loads++;
        Check(nextBuild.session.Save()==second && nextBuild.notice.Contains("previous save"), "A missing latest save also recovers the retained previous save.");
        nextBuild.Save(); saves++;

        // Save from the exact native field Menu/Save handler, not a separate API.
        var fieldProfile=Path.Combine(output,"field-menu profile");
        using var fieldHost=new PcGameHost(content,"",saveDirectory:fieldProfile);
        fieldHost.title=false;fieldHost.session=PcSession.New(content,skipOpening:true);fieldHost.session.State.TestAssisted=true;
        fieldHost.OpenFieldCommandsFromInput();
        void Input(PcFieldMenuInput input)=>Check(fieldHost.UpdateOriginalFieldMenu(input),"Actual native field-menu handler owns the input.");
        Input(new(Up:true));Input(new(Confirm:true));
        Check(fieldHost.OriginalFieldMenuView.Page==PcFieldMenuPage.General,"The real G/Menu path opens General.");
        Input(new(Up:true));Check(fieldHost.OriginalFieldMenuView.Cursor==4,"The source menu selects Save.");
        var fieldBefore=fieldHost.session.Save();Input(new(Confirm:true));
        Check(fieldHost.slots is not null && !fieldHost.playerSaves.HasSave,"Menu Save waits for a slot.");
        fieldHost.HandleSlots(new(Confirm:true));saves++;
        Check(File.ReadAllText(fieldHost.playerSaves.LatestPath)==fieldBefore && fieldHost.SaveButtonLabel=="Saved", "Native Menu/Save creates the managed file directly and confirms success.");
        Check(fieldHost.OriginalFieldMenuActive && fieldHost.OriginalFieldMenuView.Cursor==4,"Saving retains the native field-menu draft.");
        var menuPixels=PcFieldMenuRenderer.Compose(fieldHost.session,PcFieldRenderer.RenderMenu(fieldHost.session),fieldHost.OriginalFieldMenuView,0);
        Feedback(fieldHost,menuPixels,"menu-save-confirmation");
        var savedDeadline=fieldHost.saveConfirmationUntil;
        Check(ReferenceEquals(menuPixels,fieldHost.ComposeSaveFeedback(menuPixels,savedDeadline)),"Save confirmation disappears at its wall-clock deadline without player input or gameplay ticks.");
        fieldHost.Save();saves++;
        Check(fieldHost.saveConfirmationUntil>savedDeadline,"Repeated Save refreshes the visible confirmation.");
        using(var held=new FileStream(fieldHost.playerSaves.LatestPath,FileMode.Open,FileAccess.Read,FileShare.None))fieldHost.Save();
        Check(ReferenceEquals(menuPixels,fieldHost.ComposeSaveFeedback(menuPixels)),"A refused save clears old success feedback instead of displaying a false confirmation.");
        fieldHost.paused=false;fieldHost.originalFieldMenu=null;fieldHost.session.CloseFieldCommands();
        fieldHost.session.State.Map=2;fieldHost.session.State.X=1200;fieldHost.session.State.Y=835;
        fieldHost.OpenFieldCommandsFromInput();Input(new(Up:true));Input(new(Confirm:true));Input(new(Up:true));
        Input(new(Confirm:true));
        Choose(fieldHost);
        fieldHost.HandleSlots(new(Right:true));
        Choose(fieldHost); saves++;
        var cavePixels=PcFieldMenuRenderer.Compose(fieldHost.session,PcFieldRenderer.RenderMenu(fieldHost.session),fieldHost.OriginalFieldMenuView,0);
        Feedback(fieldHost,cavePixels,"cave-save-confirmation");


        var battleProfile=Path.Combine(output,"battle profile");
        using var battleHost=new PcGameHost(content,"",saveDirectory:battleProfile);
        battleHost.title=false;battleHost.session=PcSession.New(content,skipOpening:true);battleHost.session.State.TestAssisted=true;battleHost.session.BeginBattle(8);
        battleHost.ResetOrders();battleHost.orders.Add(new(0,0,0,battleHost.session.BattleOrderTargets(0,0,0)[0]));battleHost.selectedCard=2;
        var battleBefore=battleHost.session.Save();battleHost.Save();saves++;
        Check(PcSaveFiles.Read(content,battleHost.playerSaves.LatestPath).Save()==battleBefore && battleHost.orders.Count==1 && battleHost.selectedCard==2,"Battle saving preserves the exact session and uncommitted card draft.");
        Feedback(battleHost,PcBattleUiRenderer.Render(battleHost.session,battleHost.OriginalBattleSelection()),"battle-save-confirmation");
        using var battleLoad=new PcGameHost(content,"",saveDirectory:battleProfile);battleLoad.LoadManagedSave();loads++;
        Check(battleLoad.session.Save()==battleBefore && !battleLoad.title && battleLoad.orders.SequenceEqual(battleHost.orders) && battleLoad.selectedCard==2,"Battle saves load canonically through the managed host path.");
        File.WriteAllText(battleHost.playerSaves.LatestPath,"broken");File.WriteAllText(battleHost.playerSaves.PreviousPath,"also broken");
        battleHost.LoadManagedSave();loads++;
        Check(battleHost.paused && battleHost.session.Save()==battleBefore && battleHost.orders.Count==1 && battleHost.selectedCard==2,"Both damaged saves leave current gameplay and UI drafts intact.");

        // Exercise the same picker used by F5, F9 and Menu/Save.
        void Choose(PcGameHost owner) => owner.HandleSlots(new(Confirm:true));
        var fieldSlot = fieldHost.playerSaves.Slot(2);
        var cave = fieldHost.session.Save();
        fieldHost.OpenSlots(saving:true);
        fieldHost.HandleSlots(new(Down:true));
        Choose(fieldHost); saves++;
        Check(fieldHost.slots is null && fieldSlot.Read(content,out _).Save()==cave,
            "Choosing an empty slot writes only that slot.");
        fieldHost.session.State.Zeni++;
        var changed = fieldHost.session.Save();
        fieldHost.OpenSlots(saving:true);
        Choose(fieldHost);
        Check(fieldHost.slots is { Cursor:1, Confirming:true, Accept:false }, "Overwriting defaults to Cancel.");
        using (var picture = StudioUi.BitmapOf(fieldHost.SlotPicture(),256,239))
            picture.Save(Path.Combine(output,"overwrite.png"));
        Choose(fieldHost);
        fieldHost.HandleSlots(new(Cancel:true));
        Check(!File.Exists(fieldSlot.PreviousPath) && fieldSlot.Read(content,out _).Save()==cave &&
            fieldHost.session.Save()==changed,"Cancellation preserves both the save and the running session.");
        fieldHost.OpenSlots(saving:true);
        Choose(fieldHost);
        fieldHost.HandleSlots(new(Right:true));
        Choose(fieldHost); saves++;
        Check(File.ReadAllText(fieldSlot.PreviousPath)==cave && File.ReadAllText(fieldSlot.LatestPath)==changed &&
            File.ReadAllText(fieldHost.playerSaves.LatestPath)==cave && File.ReadAllText(fieldHost.playerSaves.PreviousPath)==fieldBefore,
            "Each slot rotates an independent backup.");
        File.WriteAllText(fieldSlot.LatestPath,"broken");
        fieldHost.Load();
        Check(fieldHost.slots!.Entries[1].Row.Status=="Backup","The picker identifies a recovered save.");
        using (var picture = StudioUi.BitmapOf(fieldHost.SlotPicture(),256,239))
            picture.Save(Path.Combine(output,"slots.png"));
        Choose(fieldHost);
        Choose(fieldHost);
        Check(fieldHost.session.Save()==changed && fieldHost.slots is { Confirming:false },
            "An in-game load protects unsaved progress.");
        Choose(fieldHost);
        fieldHost.HandleSlots(new(Right:true));
        Choose(fieldHost); loads++;
        Check(fieldHost.paused && fieldHost.session.Save()==cave && fieldHost.notice.Contains("previous save"),
            "The selected slot's own backup loads.");
        battleHost.OpenSlots(saving:true);
        battleHost.HandleSlots(new(Up:true));
        Choose(battleHost); saves++;
        using var resume = new PcGameHost(content,"",saveDirectory:battleProfile);
        resume.Load();
        Check(resume.slots is { Cursor:4 } && resume.slots.Entries[0].Row.Summary=="Unreadable",
            "The newest valid slot is highlighted after restart.");
        resume.HandleSlots(new(Down:true)); Choose(resume);
        resume.HandleSlots(new(Down:true)); Choose(resume);
        Check(resume.title && resume.slots is { Cursor:1 }, "Empty and damaged slots cannot replace a game.");
        resume.HandleSlots(new(Up:true)); resume.HandleSlots(new(Up:true)); Choose(resume); loads++;
        Check(!resume.title && resume.session.Save()==battleBefore && resume.orders.SequenceEqual(battleHost.orders)
            && resume.selectedCard==2, "Slot 5 restores the complete battle draft independently.");

        var exports=Path.Combine(output,"existing-named-save.json"); host.SaveToFile(exports);var exported=File.ReadAllBytes(exports);
        host.InstallLoadedSession(PcSaveFiles.Read(content,exports));host.Save();saves++;
        Check(File.ReadAllBytes(exports).SequenceEqual(exported),"Imported/named saves are never overwritten by the managed Save button.");
        Check(PcSaveFiles.Read(content,store.LatestPath).Save()==host.session.Save(),"An existing manually named save can continue in the managed slot.");
        var barrier=Path.Combine(output,"folder-is-a-file");File.WriteAllText(barrier,"keep");
        using var denied=new PcGameHost(content,"",saveDirectory:barrier);denied.title=false;var deniedBefore=denied.session.Save();denied.Save();
        Check(denied.paused && denied.session.Save()==deniedBefore && File.ReadAllText(barrier)=="keep","A blocked automatic folder preserves the running game and existing file.");
        Check(!host.opened&&!host.soundDevice&&!fieldHost.opened&&!fieldHost.soundDevice&&!battleHost.opened&&!battleHost.soundDevice,"No window or audio device was opened.");
        void Feedback(PcGameHost current,byte[] pixels,string name)
        {
            var before=current.session.Save();var source=pixels.ToArray();
            var displayed=current.ComposeSaveFeedback(pixels,current.saveConfirmationUntil.AddSeconds(-1));
            Check(!displayed.SequenceEqual(pixels),"Successful Save visibly changes the actual game viewport.");
            Check(pixels.SequenceEqual(source)&&current.session.Save()==before,"Drawing save confirmation preserves the source frame and every saved game value.");
            for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                if(x<56||x>=200||y<63||y>=103)
                    if(!pixels.AsSpan((y*256+x)*4,4).SequenceEqual(displayed.AsSpan((y*256+x)*4,4)))
                        throw new InvalidDataException("Save confirmation overwrote pixels outside its framed message.");
            Check(true,"The popup leaves menus,portraits and surrounding gameplay pixels intact.");
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),displayed);
        }
        return new{Passed=true,Slots=PcPlayerSaveStore.SlotCount,Checks=checks,SuccessfulSaves=saves,Loads=loads,ActualNativeMenuSave=true,InViewportSaveConfirmation=true,TransientUiExcludedFromSave=true,DefaultSaveHasNoDialog=true,PreviousSaveRotation=true,CorruptSaveRecovery=true,FailedSavesAndLoadsPreserveProgress=true,OldNamedSavesPreserved=true,AcrossBuildDirectories=true,PlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,AssistedFixtures=true};
    }
}
