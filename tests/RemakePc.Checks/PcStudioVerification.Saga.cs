using DbzLotss.RemakeRuntime;
using System.Drawing;
using System.Windows.Forms;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void VerifySaga(string output,string path,Action<bool,string> check,string sound)
    {
        var ally=story.Heroes.Single();
        var last=ally.Levels.Last();
        var growth=new PcGrowth(128,[..ally.Levels,last with {Level=last.Level+1,Experience=last.Experience+1000,Hp=800}]);
        var skin=Enumerable.Repeat((byte)255,49152).ToArray();
        var saga=new PcSaga{
            Opening=new("town","arrival",[new(0,0,3)]),
            Growth=[growth,growth with {Curve=0}],
            Skins=[new(0,skin)],
            Worlds=[new("town","ruins","island")],
            Lessons=[new(128,"pulse-shot",3)],
            Skills=[new("rush","Drain KI",50)],
            Strategies=[new("scout","Character",0,100,"rush",10,true)]};
        var phase=new PcModPhase(2,"A new form!",null,null){When=new("Boss HP %",50,null)};
        var start=new PcModFieldEvent("arrival",0,136,104,story.Field[0].Image,[
            new(["We meet again."]){Beat=new(null,"Three years later",false,[],null)},
            new(["The city!"]){Beat=new([new(10,128,2)],null,false,[],null),SetFlag="ruins"},
            new(["Back together."]){Beat=new([new(0,0,1),new(10,128,1)],null,false,[],null)},
            new(["We won."]){Beat=new(null,null,true,["The end","Credits"],"island")}]){Location="town"};
        var fight=start with {Id="test-boss",X=168,Y=104,Steps=[
            new(["Fight!"],Opponent:"scout",Level:1){Boss=new([phase],null,0)},new(["Victory!"])]};
        var cut=story.Films[0].Shots[0] with {Actors=[new(["story/departure/pod"],32,110,48,120)],Stage=new(new byte[256*239*4],Enumerable.Repeat((byte)255,128*128*4).ToArray(),2,3,sound)};
        var award=start with {Id="graduate",X=200,Y=104,Steps=[
            new(["Well done!"]){Reward=new(null,null,null,0,1000,null)}]};
        var branching=start with {Id="crossroad",X=48,Y=104,Route=new("Loop",60,0,[new(16,0)]),Steps=[
            new(["Pick a path."]){Sequence=new([new("Add","days",3),new("Start timer","clock",2)],null,
                [new("Rest","end"),new("Wait","end"),new("Train","train")])},
            new(["Train."]){Label="train",Sequence=new([new("Timer running","clock",0),new("At least","days",2),new("Train","0",1000)],"end",[])},
            new(["Merge."]){Action=new("Fuse",null,0,128,50,null)}]};
        var gauntlet=fight with {Id="gauntlet",X=72,Y=104,Steps=[
            new(["Begin!"],Opponent:"scout",Level:1){Boss=new([
                new(2,"Help!",null,null){Optional=true,Action=new("Join",new(10,128,3),0,0,0,null)},
                new(3,"Change!",null,null){Action=new("Transform",null,0,0,0,new(0,0){Bp=40000000,SpriteCurve=128})},
                new(4,"Absorb!",null,null){Action=new("Absorb",null,128,0,50,null)}
            ],"end",0){Goal=new("Survive",4,0)}},new(["Safe!"])]};
        var deadline=fight with {Id="deadline",X=88,Y=104,Steps=[
            new(["Hurry!"],Opponent:"scout",Level:1){Boss=new([],"lost",0){Goal=new("Deadline",1,0)}},
            new(["Time up!"]){Label="lost"}]};
        saga=saga with {Templates=new(){["branch"]=branching.Steps},Abilities=[new("",0,true,"KI",20,50,5){Defense=6}],Arenas=[new("town",Enumerable.Repeat((byte)77,172032).ToArray())]};
        var stock=PcModStoryBook.AvailableEncounters(content.CampaignData).First(g=>g.Id==0).Slots.OfType<int>().First();
        var mixed=fight with {Id="mixed",X=120,Y=104,Steps=[
            new(["Opening."],Opponent:"scout",Level:1){
                Sequence=new([new("Start quest","watch",0),new("Apply status","slow",0)],null,[]),
                Boss=new([new(2,"A change!",null,null){Effects=new(2,null,50,story.Films[0].Id,"joined")}],null,0)
                    {Opening=new(1,[new(null,"scout",1),new(stock)])}},
            new(["Done."]){Sequence=new([new("Finish quest","watch",0)],null,[])}]};
        var recovery=start with {Id="recovery",X=184,Y=104,Steps=[
            new(["A hard fight."]){EventSprite=PcModStoryStep.HideEventSprite},
            new(["Rest."]){Sequence=new([new("Rest","Party",0)],null,[])},
            new(["Recover."]){Sequence=new([new("Recover","128",0)],null,[])}]};
        var lastStand=fight with {Id="last-stand",X=152,Y=104,Steps=[
            new(["Fight!"],Opponent:"scout",Level:1){Boss=new([
                new(2,"Wait!",new(null,"scout",1),null){When=new("Fatal hit",1,null),Effects=new(0,"graduate",20,null,"held",new(stock))}
            ],null,0)},new(["Victory!"])]};
        saga=saga with {Conditions=[new("slow",3,1,1,25,false,130,null)],
            Quests=[new("watch","Stand watch",["Reach the gate"],true)],
            Worlds=[..saga.Worlds,new("town","future","island"){Independent=true}]};
        var project=story with {Saga=saga,Field=[..story.Field,start,fight,award,branching,gauntlet,deadline,mixed,lastStand,recovery],
            Cards=[..story.Cards!,new(129,"Key",0,0,0,2),new(130,"Cure",1,0,0,2){UseFlag="cured"},
                new(131,"Elixir",20,50,25,2){Percent=true}],
            Films=[story.Films[0] with {Shots=[cut]}]};
        var linked=ReplaceFilmLinks(project,project.Films[0].Id,"replacement");
        check(linked.Field.Any(e=>e.Steps.Any(s=>s.Film=="replacement")) &&
            !project.Field.Any(e=>e.Steps.Any(s=>s.Film=="replacement")),"Replacing film links changed the source.");
        library.SaveStory(root,file,project);
        var plan=PcModFiles.Prepare(content.CampaignData,root,PcModTools.ReadPng);
        using(var previewFilm=new PcFilmPreview(root,library,plan,content))
            previewFilm.EditTimeline(form=>{
                void Ready(Control c){_=c.Handle;foreach(Control item in c.Controls)Ready(item);c.PerformLayout();}
                Ready(form);
                using var bmp=new Bitmap(form.Width,form.Height);
                form.DrawToBitmap(bmp,new(Point.Empty,form.Size));
                bmp.Save(Path.Combine(output,"timeline.png"));
            });
        var zip=Path.Combine(output,"saga.zip");
        library.Export(root,zip);
        var other=new PcModLibrary(Path.Combine(output,"saga-import"),content.CampaignData);
        var dir=other.DirectoryFor(other.Install(zip));
        library.SaveStory(root,file,story);
        using var test=Program.LoadGameContent(path);
        test.ApplyMod(dir,PcModTools.ReadPng);
        PcSession Reload(PcSession s)=>PcSession.Restore(test,s.Save());
        var game=Reload(PcSession.New(test));
        check(game.State.ModLocation?.Id=="town" && game.State.Party.Single().Level==3 && game.State.ModEvent?.Id=="arrival","Opening failed.");
        game.State.Party[0].Hp=23;
        var stage = new PcStage(new byte[256 * 239 * 4], null, 0, 0, null);
        var ray = new PcModTrack(["story/departure/pod"], 15, 82, 231, 82) { Beam = true };
        var beamCut = new PcModCut("town", 3, [ray]) { Stage = stage };
        byte[] BeamFrame(PcModTrack actor, int frame) => game.PreviewCut(test.ModStory!, project.Films[0], 0,
            beamCut with { Actors = [actor] }, frame);
        check(BeamFrame(ray, 0).All(b => b == 0), "Beam appeared before the tip moved.");
        int BeamColumns(PcModTrack track, int frame)
        {
            var pixels = BeamFrame(track, frame);
            return Enumerable.Range(0, 256).Count(x => Enumerable.Range(0, 239).Any(y => pixels[(256*y+x)*4+3] != 0));
        }
        check(BeamColumns(ray, 1) > 0 && BeamColumns(ray, 2) > BeamColumns(ray, 1), "Cutscene beam did not grow.");
        check(BeamColumns(ray with { X = 231, ToX = 15, ToY = 157 }, 2) > 0, "Leftward diagonal beam disappeared.");
        var town=PcFieldRenderer.Render(game,256,239);
        PcModTools.WritePng(Path.Combine(output,"saga-start.png"),town,256,239);
        game.AdvanceDialogue();game.AdvanceDialogue();
        game=Reload(game);
        check(game.State.Party.Single().Curve==128 && game.State.ModReserve?.Single().Hp==23 && game.HasModFlag("ruins"),"Team switch failed.");
        game.AdvanceDialogue();game=Reload(game);
        check(game.State.Party.Count==2 && game.State.Party[0].Hp==23 && game.State.Party[1].Level==2,"Reunited team lost progress.");
        var changed=PcFieldRenderer.Render(game,256,239);
        check(!town.SequenceEqual(changed),"World state did not update.");
        game.AdvanceDialogue();
        check(!game.HasModFlag("campaign-complete"),"Skipped credits.");
        for(int i=0;i<5 && game.State.Dialogue!=null;i++)game.AdvanceDialogue();
        check(Reload(game).State.ModLocation?.Id=="island" && game.HasModFlag("campaign-complete"),"Ending did not enter free play.");
        var setup=new PcModTrial(0,null,"town",104,104,null,0,false,[new(0,0,last.Level),new(10,128,last.Level)],[],[129,130],50);
        check(PcModFiles.Read<PcModStory>(dir,file).Saga!.Abilities.Single().Defense==6,"Defense override was lost on export.");
        // This fixture's leader is a solid white 32x32 square. Look for an
        // NPC within its footprint while varying just the depth or altitude.
        var depth=PcSession.StartTrial(test,setup);
        bool Overlap(int offset, bool flying)
        {
            depth.State.X = start.X;
            depth.State.Y = start.Y + offset;
            depth.State.Flying = flying;
            var (left, top) = PcFieldRenderer.Camera(depth);
            var view = PcFieldRenderer.Render(depth,256,239);
            var player = PcFieldRenderer.Render(depth,256,239,showNpcs:false);
            for (int y=0;y<32;y++)
            {
                int row = depth.State.Y - top - (flying ? 24 - (int)((depth.State.Ticks >> 3) & 1) : 0) - 30 + y;
                int at = (row * 256 + depth.State.X - left - 16) * 4;
                if (!view.AsSpan(at,128).SequenceEqual(player.AsSpan(at,128))) return true;
            }
            return false;
        }
        check(Overlap(-1,false),"Approaching from above hid the resident.");
        check(!Overlap(1,false),"Approaching from below hid the player.");
        check(!Overlap(-1,true),"Flight did not clear the field characters.");
        var hover=PcFieldRenderer.Render(depth,256,239,false);
        depth.State.Ticks+=8;
        var bob=PcFieldRenderer.Render(depth,256,239,false);
        var camera=PcFieldRenderer.Camera(depth);
        int anchor=((depth.State.Y-camera.Y+4)*256+depth.State.X-camera.X)*4;
        check(!bob.SequenceEqual(hover) && hover[anchor]==0x29 && bob[anchor]==0x29,
            "Hover should move the leader while leaving a shadow on the ground.");
        var revive=PcSession.StartTrial(test,setup with {Event="recovery"});
        bool RecoveryVisible(PcSession current) => current.VisibleNpcs.Any(n=>n.X==recovery.X && n.Y==recovery.Y);
        check(!RecoveryVisible(Reload(revive)),"The hidden event sprite reappeared during dialogue.");
        var down=revive.State.Party.Single(p=>p.Curve==128);
        down.Hp=down.Ki=0;
        down.Unavailable=true;
        revive.AdvanceDialogue();
        check(RecoveryVisible(revive),"The next step did not restore the event sprite.");
        check(down.Hp==0 && down.Unavailable,"A normal rest revived a fallen character.");
        revive.AdvanceDialogue();
        down=Reload(revive).State.Party.Single(p=>p.Curve==128);
        check(down.Hp==down.MaxHp && down.Ki==down.MaxKi && !down.Unavailable,"Recover failed for a custom hero.");
        var held=PcSession.StartTrial(test,setup with {Event="last-stand",Battle=true});
        held.State.Battle!.Enemies[0].Hp=1;
        for(int i=0;i<6 && held.ModBattlePage==null && held.State.Phase==PcPhase.Battle;i++)
        {
            held.CommitAutomaticRound();
            while(held.State.Battle!.EventCursor<held.State.Battle.Events.Count)held.AdvanceEvent();
        }
        check(held.State.Battle!.Enemies[0].Hp==1 && held.ModBattlePage!=null,$"Fatal gate phase={held.State.Phase} hp={held.State.Battle.Enemies[0].Hp} round={held.State.Battle.Round} held={held.State.Battle.FatalContact}");
        held=Reload(held);
        held.AdvanceModBattle();
        check(Reload(held).HasModFlag("held") && !held.VisibleNpcs.Any(n=>n.X==200 && n.Y==104),"NPC absorption failed.");
        var world=Reload(PcSession.StartTrial(test,setup with {Flags=["future"]}));
        check(world.State.ModLocation is {Id:"island",BaseMap:"town"},"Independent world did not activate.");
        var two=Reload(PcSession.StartTrial(test,setup with {Event="mixed"}));
        check(two.HasModFlag("watch-1") && two.Journal().Count()==3 && two.State.Ailments?.Single().Left==3,"Journal or status lost.");
        two.AdvanceDialogue();two=Reload(two);
        check(two.State.Battle?.Enemies.Count==2 && two.State.Battle.Enemies[0].ZoneEnemy=="scout" &&
            two.State.Battle.Enemies[1].ZoneEnemy==null,"Mixed lineup lost.");
        var active=Reload(two);
        active.CommitAutomaticRound();
        check(active.State.Ailments?.Single().Left==2,"Ailment did not tick.");
        var copy=Reload(two);
        copy.BeginBattleRecovery(1,0);
        for(int i=0;i<600 && copy.BattleRecoveryActive;i++)copy.TickBattleRecovery(true);
        check(Reload(copy).State.Ailments?.Count==0,"Party cure failed.");
        two.State.Battle!.Round=2;
        two.AdvanceModBattle();two=Reload(two);
        check(two.HasModFlag("joined") && two.State.Battle!.Enemies[1].Hp==0 && two.ModFilmActive,"Phase effect failed.");
        check(two.RenderModFilm().Length==256*239*4,"Battle film missing.");
        two.TickModFilm();two=Reload(two);
        check(two.SkipTrialScene() && !two.ModFilmActive && two.State.Phase==PcPhase.Battle,"Battle did not resume.");
        var effectCut=cut with {Stage=new(new byte[256*239*4],null,0,0,null),
            Direction=new(150,1,"Beam clash",0,cut.Frames,128,119)};
        var rendered=two.PreviewCut(test.ModStory!,project.Films[0],0,effectCut,1);
        check(rendered[(119*256+128)*4]==255 && rendered[0]==0,"Directed effect missing.");
        var burst = effectCut with { Frames = 60, Direction = new(100, 0, "Impact", 6, 48, 254, 2) };
        byte[] AtImpact(int frame) => two.PreviewCut(test.ModStory!, project.Films[0], 0, burst, frame);
        check(!AtImpact(3).SequenceEqual(AtImpact(12)) && AtImpact(12).SequenceEqual(AtImpact(12)),
            "A cutscene impact was missing or depended on playback history.");
        var linkedCut=new PcModCut("town",20,[]){Stage=new(null,null,0,0,null){UseArena=true}};
        var scenery=two.PreviewCut(test.ModStory!,project.Films[0],0,linkedCut,4);
        check(scenery[0]==77 && scenery[167*1024]==77 && scenery.Length==256*239*4,"Cut did not use the map's arena at native scale.");
        var pathTrack=new PcModTrack(["idle"],0,0,100,100){Path=[new(50,90)]};
        check(PcSession.TrackAt(pathTrack,cut with {Frames=11},5)==new PcWaypoint(50,90),"Waypoint ignored.");
        byte[] sheet=PcCharacterEditor.Assemble([new byte[16384],Enumerable.Repeat((byte)77,16384).ToArray()]);
        check(sheet[255]==0 && sheet[256]==77 && sheet[512]==0 && sheet[^1]==77,"Sheet rows interleaved.");
        var walk=PcSession.StartTrial(test,setup);
        int NpcX()=>walk.VisibleNpcs.Single(n=>n.Y==104 && n.X is >=48 and <=64).X;
        check(NpcX()==48,"Path origin.");
        walk.State.Ticks+=60;walk=Reload(walk);
        check(NpcX()==64,"Path not restored.");
        var route=PcSession.StartTrial(test,setup with {Event="crossroad"});
        route.AdvanceDialogue();
        route.State.Dialogue!.SelectedChoice=2;
        route=Reload(route);
        check(route.Responses.Length==3 && route.State.Dialogue?.SelectedChoice==2,"Lost multi-choice cursor.");
        var preview=PcDialogueRenderer.Compose(route,PcFieldRenderer.Render(route,256,239),2);
        PcModTools.WritePng(Path.Combine(output,"answers.png"),preview,256,239);
        var beforeProbe=route.Save();
        var outcomes=route.ProbeTrial();
        check(outcomes.Count(o=>o.Contains("Complete"))==3 && route.Save()==beforeProbe,"Branch simulation: "+string.Join(" | ",outcomes));
        route.AdjustTrial("days",1);
        check(route.TrialValue("days")=="days = 4","Live variable adjustment failed.");
        route.ChooseDialogue(2);
        check(route.State.Party[0].Level==last.Level+1 && route.State.Party[1].Level==last.Level,"Rules or participant training failed.");
        route.AdvanceDialogue();
        check(Reload(route).State.Party.Count==1 && route.State.Party[0].MaxHp>800,"Fusion failed.");
        var graduate=Reload(PcSession.StartTrial(test,setup with {Event="graduate"}));
        check(graduate.State.Party.Count==2 && graduate.State.Party.All(p=>p.Level==last.Level+1 && p.MaxHp==800 && p.Hp==800),
            "An EXP reward did not cross the old level cap.");
        var patient=PcSession.StartTrial(test,setup with {Bag=[131]});
        patient.State.Party[0].Hp=1;
        patient.State.Party[0].Ki=0;
        patient.BeginFieldRecovery(0,0);
        for(int i=0;i<600 && patient.State.Story!=null;i++)patient.TickStory();
        var healed=Reload(patient).State.Party[0];
        check(healed.Hp==1+(healed.MaxHp+1)/2 && healed.Ki==(healed.MaxKi+3)/4,"Percentage healing was calculated incorrectly.");
        game=Reload(PcSession.StartTrial(test,setup));
        check(!game.FieldItemTargets(0).Any() && game.FieldItemTargets(1).Contains(0),"Key or cure eligibility.");
        game.BeginFieldRecovery(1,0);game=Reload(game);
        for(int i=0;i<100 && game.State.Story!=null;i++)game.TickStory();
        check(game.HasModFlag("cured") && game.State.Inventory.Single().Id==129,"Story card did not fire.");
        game=PcSession.StartTrial(test,setup with {Event="shrine",Location="island"});
        var image=game.RenderModFilm();
        check(image[(256*64+128)*4]==255 && image[0]==0,"Shot art did not render.");
        for(int i=0;i<4;i++)game.TickModFilm();
        check(game.NextFilmSound(out var cue) && cue==sound && !game.NextFilmSound(out _),"Missing timed sound.");
        var battle=setup with {Party=[new(0,0,3),new(10,128,2)],Event="test-boss",Battle=true};
        // A custom fighter can share Goku's rules slot. End on a counter from
        // the second member, then append a drop whose actor is only a placeholder.
        var win=PcSession.StartTrial(test,battle with {Party=[new(0,0,3),new(0,128,2)]});
        var finished=win.State.Battle!;
        win.State.Phase=PcPhase.Victory;
        finished.Enemies[0].Hp=0;
        finished.Events=[new(0,true,0,0,1,false,false),new(1,false,0,0,1,false,true,PcBattleEventKind.Counterattack)];
        finished.EventCursor=finished.Events.Count;
        byte[] ResultScreen()=>PcBattleUiRenderer.Render(win,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
        bool HasLine(byte[] screen,string line,int top)
        {
            var art=test.Data.BattleUi!;
            var text=new ushort[1024];
            for(int i=0;i<line.Length;i++)text[i]=(ushort)(0x2400|art.Glyphs[line[i].ToString()]);
            var sample=new byte[8*256*4];
            PcBattleUiRenderer.Rasterize(art,text,sample,255);
            return Enumerable.Range(0,8).All(y=>screen.AsSpan(((top+y)*256+64)*4,line.Length*32)
                .SequenceEqual(sample.AsSpan(y*256*4,line.Length*32)));
        }
        var resultView=ResultScreen();
        check(resultView[0]==77 && HasLine(resultView,ally.Name+" beats",183),
            "Victory lost the custom arena or credited the template actor.");
        var face=PcModTools.ReadPng(Path.Combine(dir,cast.Single(c=>c.Id==ally.Fighter).Portrait!),32,32);
        bool HasWinner(byte[] screen)=>Enumerable.Range(0,1024).Where(i=>face[i*4+3]!=0).All(i=>
            screen.AsSpan(((175+i/32)*256+16+i%32)*4,4).SequenceEqual(face.AsSpan(i*4,4)));
        check(HasWinner(resultView),"Counter KO used the first actor's portrait.");
        finished.Events.Add(new(0,false,0,0,128,false,false,PcBattleEventKind.ItemDrop));
        var dropView=ResultScreen();
        check(HasWinner(dropView) && HasLine(dropView,"Tonic",199),"Item drop lost the finisher or the project card name.");

        game=PcSession.StartTrial(test,battle with {Bag=[130]});
        game.BeginBattleRecovery(0,0);
        game=Reload(game);
        check(!game.HasModFlag("cured"),"Consumed the cure before the animation.");
        for(int i=0;i<600 && game.BattleRecoveryActive;i++)game.TickBattleRecovery(true);
        check(Reload(game).HasModFlag("cured") && game.State.Inventory.Count==0,"Failed to apply cure after animation.");
        var mission=PcSession.StartTrial(test,battle with {Party=[new(0,0,3)],Event="gauntlet"});
        mission.State.Battle!.Round=2;
        var skipped=Reload(mission);skipped.SkipPhase();check(skipped.State.Party.Count==1 && skipped.ModBattlePage==null,"Skipping optional arrival.");
        mission.AdvanceModBattle();mission=Reload(mission);
        check(mission.State.Party.Count==2,"Mid-battle arrival failed.");
        mission.State.Battle!.Round=3;
        mission.AdvanceModBattle();mission=Reload(mission);
        check(mission.State.Party[0].Bp>40000000 && mission.State.Party[0].ActiveForm?.SpriteCurve==128,"Battle form failed.");
        var hud=PcBattleUiRenderer.Render(mission,new(PcBattleUiMode.Fighters,0,0,0,0,0,[]));
        PcModTools.WritePng(Path.Combine(output,"high-bp.png"),hud,256,239);
        check(hud[0]==77,"Custom arena missing.");
        mission.State.Battle!.Round=4;
        var oldHp=mission.State.Battle.Enemies[0].MaxHp;
        mission.AdvanceModBattle();mission=Reload(mission);
        check(mission.State.Party.Count==1 && mission.State.Battle!.Enemies[0].MaxHp>oldHp,"Absorption failed.");
        mission.State.Party[0].Ki=0;
        mission.State.Battle!.Enemies[0].Hp=mission.State.Battle.Enemies[0].MaxHp=60000;
        mission.State.Battle.Enemies[0].Bp=40000000;
        var scanTest=Reload(mission);
        scanTest.State.Scouter=new(){Item=17,Counter=129};
        scanTest.State.Battle!.ScouterScan=new();
        for(int i=0;i<48;i++)scanTest.TickScouter();
        check(Reload(scanTest).State.Battle!.ScouterScan!.Targets.Single().Power==40000000,"High BP scan lost precision.");
        // Both values fit in 24 bits but a favorite card would overflow.
        var scaled=Reload(mission);
        scaled.State.Party[0].Bp=12700123;
        scaled.State.Battle!.Enemies[0].Bp=14900321;
        scaled.CommitAutomaticRound();
        var scaledHud=scaled.State.Battle!.Hud!.Frames[0];
        check(scaledHud.Party[0].Bp==12700123 && scaledHud.Enemies[0].Bp==14900321,
            "The attack display showed divided BP below the 24-bit limit.");
        mission.CommitAutomaticRound();
        check(mission.BattleHud.Party[0].Bp==mission.State.Party[0].Bp && mission.BattleHud.Enemies[0].Bp==40000000,
            "The attack display showed divided BP for a transformed fighter.");
        var resultMission=mission.State.Battle!;
        for(int i=0;i<2000 && resultMission.EventCursor<resultMission.Events.Count;i++)mission.AdvanceEvent();
        mission=Reload(mission);
        check(mission.State.Party[0].Bp>40000000 && mission.State.Party[0].Ki==mission.State.Party[0].MaxKi,$"Extended BP or passive KI failed {mission.State.Party[0].Bp} / {mission.State.Party[0].Ki} / {mission.State.Party[0].Hp}.");
        check(mission.ModBattlePage!=null && mission.State.Battle!.MissionComplete,"Survival failed.");
        mission.AdvanceModBattle();
        check(Reload(mission).State.ModEvent?.Step==1,"Mission did not resume.");
        var timeout=PcSession.StartTrial(test,battle with {Party=[new(0,0,3)],Event="deadline"});
        var clock=timeout.State.Battle!;
        clock.Enemies[0].Hp=clock.Enemies[0].MaxHp=60000;
        timeout.State.Party[0].Hp=timeout.State.Party[0].MaxHp=60000;
        timeout.CommitAutomaticRound();
        clock=timeout.State.Battle!;
        for(int i=0;i<2000 && clock.EventCursor<clock.Events.Count;i++)timeout.AdvanceEvent();
        timeout=Reload(timeout);
        check(timeout.ModLoss && timeout.State.Battle!.MissionFailed,$"Deadline ignored. phase {timeout.State.Phase} failed {clock.MissionFailed} player {timeout.State.Party[0].Hp} foe {clock.Enemies[0].Hp} unavailable {clock.Enemies[0].Unavailable} round {clock.Round} loss {timeout.ModLoss}.");
        timeout.AdvanceModBattle();
        check(Reload(timeout).State.ModEvent?.Step==1,"Deadline did not resume.");
        var novice=PcSession.StartTrial(test,battle with {Party=[new(10,128,2)]});
        novice.State.Hand[0]=new(6,6,5);
        check(!novice.AvailableSkills(0,0).Contains(1),"Special available too early.");
        var affinity=novice.State.Party[0].ToRecord(test.Data).FavoriteCardStyle;
        foreach(byte style in new byte[]{affinity,7,5,(byte)((affinity+1)%5)})
        {
            novice.State.Hand[0]=new(6,6,style);
            check(novice.BattleOrderTargets(0,0,0).Contains(PcSession.AllBattleTargets)==
                (style==7 || style!=5 && style==affinity),"Project card targeting disagrees with the displayed favorite.");
        }
        bool absorbed=false,drained=false;
        for(ushort seed=1;seed<=24 && !(absorbed && drained);seed++)
        {
            var trained=PcSession.StartTrial(test,battle with {Party=[new(10,128,3)]});
            trained.State.AttackRandom=(ushort)(seed*2307);trained.State.DefenseRandom=(ushort)(seed*711);
            trained.State.Hand[0]=new(6,1,5);
            check(trained.AvailableSkills(0,0).Contains(1),"Learned special missing.");
            var enemy=trained.State.Battle!.Enemies[0];
            enemy.Hp=140;
            if(seed%2==0){enemy.Attack=7; enemy.Defense=1; enemy.Bp=850;}
            int ki=trained.State.Party[0].Ki;
            trained.CommitRound([new(0,0,1,0)]);
            var result=trained.State.Battle!;
            if(result.Events.Any(e=>!e.EnemyActor && !e.Missed && e.Kind==PcBattleEventKind.Damage))
                absorbed|=result.Enemies[0].Hp>169;
            if(result.Events.Any(e=>e.EnemyActor && !e.Missed && e.Kind==PcBattleEventKind.Damage))
                drained|=trained.State.Party[0].Ki<ki-4;
            for(int i=0;i<1000 && result.EventCursor<result.Events.Count;i++)trained.AdvanceEvent();
            check(result.EventCursor==result.Events.Count,"Combat effect did not finish.");
            Reload(trained);
        }
        check(absorbed && drained,$"Absorption or drain failed {absorbed} / {drained}.");
        game=PcSession.StartTrial(test,battle);
        game.State.Battle!.Round=2;
        check(game.ModBattlePage==null,"HP gate fired before threshold.");
        game.State.Battle.Enemies[0].Hp=100;game=Reload(game);
        check(game.ModBattlePage!=null,"HP gate missed.");
        game.AdvanceModBattle();
        check(Reload(game).ModBattlePage==null,"Repeated phase.");
        game=PcSession.StartTrial(test,battle);
        game.State.Battle!.Enemies[0].Hp=150;
        game.CommitAutomaticRound();
        var round=game.State.Battle!;
        check(round.ModMoves?.Any(p=>p.Value=="rush" && round.Events[p.Key].EnemyActor && round.Events[p.Key].Target==0)==true,"Enemy tactics missing.");
        check(test.Data.Combat.LevelCaps[0]==last.Level+1 && test.Data.Combat.LevelCaps[128]==last.Level+1,"Growth limits missing.");
    }
}
