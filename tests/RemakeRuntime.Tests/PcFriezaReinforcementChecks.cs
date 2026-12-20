using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaReinforcementChecks
{
    internal static object Run(PcContent content,string secondFormFixture,string media,string report)
    {
        var checks=0;var futures=0;var guards=0;var ticks=0;var pages=0;var rasters=0;var rounds=0;var returnTicks=0;var liveHud=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Json(object? value)=>JsonSerializer.Serialize(value);
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        void Step(PcSession game,Action<PcSession> action)
        {var save=game.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical reinforcement predecessor");action(game);action(copy);Check(game.Save()==copy.Save(),"Exact reinforcement saved future");Check(PcSession.Restore(content,game.Save()).Save()==game.Save(),"Canonical reinforcement successor");futures++;}
        void Reject(PcSession game,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);try{PcSession.Restore(content,Json(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed reinforcement playback accepted");}
        var data=content.Data.FriezaReinforcementCinematic??throw new InvalidDataException("Missing reinforcement media.");
        using var zip=ZipFile.OpenRead(media);using var metadata=zip.GetEntry("manifest.json")!.Open();var manifest=JsonSerializer.Deserialize<PcFriezaReinforcementCinematicData>(metadata)!;
        Check(data.Frames.Length==97&&data.Frames.SequenceEqual(manifest.Frames),"Bundled97-frame movie exactly preserves qualified media order");
        var hash=Hash(secondFormFixture);string? prelude=null;
        for(var variant=0;variant<2;variant++)
        {
            var game=PcSession.Restore(content,File.ReadAllText(secondFormFixture));
            Check(game.State.Battle is{Encounter:84,Round:1}&&game.State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.SecondBattle,InterventionComplete:false}&&game.State.Party.All(p=>(p.RosterIdentity??p.Curve)!=2),"Retained native second-form planning has the bench arrival path");
            if(variant==1){game.State.TestAssisted=true;var piccolo=game.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==2);piccolo.Hp=7;piccolo.Ki=1;}
            var cards=Enumerable.Range(0,5).OrderByDescending(i=>game.State.Hand[i].Defense).ToArray();
            Step(game,s=>s.CommitRound(s.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,cards[i],0,0)).ToArray()));rounds++;
            while(game.State.Battle is{} battle&&battle.EventCursor<battle.Events.Count)Step(game,s=>s.AdvanceEvent());
            Check(game.State.Story!.Frieza!.Combat is{Phase:PcFriezaCombatPhase.CallPiccolo,SuspendedBattle.Encounter:84}&&game.State.Dialogue?.Script==273,"Actual native round reaches original message273 before any movie");
            var combat=game.State.Story.Frieza.Combat!;var frozen=Json(combat.SuspendedBattle);var originalParty=Json(game.State.Party);var count=game.State.Party.Count;
            var resources=Json(new{game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni});
            prelude??=game.Save();
            while(game.State.Dialogue is not null){Step(game,s=>s.AdvanceDialogue());pages++;}
            Check(game.FriezaReinforcementActive&&game.State.Dialogue is null&&combat.Timer==0&&game.State.Story.Scene is{Kind:PcEarlySceneKind.NamekFirstFrieza},"Actual message273 acknowledgement starts auxiliary2/class4 before message272");
            var order=new[]{2}.Concat(game.State.FirstFriezaField!.ReviveOrder).ToArray();
            Check(game.State.Party.Skip(count).Select(p=>p.RosterIdentity??p.Curve!.Value).SequenceEqual(order)&&Json(game.State.Party.Take(count))==originalParty,"Existing ready bench joins once in source order, retaining current party injuries");
            foreach(var actor in game.State.Party.Skip(count))
            {
                var expected=JsonSerializer.Deserialize<PcFighter>(Json(game.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==(actor.RosterIdentity??actor.Curve))))!;expected.BattlePowerBackup=expected.Bp;
                Check(Json(actor)==Json(expected),"Movie uses actual stored resources without healing or reconstruction");
            }
            Check(variant==0||game.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==2) is{Hp:7,Ki:1},"Explicit damaged-bench component retains7HP/1Ki");
            File.WriteAllText(report+$".entry-{variant}.pcsave.json",game.Save());
            Reject(game,s=>s.Story!.Frieza!.Combat!.Timer=-1);Reject(game,s=>s.Story!.Frieza!.Combat!.Timer=97);
            Reject(game,s=>s.Story!.Scene=null);Reject(game,s=>s.Dialogue=new(){Script=272});
            Reject(game,s=>s.Story!.Frieza!.Combat!.InterventionComplete=true);Reject(game,s=>s.Story!.Frieza!.Combat!.SuspendedBattle=null);
            var joined=Json(game.State.Party);
            for(var frame=0;frame<97;frame++)
            {
                Check(game.FriezaReinforcementActive&&combat.Timer==frame&&game.StoryNeedsTicks,"Saved finite movie owns every animation tick");
                Check(!game.CanOpenFieldItems&&!game.CanOpenCharacterTools&&!game.CanOpenPartyStatus,"Reinforcement movie owns player control");
                var saved=game.Save();Check(!game.Move(1,0)&&game.Save()==saved,"Movie cannot move the real field player");
                if(frame is 0 or 16 or 31 or 53 or 63 or 95 or 96)
                {
                    using var raw=zip.GetEntry("images/"+data.Frames[frame]+".rgba")!.Open();using var bytes=new MemoryStream();raw.CopyTo(bytes);
                    Check(PcEarlyStoryRenderer.Render(game).SequenceEqual(bytes.ToArray()),"Native renderer selects the saved qualified finite frame");rasters++;
                }
                Step(game,s=>s.TickStory());ticks++;
                Check(Json(combat.SuspendedBattle)==frozen&&Json(game.State.Party)==joined&&Json(new{game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni})==resources,"Movie changes no fight, party, stock, cards, economy or random state");
            }
            Check(game.FriezaReinforcementActive&&combat is{Phase:PcFriezaCombatPhase.ReinforcementReturn,Timer:0,InterventionComplete:false}&&game.State.Dialogue is null,"Exactly97 movie ticks reach the real source initializer return");
            File.WriteAllText(report+$".return-{variant}.pcsave.json",game.Save());
            Reject(game,s=>s.Story!.Frieza!.Combat!.Timer=33);Reject(game,s=>s.Story!.Scene=null);
            // Render the same retained fight through the existing ordinary
            // renderer in an isolated presentation component. This copy earns
            // no action/outcome and never changes the actual suspended owner.
            var display=JsonSerializer.Deserialize<PcSave>(game.Save())!;display.TestAssisted=true;display.Phase=PcPhase.Battle;display.Story!.Scene=null;
            var displayCombat=display.Story.Frieza!.Combat!;display.Battle=displayCombat.SuspendedBattle;display.Battle!.Presentation=null;displayCombat.SuspendedBattle=null;displayCombat.Phase=PcFriezaCombatPhase.SecondBattle;displayCombat.Timer=0;
            var normal=PcSession.Restore(content,Json(display));var normalSaved=normal.Save();var arena=PcBattleRenderer.Render(normal);
            Check(normal.Save()==normalSaved&&PcBattleRenderer.Render(normal).SequenceEqual(arena),"Existing normal battle rendering is deterministic and read-only");
            for(var frame=0;frame<33;frame++)
            {
                Check(game.FriezaReinforcementActive&&combat is{Phase:PcFriezaCombatPhase.ReinforcementReturn}&&combat.Timer==frame&&game.StoryNeedsTicks,"Real33-frame return owns the canonical continuation clock");
                Check(game.State.Dialogue is null&&!game.CanOpenFieldItems,"Variable-party return never bakes or accepts message272 early");
                var hud=game.FriezaReinforcementHud!;
                Check(hud.Party.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp)).SequenceEqual(game.State.Party.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp)))&&hud.Enemies.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp)).SequenceEqual(combat.SuspendedBattle!.Enemies.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp))),"Return HUD reads actual joined fighters and retained enemy resources");liveHud++;
                var piccoloIndex=game.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==2);
                Check(variant==0||hud.Party[piccoloIndex] is{Hp:7,Ki:1},"Damaged Piccolo's live display retains7HP/1Ki");
                var expected=new byte[256*224*4];for(var i=3;i<expected.Length;i+=4)expected[i]=255;arena.CopyTo(expected,256*PcBattleRenderer.FirstRow*4);
                var brightness=content.Data.TrainingJourney.FieldEntryBrightness[frame];Check(brightness==Math.Min(frame,15),"Source-resolved fade61 table retains its exact33-frame brightness cadence");
                for(var i=0;i<expected.Length;i++)if((i&3)!=3)expected[i]=(byte)(expected[i]*brightness/15);
                var saved=game.Save();Check(PcEarlyStoryRenderer.Render(game).SequenceEqual(expected)&&game.Save()==saved,"Dynamic suspended battle uses unchanged ordinary arena output and source brightness without mutating gameplay");
                Step(game,s=>s.TickStory());returnTicks++;
                Check(Json(combat.SuspendedBattle)==frozen&&Json(game.State.Party)==joined&&Json(new{game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni})==resources,"Return fade cannot change or replay the suspended fight");
            }
            Check(!game.FriezaReinforcementActive&&combat is{Phase:PcFriezaCombatPhase.ArrivalDialogue,Timer:0,InterventionComplete:false}&&game.State.Story.Scene is null&&game.State.Dialogue?.Script==272,"Source97+33-frame continuation releases original message272 once");
            while(game.State.Dialogue is not null){Step(game,s=>s.AdvanceDialogue());pages++;}
            Check(game.State.Battle is{Encounter:84,Round:2}&&Json(game.State.Battle)==frozen&&combat.InterventionComplete&&game.State.Party.Count==count+order.Length,"Real following acknowledgement resumes the same battle without another reinforcement");
            File.WriteAllText(report+$".resumed-{variant}.pcsave.json",game.Save());
        }
        // Optional data preserves prior installed content's exact direct handoff.
        content.Data.FriezaReinforcementCinematic=null;
        try
        {
            var old=PcSession.Restore(content,prelude!);while(old.State.Dialogue?.Script==273)old.AdvanceDialogue();
            Check(!old.FriezaReinforcementActive&&old.State.Dialogue?.Script==272&&old.State.Story!.Scene is null,"Older content retains its direct273-to272 handoff");
            Check(PcSession.Restore(content,old.Save()).Save()==old.Save(),"Older content handoff remains canonical");
        }
        finally{content.Data.FriezaReinforcementCinematic=data;}
        Check(Hash(secondFormFixture)==hash,"Retained native fixture is read-only");
        var result=new{Passed=true,Checks=checks,ExactSavedFutures=futures,MalformedStatesRejected=guards,NativeRounds=rounds,MovieTicks=ticks,ReturnTicks=returnTicks,LiveHudContexts=liveHud,DialogueAcknowledgements=pages,BundledRasterContexts=rasters,SourceFrames=97,SourceReturnFrames=33,SourceAuxiliaryRequest=2,SourceClass=4,LegacyFallback=true,DamagedBenchComponent=true,SourceFixtureAlreadyAssisted=true,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,CampaignComplete=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
