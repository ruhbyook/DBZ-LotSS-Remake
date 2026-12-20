using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void VerifyWorkspace(Action<bool,string> check)
    {
        int height=canvas.Height;
        check(height>=250,"Compact event view leaves too little room to paint.");
        var fold=script.Parent!.Controls.OfType<Button>().Single();
        InvokeOnClick(fold,EventArgs.Empty);
        check(canvas.Height>height+100 && collapsed,"Folding the steps failed to expand the map.");
        InvokeOnClick(fold,EventArgs.Empty);
        check(!collapsed && canvas.Height==height,"Expanding the steps changed the workspace.");
        using var flag=FlagBox(null,true);
        check(Flag(flag)==null && flag.Text=="None","Missing campaign flag must remain unset.");
        flag.SelectedItem="Disable contact";
        check(Flag(flag)==254,"Contact disabled must round-trip.");
        flag.SelectedIndex=256;
        check(Flag(flag)==255,"Highest campaign flag was lost.");
    }

    internal void VerifyChapter(string output,string path,Action<bool,string> check,Action<string> capture)
    {
        int initial=cursor;
        Navigate("Campaign 0");
        var data=content.CampaignData;
        var town=PcModMap.Create("town",Field!,false,1032,1368);
        var ally=cast.First(c=>c.Levels.Any(l=>l.Level==1) && c.Portrait!=null);
        var card=new PcModCard(128,"Tonic",295,17,9,2,data.FieldMenuArtwork!.BattleItems!.Items[4].Portrait.Pixels);
        StoreCards([card]);
        check(CardsForProject().Any(i=>i.Id==128),"Custom card missing.");
        var art=data.Rooms.Single(r=>r.Door==7).Npcs.First(n=>n.Image!=null).Image!;
        var boss=new PcModBoss([new(2,"You are too late!",new(null,ally.Id),new(4)),new(3,"Give up!",null,null)],"retreat",4);
        PcModStoryStep[] sequence=[
            new(["Take this."]){Reward=new(1,1,128,45,20,"missing"),Join=new(10,3,1),Permanent=true},
            new(["Ready?"],Opponent:ally.Id,Level:1){Boss=boss,Next="won"},
            new(["Retreat!"]){Label="retreat",SetFlag="escaped",Next="end"},
            new(["Try again."]){Label="missing",SetFlag="missing",Next="end"},
            new(["Well done."]){Label="won",SetFlag="won"}];
        var previewGroup=new PcModFormation(1,[new(null,ally.Id,1),new(4)]);
        check(BattleName(sequence[1] with {Boss=boss with {Opening=previewGroup}})==
            $"{ally.Name} L1 + {data.Actor(4).Name}","Step preview ignored the opening lineup.");
        var trainer=new PcModFieldEvent("trainer",0,104,88,art,sequence){Location="town",Repeat=true};
        var shop=new PcModFieldEvent("dealer",0,72,88,art,[]){Location="town",Repeat=true,Shop=[new(128,290,31)]};
        inspectChapter=_=>DialogResult.OK;
        try { MakeHero(); }
        finally { inspectChapter=null; }
        check(story.Heroes.Single().Levels.Length>3,"Playable fighter growth was not copied.");
        var levels=story.Heroes.Single().Levels;
        var gift=new PcModFieldEvent("gift",0,136,88,art,[new(["A gift!"]){Reward=new(null,null,128,45,20,"end")}]){Location="town"};
        Commit(story with {Maps=[town],Field=[trainer,shop,gift],Heroes=[new(128,ally.Name,levels,0,ally.Id)],
            Drops=[new(null,ally.Id,[new(128,100)])],
            AfterNamek=[new(["A new threat."]){Travel="town",Chapter="new-earth",Join=new(10,128,1),Permanent=true},
                new(["Ready to go."]){Transform=new(0,57),Permanent=true},new(["Wait here."]){Leave=2,Permanent=true}]});
        var sheetPath=Path.Combine(output,"environment.png");
        var raw=town.Render(content,32,32);
        PcModTools.WritePng(sheetPath,raw,32,32);
        var sheetData=ImportTiles(sheetPath);
        var island=town with {Id="island",Tileset=sheetData,Tiles=Enumerable.Range(0,240).Select(i=>i/16%2*2+i%2).ToArray()};
        check(raw.SequenceEqual(island.Render(content,32,32)),"PNG tile layout changed.");
        var change=new PcModForm(0,57){SpriteCurve=128,Hp=45,Ki=30,Bp=500,MinLevel=4,Failure="weak"};
        var shrine=new PcModFieldEvent("shrine",0,72,88,art,[
            new(["Ready!"]){Transform=change,Film="rise",Next="end"},
            new(["Train more."]){Label="weak",SetFlag="weak"}]){Location="island",Repeat=true};
        var coach=new PcModFieldEvent("coach",0,120,88,art,[]){Location="island",Repeat=true,Training=new(8,3)};
        var entry=new PcModFieldEvent("ferry",0,168,88,art,[new(["Sail!"]){Travel="island"}]){Location="town",Repeat=true};
        Commit(story with {Maps=[town,island],Field=[..story.Field,shrine,coach,entry],
            Films=[new("rise",[new("island",10,[])])],
            Audio=[new("Map / island","music-0-04","menu-open"),new("Event battle / trainer","music-2-04",null),
                new("Film / rise","music-2-05","training-impact-1C")]});
        var diagnostics=Inspect(story);
        check(diagnostics.Any(d=>d.Target=="island" && d.Reason.Contains("return")),"Missing trap warning.");
        var blocked=island.Blocked.ToArray();
        for(int i=0;i<island.Width;i++)blocked[island.Width*6+i]=true;
        var divided=Inspect(story with {Maps=[town,island with {Blocked=blocked}]});
        check(divided.Any(d=>d.Target=="@coach"),"Trainer behind walls went undetected.");
        var unreachable=Inspect(story with {Field=[coach,shrine with {IfFlag="never"}],AfterNamek=[]});
        check(unreachable.Any(d=>d.Target=="@coach") && unreachable.Any(d=>d.Reason.Contains("never")),"Unreachable event or missing flag not detected.");
        var cycle=Inspect(story with {Field=[trainer with {IfFlag="won"}]});
        check(cycle.Any(d=>d.Reason.Contains("flag won")),"Self-locked quest not detected.");
        // A generated tone exercises the actual importer without an audio device.
        var tone=Path.Combine(output,"test-tone.wav");
        using(var writer=new BinaryWriter(File.Create(tone)))
        {
            writer.Write(PcModSample.Header(3200*4));
            for(int i=0;i<3200;i++)
            {
                short value=(short)(8000*Math.Sin(i*Math.PI/40));
                writer.Write(value);
                writer.Write(value);
            }
        }
        var song=PcAudioImport.Decode(tone,true);
        var fx=PcAudioImport.Decode(tone,false);
        check(song.Sample.Hash==fx.Sample.Hash && song.Sample.Id!=fx.Sample.Id,"Music and effect identity.");
        var assignments=story.Audio!.Where(a=>a.Target!="Map / island").ToList();
        assignments.Add(new("Map / island",song.Sample.Id,fx.Sample.Id));
        SaveAudio(assignments,[song.Sample,fx.Sample],new(){{song.Sample.Id,song},{fx.Sample.Id,fx}});
        Undo(false);
        check(story.Samples==null,"Audio undo failed.");
        Undo(true);
        check(story.Samples?.Length==2,"Audio redo failed.");
        RefreshMaps("town");
        Navigate("@trainer");
        capture("chapter");
        PcModTrial? selection=null;
        string screenshot="story";
        inspectChapter=dialog=>{
            void Prepare(Control c)
            {
                _=c.Handle;
                foreach(Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(dialog);
            using var bmp=new Bitmap(dialog.Width,dialog.Height);
            dialog.DrawToBitmap(bmp,new(Point.Empty,dialog.Size));
            bmp.Save(Path.Combine(output,screenshot+".png"));
            return screenshot=="test-here" ? DialogResult.OK : DialogResult.Cancel;
        };
        try
        {
            StoryOverview();
            screenshot="cards";ItemCards();
            screenshot="boss-step";steps.SelectedIndex=1;EditStep(false);
            screenshot="test-here";selection=ChooseTrial();
            var again=ChooseTrial(selection! with {Party=[new(0,0,5)],Zeni=99,Flags=["won"],Bag=[1]});
            check(again is {Zeni:99, Party:[{Level:5}], Flags:["won"], Bag:[1], Battle:false},
                "Test here forgot the last party or replaced the selected event.");
            Navigate("@shrine");
            screenshot="world";capture("world");
            screenshot="audio";EditSound();
            screenshot="campaign-tools";CampaignTools();
            screenshot="team-end";EditBeat(null,new(["Test"]));
            screenshot="start";Opening();
            screenshot="world-state";WorldState();
            screenshot="skin";FieldSprites();
            screenshot="growth-editor";EditGrowth(PartyChoices().First());
            screenshot="abilities";Techniques();
            screenshot="tactics";Strategies();
            screenshot="lessons";Lessons();
            screenshot="passive";Abilities();
            screenshot="arena";Arena();
            screenshot="flowchart";Flowchart("trainer");
            screenshot="templates";Templates();
            screenshot="references";Dependencies();
            using var ruleOwner=new Form();
            screenshot="rules";Rules(ruleOwner,null,["end"]);
            screenshot="tileset";EditTiles();
            screenshot="form";FormAction(FindForm()!,shrine.Steps[0],["weak","end"]);
            screenshot="diagnostics";Diagnostics();
            Navigate("@coach");
            screenshot="training";EditTraining();
        }
        finally { inspectChapter=null; }
        SaveChanges();
        VerifySaga(output,path,check,fx.Sample.Id);
        var zip=Path.Combine(output,"chapter.zip");
        library.Export(root,zip);
        var library2=new PcModLibrary(Path.Combine(output,"chapter-import"),data);
        var folder=library2.DirectoryFor(library2.Install(zip));
        using var test=Program.LoadGameContent(path);
        test.ApplyMod(folder,PcModTools.ReadPng);
        var trial=new PcModTrial(0,null,"town",104,104,"trainer",0,false,[new(0,0,5),new(1,2,5)],[],[1],500);
        PcSession Start(PcModTrial t)=>PcSession.StartTrial(test,t);
        PcSession Reload(PcSession g)=>PcSession.Restore(test,g.Save());
        check(selection is {Location:"town", Event:"trainer",Battle:false} &&
            Reload(Start(selection)).HasModFlag("missing"),"Test here did not start the selected event.");
        var islandTrial=trial with {Location="island",Event=null,X=120,Y=104};
        var baseline=Reload(Start(islandTrial));
        check(baseline.ProjectSound()?.Effect==fx.Sample.Id && baseline.ProjectSound()?.Music==song.Sample.Id,
            "The installed map lost its audio.");
        var bank=PcGameHost.LoadAudioBank(test,Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,"audio.pcaudio"),true);
        var mixer=new PcAudioMixer(bank){Realtime=true};
        mixer.SetMusic(song.Sample.Id);
        short[] samples=new short[6400];
        mixer.Mix(samples);
        check(samples.Any(x=>x!=0) && bank.Checksum(song.Sample.Id)==song.Sample.Hash,"Imported music was silent.");
        short[] repeated=new short[6400];
        mixer.Mix(repeated);
        check(samples.SequenceEqual(repeated),"Imported music did not loop cleanly.");
        check(mixer.PlayEffect(fx.Sample.Id),"Imported effect could not play.");
        mixer.Mix(new short[128]);
        var resumed=new PcAudioMixer(bank);
        resumed.RestorePlayback(mixer.CapturePlayback());
        mixer.Mix(samples);
        resumed.Mix(repeated);
        check(samples.SequenceEqual(repeated) && resumed.EffectVoices==0 && resumed.Music==song.Sample.Id,
            "Imported one-shot or music playback failed to resume.");
        var installedSound=PcModFiles.FileIn(folder,song.Sample.File);
        using(var changed=File.OpenWrite(installedSound)){changed.Position=100;changed.WriteByte((byte)(song.WaveBytes[100]^1));}
        bool rejected=false;
        try { library2.Validate(folder); } catch(InvalidDataException){ rejected=true; }
        check(rejected,"Corrupt mod audio was accepted.");
        File.WriteAllBytes(installedSound,song.WaveBytes);
        var player=baseline.State.Party[0];
        var transformed=Reload(Start(islandTrial with {Event="shrine"}));
        var enhanced=transformed.State.Party[0];
        check(transformed.ProjectSound()?.Music=="music-2-05" && enhanced.MaxHp==player.MaxHp+45 &&
            enhanced.MaxKi==player.MaxKi+30 && enhanced.Bp==player.Bp+500 && enhanced.ActiveForm?.SpriteCurve==128,"Form or film music failed.");
        for(int i=0;i<20 && transformed.ModFilmActive;i++)transformed.TickModFilm();
        transformed.AdvanceDialogue();
        check(Reload(transformed).State.Party[0].Bp==player.Bp && transformed.State.Party[0].ActiveForm==null,"Temporary bonuses stuck.");
        check(Start(islandTrial with {Event="shrine",Party=[new(0,0,1)]}).HasModFlag("weak"),"Form requirement ignored.");
        PcSession Course()
        {
            var training=Reload(Start(islandTrial with {Event="coach"}));
            for(int i=0;i<10 && training.State.Dialogue?.Choice==null;i++)training.AdvanceDialogue();
            training.ChooseDialogue(0);
            return Reload(training);
        }
        var contact=Start(islandTrial);
        contact.State.Facing=1;contact.Talk();
        check(Reload(contact).State.Story?.OptionalTraining?.Trainer=="coach","Talking to the trainer failed.");
        var bounty=Course();
        bounty.ChooseOptionalTraining(0);
        for(int i=0;i<10 && bounty.State.Dialogue?.Choice==null;i++)bounty.AdvanceDialogue();
        bounty.ChooseDialogue(0);
        check(Reload(bounty).InBountyCourse && bounty.State.TrainingAllowance!.Remaining==2,"Bounty course failed.");
        bounty.State.Phase=PcPhase.Victory;
        foreach(var foe in bounty.State.Battle!.Enemies)foe.Hp=0;
        bounty.CompleteVictory();
        bounty=Reload(bounty);
        for(int i=0;i<10 && bounty.State.Dialogue?.Choice==null;i++)bounty.AdvanceDialogue();
        bounty.ChooseDialogue(1);
        for(int i=0;i<10 && bounty.State.Dialogue!=null;i++)bounty.AdvanceDialogue();
        check(Reload(bounty).State.CourseUses?["coach"]==1 && bounty.State.Map==baseline.State.Map && bounty.State.Zeni>500,"Failed to cash out a bounty.");
        var drill=Course();
        drill.ChooseOptionalTraining(1);
        drill.ChooseKiActor(0);
        drill=Reload(drill);
        for(int i=0;i<5;i++)drill.ConfirmKiTraining();
        for(int i=0;i<300;i++)drill.TickKiTraining(i%2==0);
        drill.ConfirmKiTraining();drill.ConfirmKiTraining();
        check(Reload(drill).State.CourseUses?["coach"]==1 && drill.State.ModLocation?.Id=="island" &&
            drill.State.X==120 && drill.State.Y==104,"KI training did not return to the trainer.");
        var game=Start(trial with {Event=PcModStoryBook.Ending,Location=null,X=1032,Y=1368});
        for(int i=0;i<6 && game.State.Dialogue!=null;i++){game=Reload(game);game.AdvanceDialogue();}
        check(game.State.ModChapter=="new-earth" && game.State.ModLocation?.Id=="town" && game.State.Party.Any(p=>p.Curve==128)
            && game.State.Party[0].Id==57 && game.State.ModReserve?.Single().Curve==2,"Postgame party changes failed.");
        game=Start(trial with {Bag=[]});
        check(game.HasModFlag("missing") && game.State.Party.Count==2 && game.State.Zeni==500,"Quest condition partially applied.");
        game=Start(trial with {Event="gift",Bag=Enumerable.Repeat(1,24).ToArray()});
        check(!game.State.StoryFlags.Contains("mod-event:gift") && game.State.ModEvent==null &&
            game.State.Inventory.Count==24 && game.State.Zeni==500,"Full bag consumed a one-time gift.");
        var baseGame=Start(trial with {Event=null});
        var xp=baseGame.State.Party[0].Experience;
        game=Reload(Start(trial));
        check(game.State.Party.Count==3 && game.State.Inventory.Single().Id==128 && game.State.Zeni==545 &&
            game.State.Party[0].Experience==xp+20,"Reward missing or duplicated.");
        game=Start(trial with {Event="dealer",Bag=[]});
        game.ConfirmShop();game.ConfirmShop();
        check(Reload(game).State.Zeni==210 && game.State.Inventory.Single().Id==128,"Custom card purchase failed.");
        game=Start(trial with {Event=null,Bag=[128]});
        var view=new PcFieldMenuView(PcFieldMenuPage.Items);
        PcModTools.WritePng(Path.Combine(output,"card.png"),PcFieldMenuRenderer.Compose(game,PcFieldRenderer.Render(game,256,239),view,0),256,239);
        var p=game.State.Party[0];p.Hp-=20;p.Ki-=10;
        int goal=p.Hp+17,ki=p.Ki+9;
        game.BeginFieldRecovery(0,0);
        game=Reload(game);
        for(int i=0;i<300 && game.State.Story!=null;i++)game.TickStory();
        check(game.State.Inventory.Count==0 && game.State.Party[0].Hp==goal && game.State.Party[0].Ki==ki,"Field recovery incorrect.");
        game=Start(trial with {Battle=true,Step=1,Bag=[128]});
        check(game.ProjectSound()?.Music=="music-2-04","No boss music.");
        game.State.Party[0].Hp-=20;
        check(game.BattleItemTargets(0).Contains(0),"Battle card missing.");
        game.BeginBattleRecovery(0,0);
        game=Reload(game);
        for(int i=0;i<600 && game.BattleRecoveryActive;i++)game.TickBattleRecovery(true);
        check(!game.BattleRecoveryActive && game.State.Inventory.Count==0 && game.State.Party[0].Hp==game.State.Party[0].MaxHp-3,"Battle recovery failed.");
        game.State.Battle!.Round=2;
        game=Reload(game);
        check(game.ModBattlePage!=null,"Missing phase dialogue.");
        var ui=new PcBattleUiSelection(PcBattleUiMode.Commands,0,0,0,0,0,[]);
        PcModTools.WritePng(Path.Combine(output,"phase.png"),PcDialogueRenderer.ComposePage(game,
            PcBattleUiRenderer.Render(game,ui),game.ModBattlePage!,displayFrame:0,revealing:false,continuation:true),256,239);
        game.AdvanceModBattle();
        game=Reload(game);
        check(game.State.Battle!.Enemies.Count==2 && game.State.Battle.Enemies[0].ZoneEnemy==ally.Id &&
            game.ModBattlePage==null,"Phase replayed on reload.");
        PcModTools.WritePng(Path.Combine(output,"phase-team.png"),PcBattleUiRenderer.Render(game,ui),256,239);
        var automatic=Reload(game);
        automatic.CommitAutomaticRound();
        var round=automatic.State.Battle!;
        for(int i=0;i<1000 && round.EventCursor<round.Events.Count;i++)automatic.AdvanceEvent();
        check(round.EventCursor==round.Events.Count && Reload(automatic).State.Battle!=null,"Reinforcement round failed.");
        game.State.Battle.Round=3;game.AdvanceModBattle();
        game.State.Battle.Round=4;game.AdvanceModBattle();
        check(Reload(game).HasModFlag("escaped") && game.State.Battle==null,"Loss did not continue.");
        game=Start(trial with {Battle=true,Step=1});
        game.State.Phase=PcPhase.Defeat;
        foreach(var f in game.State.Party)f.Hp=0;
        game.AdvanceModBattle();
        check(Reload(game).State.Party[0].Hp==1 && game.HasModFlag("escaped"),"Defeat did not recover.");
        game=Start(trial with {Battle=true,Step=1});
        game.State.Phase=PcPhase.Victory;
        foreach(var f in game.State.Battle!.Enemies)f.Hp=0;
        game.CompleteVictory();
        while(game.State.Battle?.RewardReceipt!=null)game.AdvanceEvent();
        check(Reload(game).HasModFlag("won") && game.State.Inventory.Any(i=>i.Id==128),"Win or drop failed.");
        var large=story with {
            Maps=[..story.Maps,..Enumerable.Range(0,140).Select(i=>island with {Id="place-"+i,
                Tileset=i<4 ? new byte[1024*1024] : sheetData})],
            Field=[..story.Field,..Enumerable.Range(0,140).Select(i=>coach with {Id="coach-"+i,Location="place-"+i})]};
        var maximum=story with {
            Maps=Enumerable.Range(0,PcModStoryBook.MapLimit).Select(i=>town with {Id="world-"+i}).ToArray(),
            Field=Enumerable.Range(0,PcModStoryBook.FieldLimit).Select(i=>coach with {
                Id="dojo-"+i,Location="world-"+(i/4),X=40+i%4*32}).ToArray(),
            AfterNamek=[],Films=[],Audio=null,Samples=null};
        check(PcModStoryBook.Compile(data,maximum).Npcs.Count==4096,"Large campaign limit check failed.");
        library.SaveStory(root,file,large);
        var big=Path.Combine(output,"large.zip");
        library.Export(root,big);
        var library3=new PcModLibrary(Path.Combine(output,"large-import"),data);
        var largeDir=library3.DirectoryFor(library3.Install(big));
        var imported=PcModFiles.Read<PcModStory>(largeDir,file);
        check(imported.Maps.Length==142 && imported.Field.Length>140 && new FileInfo(Path.Combine(largeDir,file)).Length>4194304,
            "Large project did not survive reinstallation.");
        library.SaveStory(root,file,story);
        while(cursor>initial)Undo(false);
        SaveChanges();
        Navigate("Campaign 0");
    }
}
