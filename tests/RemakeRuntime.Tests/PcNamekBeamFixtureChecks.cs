using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcNamekBeamFixtureChecks
{
    internal static object Run(PcContent content,string retainedFieldCheckpoint,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh Namek beam fixture folder.");
        Directory.CreateDirectory(destination);
        var inputBytes=File.ReadAllBytes(retainedFieldCheckpoint);
        static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var inputHash=Hash(inputBytes);var checks=0;var futures=0;var data=content.Data;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession session,Action<PcSession> action)
        {
            var before=session.Save();var copy=PcSession.Restore(content,before);
            Check(copy.Save()==before,"Canonical native beam predecessor");
            action(session);action(copy);
            Check(session.Save()==copy.Save(),"Exact public beam saved future");
            Check(PcSession.Restore(content,session.Save()).Save()==session.Save(),"Canonical native beam successor");
            futures++;
        }
        var game=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(inputBytes));
        var importedNativeSave=game.Save();
        Check(game.State is{Map:22,X:2240,Y:1256,Flying:false,Phase:PcPhase.Field,Story:null,Battle:null,RoomDoor:null,PendingFieldScript:null}&&
            game.State.FirstFriezaField is{Arrived:true,Fused:false}&&game.State.Party is{Count:1}&&
            game.State.Party[0] is{Id:61,Curve:2,Level:37,Ki:143},"Qualified retained solo Piccolo arrival field");
        Check(PcSession.Restore(content,importedNativeSave).Save()==importedNativeSave,"Retained input normalizes canonically into current content");
        var map=data.Map(game.State.Map);var x=game.State.X;var y=game.State.Y;
        var cameraX=Math.Clamp(x-128,0,Math.Max(0,map.Width-256));
        var cameraY=Math.Clamp(y-120,0,Math.Max(0,map.Height-224));
        var region=map.Regions.FirstOrDefault(r=>(cameraX>>8)>=r.MinX&&(cameraX>>8)<((r.MaxX+1)&255)&&
            (cameraY>>8)>=r.MinY&&(cameraY>>8)<((r.MaxY+1)&255));
        Check(Enumerable.Range(-4,9).All(yy=>Enumerable.Range(-4,9).All(xx=>map.TerrainAt(x+xx*4,y+yy*4)==0)),"Retained arrival has ordinary ground across its collision footprint");
        Check(region is{Rate:>0}&&region.Groups.Contains(68),"Actual retained camera region supplies encounter68");
        var inherited=new{Checkpoint=Path.GetFullPath(retainedFieldCheckpoint),Sha256=inputHash,OriginalContent=JsonDocument.Parse(inputBytes).RootElement.GetProperty("Content").GetString(),
            NativeContinuation=importedNativeSave,Ancestry="Retained assisted native first-Frieza component. This fixture supplies no earned NewGame or full-campaign claim."};
        Step(game,s=>s.BeginBattle(68));var battle=game.State.Battle!;
        Check(battle.Enemies.Select(e=>e.Id).SequenceEqual(new[]{41,38,38,25,25}),"Actual regional68 identities and physical formation");
        var originalParty=JsonSerializer.Serialize(game.State.Party);var originalEnemies=JsonSerializer.Serialize(battle.Enemies);
        var originalHand=game.State.Hand.ToArray();var randomBefore=(game.State.AttackRandom,game.State.DefenseRandom);
        var ticksBefore=game.State.Ticks;
        game.State.TestAssisted=true;
        foreach(var fighter in game.State.Party){fighter.Hp=fighter.MaxHp=60000;}
        foreach(var enemy in battle.Enemies){enemy.Hp=enemy.MaxHp=60000;enemy.Status=129;}
        game.State.Hand[0]=game.State.Hand[0] with{Attack=5,Style=5};
        Check(randomBefore==(game.State.AttackRandom,game.State.DefenseRandom)&&ticksBefore==game.State.Ticks,"Declared HP/status/card assistance preserves clocks and random state");
        var resolved=data.ResolveAction(61,1,5);
        var menu=new{Actor=61,game.State.Party[0].Level,game.State.Party[0].Ki,Favorite=game.State.Party[0].ToRecord(data).FavoriteCardStyle,
            Card=game.State.Hand[0],Resolved=resolved,Available=game.AvailableSkills(0,0),Targets=game.BattleOrderTargets(0,0,1)};
        File.WriteAllText(Path.Combine(destination,"menu-input.json"),JsonSerializer.Serialize(menu,new JsonSerializerOptions{WriteIndented=true}));
        Check(resolved is{ActionId:7,KiCost:4}&&menu.Available.Contains(1)&&menu.Targets.Contains(1),"Actual Piccolo slot1/raw3A Attack5 offers action7 and its four-Ki cost");
        Check(!menu.Targets.Contains(PcSession.AllBattleTargets),"This public card is a chosen-only contact");
        var before=game.Save();var beforePath=Path.Combine(destination,"piccolo61-namek-beam.before.pcsave.json");
        File.WriteAllText(beforePath,before);
        var plain=PcSession.Restore(content,before);var restored=PcSession.Restore(content,before);
        Check(plain.Save()==before&&restored.Save()==before,"Exact public beam predecessor restores canonically");
        PcOrder[] orders=[new(0,0,1,1)];var ki=game.State.Party[0].Ki;
        var economy=JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty});
        plain.CommitRound(orders);var contacts=game.CommitRoundWithKiTrace(orders);var replay=restored.CommitRoundWithKiTrace(orders);
        Check(game.Save()==plain.Save()&&restored.Save()==plain.Save(),"Observed and ordinary CommitRound have byte-identical gameplay and random state");
        Check(contacts.SequenceEqual(replay),"Restored public order produces identical nonsaved per-contact observations");
        Check(PcSession.Restore(content,game.Save()).Save()==game.Save(),"Actual beam outcome is canonical");futures++;
        Check(contacts.Count==1,"Exactly one primary chosen beam contact "+JsonSerializer.Serialize(contacts));
        var contact=contacts[0];battle=game.State.Battle!;var index=contact.EventIndex;var observedEvent=battle.Events[index];
        Check(contact is{Actor:0,Target:1,CasterIdentity:61,TargetIdentity:38,EnemyFormation:1,Map:22,Flags:1,Air:false,Action:7,FlowFlags:2}&&
            observedEvent is{Actor:0,Target:1,EnemyActor:false,Action:7,Kind:PcBattleEventKind.Damage},"Trace belongs to the actual Piccolo action7 contact");
        Check(contact.RawHits is >=0 and <=4&&contact.Rank is >=0 and <=4&&contact.Modifier is >=1 and <=4&&
            contact.Missed==(contact.RawHits==0)&&(contact.RawHits!=0||contact.Modifier==1),"Unclamped raw result and source miss-modifier domain");
        Check(contact.Damage==observedEvent.Damage&&contact.Ko==observedEvent.Ko&&contact.Missed==observedEvent.Missed,"Per-contact damage/result belongs to its exact emitted event");
        Check(game.State.Party[0].Ki==ki-4&&game.State.Hand.Take(4).SequenceEqual(originalHand.Skip(1)),"One original Ki debit and exactly one compact hand-card removal");
        Check(economy==JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty}),"Cast preserves inventory, money and stored roster");
        var players=JsonSerializer.Deserialize<BattleRecord[]>(contact.PlayerRecordsJson!)!;
        var enemies=JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemyRecordsJson!)!;
        var selected=players[contact.Actor];var target=enemies[contact.Target];
        Check(selected.CardId==61&&target.CardId==38&&selected.ActionId==7&&selected.CardAttack==5&&selected.Mode==5&&
            selected.ActionMetadata==resolved.Metadata&&selected.ActionScale==resolved.Scale&&selected.CurrentKi==ki,
            "Actual pre-contact working records preserve selected card, side data and pre-debit Ki");
        Check(target.CurrentHp-observedEvent.Damage==battle.Hud!.Frames[index+1].Enemies[1].Hp,"Exact pre-contact target HP corresponds to this contact's HUD successor");
        var afterPath=Path.Combine(destination,"piccolo61-namek-beam.after.pcsave.json");File.WriteAllText(afterPath,game.Save());
        var actualOwner=battle.SkillVisuals?.GetValueOrDefault(index);
        while(battle.EventCursor<index)Step(game,s=>s.AdvanceEvent());
        Step(game,s=>s.BeginBattlePresentation());var movie=game.State.Battle!.Presentation!;
        if(actualOwner is null)Check(movie.SkillClip is null&&movie.MotionClip is null&&movie.Frames==42,"Missing selected-Ki owner uses the current finite fallback");
        var beforeRender=game.Save();var rendered=PcBattleRenderer.Render(game,includeTerrain:true);
        Check(rendered.Length==PcBattleRenderer.Width*PcBattleRenderer.Height*4&&game.Save()==beforeRender,"Public current presentation renders read-only");
        var art=data.BattleArtwork!;var terrain=map.TerrainAt(x,y);var background=game.ScriptedBattleBackground??art.BackgroundIndex(22,terrain);
        var profile=new{Hits=contact.RawHits,contact.Rank,contact.Modifier,contact.RawDamage,contact.Latch,contact.Staged};
        var profilesPath=Path.Combine(destination,"actual-profiles.json");File.WriteAllText(profilesPath,JsonSerializer.Serialize(new[]{profile},new JsonSerializerOptions{WriteIndented=true}));
        var packet=new{ContentIdentity=content.Identity,InheritedPrefix=inherited,NativeCheckpoint=beforePath,NativeCheckpointSha256=Hash(File.ReadAllBytes(beforePath)),
            AfterCheckpoint=afterPath,AfterCheckpointSha256=Hash(File.ReadAllBytes(afterPath)),Map=22,MapFlags=art.MapFlags[22],X=x,Y=y,Terrain=terrain,
            GroundStandingQualified=true,CameraX=cameraX,CameraY=cameraY,CameraRegion=region,BackgroundIndex=background,VenueSha256=Hash(content.Pixels(art.Backgrounds[background])),Encounter=68,Air=false,
            Actor=61,Action=7,Effect=0x26,Skill=1,Card=0,Target=1,PlayerIndex=0,SelectedEnemyIndex=1,SelectedEnemyIdentity=38,Resolved=resolved,
            Hand=JsonDocument.Parse(before).RootElement.GetProperty("Hand"),Players=players,Enemies=enemies,SelectedActorRecord=selected,SelectedTargetRecord=target,
            SelectedActorFamily=art.Poses!.Families[61],SelectedTargetFamily=art.Poses.Families[38],SelectedActorAttributes=art.LargeActors[61],SelectedTargetAttributes=art.LargeActors[38],
            SourceFlow14C7=contact.FlowFlags,SourceFlowQualification="Observed event-scoped selected action7 flow from the actual source-derived AttackScaleSetup reader.",
            Formations=battle.Enemies.Select(e=>e.FormationSlot).ToArray(),ActualEvents=battle.Events,ActualEventIndex=index,ActualTrace=contact,ActualLocalResult=profile,
            ActualVisual=actualOwner,ObservedMovie=new{movie.SkillClip,movie.MotionClip,movie.Frames,movie.PlayerIdentity,movie.EnemyIdentity},AssistedComponent=true,
            DeclaredAssistance=new{PartyHpBuffer=60000,EnemyHpBuffer=60000,EnemyStatus=129,CardAttack=5,CardStyle=5,TestAssisted=true,OriginalParty=originalParty,OriginalEnemies=originalEnemies,OriginalHand=originalHand},
            RandomStateEdited=false,LevelsPowerKiOrPositionsEdited=false,StockEdited=false,CampaignAncestry=inherited.Ancestry,Profiles=profilesPath,ProfilesSha256=Hash(File.ReadAllBytes(profilesPath)),SceneAllocationRequired=false};
        var packetPath=Path.Combine(destination,"piccolo61-namek-beam.records.json");File.WriteAllText(packetPath,JsonSerializer.Serialize(packet,new JsonSerializerOptions{WriteIndented=true}));
        Check(Hash(File.ReadAllBytes(retainedFieldCheckpoint))==inputHash,"Retained native input remains read-only");
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,PublicCasts=1,PlainControlCasts=1,RestoredControlCasts=1,Packet=packetPath,PacketSha256=Hash(File.ReadAllBytes(packetPath)),
            RetainedCheckpoint=Path.GetFullPath(retainedFieldCheckpoint),RetainedCheckpointSha256=inputHash,Contacts=contacts,MissingNativeOwner=actualOwner is null,ObservedMovieFrames=movie.Frames,
            PerEventWorkingRecordsObserved=true,PostRoundRetainedGlobalUsed=false,OrdinaryAndTracedDomainEqual=true,ObserverSaved=false,SourceFidelityQualified=false,CampaignComplete=false,
            AssistedNativeComponent=true,OriginalCpuExecuted=false};
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
