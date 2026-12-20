using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcChargedBeamFixtureChecks
{
    internal static object Run(PcContent content,string nativeContext,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh charged-beam fixture folder.");
        Directory.CreateDirectory(destination);
        static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var inputBytes=File.ReadAllBytes(nativeContext);using var inputDocument=JsonDocument.Parse(inputBytes);var input=inputDocument.RootElement;
        var checkpoint=input.GetProperty("NativeCheckpoint").GetString()!;var checkpointBytes=File.ReadAllBytes(checkpoint);
        var originalAfter=input.GetProperty("AfterCheckpoint").GetString()!;var originalAfterBytes=File.ReadAllBytes(originalAfter);
        var checks=0;var futures=0;var cases=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Canonical(PcSession session)
        {var save=session.Save();Check(PcSession.Restore(content,save).Save()==save,"Canonical charged-beam native save");}
        void Step(PcSession session,Action<PcSession> action)
        {
            var saved=session.Save();var loaded=PcSession.Restore(content,saved);Check(loaded.Save()==saved,"Exact charged-beam public predecessor");
            action(session);action(loaded);Check(session.Save()==loaded.Save(),"Exact charged-beam public saved future");Canonical(session);futures++;
        }
        Check(Hash(checkpointBytes)==input.GetProperty("NativeCheckpointSha256").GetString()&&
            Hash(originalAfterBytes)==input.GetProperty("AfterCheckpointSha256").GetString(),"Immutable14467 public before/after fixture hashes");
        Check(input.GetProperty("Actor").GetInt32()==61&&input.GetProperty("Action").GetInt32()==7&&input.GetProperty("SelectedEnemyIdentity").GetInt32()==38&&
            input.GetProperty("SelectedEnemyIndex").GetInt32()==1&&input.GetProperty("SourceSelectionFinish").GetBoolean(),"Original selected Piccolo61 raw7 against Lu38 slot1 with qualified selection finish");
        var sourceSave=System.Text.Encoding.UTF8.GetString(checkpointBytes);var anchor=PcSession.Restore(content,sourceSave);Canonical(anchor);
        Check(anchor.State is{Map:22,X:2240,Y:1256,Flying:false,TestAssisted:true,Phase:PcPhase.Battle,Battle.Encounter:68}&&
            anchor.State.Party is{Count:1}&&anchor.State.Party[0] is{Id:61,Curve:2,Level:37,Ki:143,Bp:190000,PowerCard:null},"Exact existing assisted native field/battle/roster input");
        var items=new[]{6,5}.Where(item=>anchor.State.Inventory.Any(i=>i.Id==item)).ToArray();
        Check(items.Contains(6),"Original fixture actually holds the BP50% card");
        var skippedItems=new[]{6,5}.Except(items).ToArray();
        foreach(var item in items)Export(item);
        Check(Hash(File.ReadAllBytes(checkpoint))==Hash(checkpointBytes)&&Hash(File.ReadAllBytes(originalAfter))==Hash(originalAfterBytes)&&
            Hash(File.ReadAllBytes(nativeContext))==Hash(inputBytes),"All retained input files remain read-only");
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,ActualFixtureCases=cases.Count,ActuallyHeldItems=items,AbsentItemsSkipped=skippedItems,Cases=cases,
            ParentNativeContext=Path.GetFullPath(nativeContext),ParentNativeContextSha256=Hash(inputBytes),ParentCheckpoint=Path.GetFullPath(checkpoint),ParentCheckpointSha256=Hash(checkpointBytes),
            NewDirectStateEdits=false,InventoryInjected=false,RandomStateEdited=false,ExtraFieldOrBattleClockTicks=0,PostRoundRetainedGlobalUsed=false,
            AssistedRetainedNativeComponent=true,CampaignComplete=false,SourceVisualFidelityQualified=false,OriginalCpuExecuted=false};
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;

        void Export(int item)
        {
            var folder=Path.Combine(destination,"held-item"+item);Directory.CreateDirectory(folder);
            var game=PcSession.Restore(content,sourceSave);var original=game.Save();
            var slot=game.State.Inventory.FindIndex(i=>i.Id==item);var inventory=game.State.Inventory.ToArray();var beforePower=game.State.Party[0].Bp;
            var backup=game.State.Party[0].BattlePowerBackup;var random=(game.State.AttackRandom,game.State.DefenseRandom);var ticks=game.State.Ticks;
            var expectedStock=inventory.Where((_,i)=>i!=slot).ToArray();
            Check(game.BattleItemTargets(slot).Contains(0),"Actually held BP card publicly offers Piccolo");
            var itemControl=PcSession.Restore(content,original);var itemResult=game.UseBattleItem(slot,0);var controlResult=itemControl.UseBattleItem(slot,0);
            Check(itemResult==controlResult&&game.Save()==itemControl.Save(),"Public BP-card result and canonical saved future are deterministic");Canonical(game);futures++;
            Check(game.State.Inventory.SequenceEqual(expectedStock)&&game.State.Inventory.Count==inventory.Length-1&&game.State.Party[0].PowerCard==item&&
                game.State.Party[0].Bp==(item==6?285000:237500)&&game.State.Party[0].BattlePowerBackup==backup&&itemResult.PowerChange==game.State.Party[0].Bp-beforePower,
                "Exactly the held stock card is consumed and its original BP increase/backup marker retained");
            Check(random==(game.State.AttackRandom,game.State.DefenseRandom)&&ticks==game.State.Ticks,"Public BP card does not change either RNG or the clock");
            string ItemDomain(string save)
            {
                var node=JsonNode.Parse(save)!.AsObject();node.Remove("Inventory");var fighter=node["Party"]![0]!.AsObject();fighter.Remove("Bp");fighter.Remove("PowerCard");return node.ToJsonString();
            }
            Check(ItemDomain(original)==ItemDomain(game.Save()),"Public BP card changes only its stock entry, casterBP and source BP-card marker");
            var preItemPath=Path.Combine(folder,"before-item.pcsave.json");File.WriteAllText(preItemPath,original);
            var before=game.Save();var beforePath=Path.Combine(folder,"before-cast.pcsave.json");File.WriteAllText(beforePath,before);
            var resolved=game.Data.ResolveAction(61,1,game.State.Hand[0].Attack);
            Check(resolved is{ActionId:7,KiCost:4}&&game.AvailableSkills(0,0).Contains(1)&&game.BattleOrderTargets(0,0,1).Contains(1),"Charged Piccolo retains the same legal chosen-only raw7 menu order");
            var plain=PcSession.Restore(content,before);var restored=PcSession.Restore(content,before);PcOrder[] orders=[new(0,0,1,1)];
            var hand=game.State.Hand.ToArray();var ki=game.State.Party[0].Ki;var stock=JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty});
            plain.CommitRound(orders);var contacts=game.CommitRoundWithKiTrace(orders);var replay=restored.CommitRoundWithKiTrace(orders);
            Check(game.Save()==plain.Save()&&game.Save()==restored.Save()&&contacts.SequenceEqual(replay),"Plain, traced and restored-traced charged orders have byte-identical gameplay and exact event observations");Canonical(game);futures++;
            Check(contacts.Count==1,"One actual selected raw7 contact: "+JsonSerializer.Serialize(contacts));
            var contact=contacts[0];var battle=game.State.Battle!;var eventIndex=contact.EventIndex;var observed=battle.Events[eventIndex];
            Check(contact is{Actor:0,Target:1,CasterIdentity:61,TargetIdentity:38,EnemyFormation:1,Map:22,Flags:1,Air:false,Action:7,FlowFlags:2}&&
                observed is{Actor:0,Target:1,EnemyActor:false,Action:7,Kind:PcBattleEventKind.Damage},"Observation belongs to actual charged Piccolo raw7 against physical Lu slot1");
            Check(contact.RawHits is >=0 and <=4&&contact.Rank is >=0 and <=4&&contact.Modifier is >=1 and <=4&&contact.RawDamage is >=0 and <=0xFFFFFF&&
                contact.Missed==(contact.RawHits==0)&&(contact.RawHits!=0||contact.Modifier==1)&&contact.Damage==observed.Damage&&contact.Ko==observed.Ko,
                "Exact full result/damage/latch/staged observation uses the emitted event, with no rank clamp or guessed profile");
            Check(game.State.Party[0].Ki==ki-4&&game.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&stock==JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty}),
                "Charged cast retains its single four-Ki debit/card removal and preserves stock/economy/stored fighters");
            var players=JsonSerializer.Deserialize<BattleRecord[]>(contact.PlayerRecordsJson!)!;var enemies=JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemyRecordsJson!)!;
            var actor=players[contact.Actor];var target=enemies[contact.Target];
            Check(actor.CardId==61&&target.CardId==38&&(actor.SlotFlags&32)!=0&&(target.SlotFlags&32)==0&&actor.BaseBattlePower==(item==6?285000:237500)&&
                actor.CurrentKi==143&&actor.ActionId==7&&actor.CardAttack==5&&actor.CardDefense==hand[0].Defense&&actor.Mode==5&&actor.ActionMetadata==resolved.Metadata&&actor.ActionScale==resolved.Scale,
                "Exact pre-contact working rows retain the public BP-card charged bit, actual BP, pre-debit Ki and selected side data");
            Check(target.CurrentHp-observed.Damage==battle.Hud!.Frames[eventIndex+1].Enemies[1].Hp,"First contact damage matches its precise HUD successor, independently of later physical follow-up");
            var afterPath=Path.Combine(folder,"after-cast.pcsave.json");File.WriteAllText(afterPath,game.Save());
            var visual=battle.SkillVisuals?.GetValueOrDefault(eventIndex);
            while(battle.EventCursor<eventIndex)Step(game,s=>s.AdvanceEvent());
            var frameCounter=unchecked((ushort)game.State.Ticks); // Palette service reads source $004F.
            using var beforeDocument=JsonDocument.Parse(before);
            var savedBefore=beforeDocument.RootElement;
            Check(frameCounter==unchecked((ushort)savedBefore.GetProperty("Ticks").GetInt64()),"Observed palette clock retains source $004F independently of resettable $0051");
            Step(game,s=>s.BeginBattlePresentation());var movie=game.State.Battle!.Presentation!;
            if(visual is null)Check(movie.SkillClip is null&&movie.MotionClip is null&&movie.Frames==42,"Current unqualified charged raw7 retains the real finite fallback");
            var renderedBefore=game.Save();var pixels=PcBattleRenderer.Render(game,includeTerrain:true);
            Check(pixels.Length==PcBattleRenderer.Width*PcBattleRenderer.Height*4&&game.Save()==renderedBefore,"Actual charged native presentation renders read-only");
            var art=game.Data.BattleArtwork!;var map=game.Data.Map(game.State.Map);var terrain=map.TerrainAt(game.State.X,game.State.Y);
            var background=game.ScriptedBattleBackground??art.BackgroundIndex(game.State.Map,terrain);
            Check(terrain==0&&background==input.GetProperty("BackgroundIndex").GetInt32(),"Charged cast retains the exact qualified ground venue");
            var profile=new{Hits=contact.RawHits,contact.Rank,contact.Modifier,contact.RawDamage,contact.Latch,contact.Staged};
            var profilesPath=Path.Combine(folder,"actual-profiles.json");File.WriteAllText(profilesPath,JsonSerializer.Serialize(new[]{profile},new JsonSerializerOptions{WriteIndented=true}));
            var packet=new{ContentIdentity=content.Identity,NativeCheckpoint=beforePath,NativeCheckpointSha256=Hash(File.ReadAllBytes(beforePath)),AfterCheckpoint=afterPath,AfterCheckpointSha256=Hash(File.ReadAllBytes(afterPath)),
                Map=game.State.Map,MapFlags=art.MapFlags[game.State.Map],X=game.State.X,Y=game.State.Y,Terrain=terrain,GroundStandingQualified=true,
                CameraX=input.GetProperty("CameraX"),CameraY=input.GetProperty("CameraY"),CameraRegion=input.GetProperty("CameraRegion"),BackgroundIndex=background,
                VenueSha256=Hash(content.Pixels(art.Backgrounds[background])),Encounter=battle.Encounter,Air=false,Actor=61,Action=7,Effect=0x26,Skill=1,Card=0,Target=1,PlayerIndex=0,SelectedEnemyIndex=1,SelectedEnemyIdentity=38,
                Resolved=resolved,Hand=JsonDocument.Parse(before).RootElement.GetProperty("Hand"),Players=players,Enemies=enemies,SelectedActorRecord=actor,SelectedTargetRecord=target,
                SelectedActorFamily=art.Poses!.Families[61],SelectedTargetFamily=art.Poses.Families[38],SelectedActorAttributes=art.LargeActors[61],SelectedTargetAttributes=art.LargeActors[38],
                SourceSelectionFinish=true,FrameCounter=(int)frameCounter,SourceFlow14C7=contact.FlowFlags,SourceFlowQualification="Exact event-scoped source-derived AttackScaleSetup flow from the real charged cast.",
                Formations=battle.Enemies.Select(e=>e.FormationSlot).ToArray(),ActualEvents=battle.Events,ActualEventIndex=eventIndex,ActualTrace=contact,ActualLocalResult=profile,ActualVisual=visual,
                ObservedMovie=new{movie.SkillClip,movie.MotionClip,movie.Frames,movie.PlayerIdentity,movie.EnemyIdentity},PublicBpCard=new{Item=item,OriginalSlot=slot,Result=itemResult,PreItemCheckpoint=preItemPath,PreItemCheckpointSha256=Hash(File.ReadAllBytes(preItemPath))},
                InheritedNativeContext=Path.GetFullPath(nativeContext),InheritedNativeContextSha256=Hash(inputBytes),InheritedCheckpoint=Path.GetFullPath(checkpoint),InheritedCheckpointSha256=Hash(checkpointBytes),
                AssistedComponent=true,DeclaredNewAssistance="None. The input retains its previously declared HP/status/card component assistance. This branch uses one actually held BP card and the same public chosen raw7 order.",
                DirectStateEdited=false,InventoryInjected=false,RandomStateEdited=false,ExtraClockTicks=0,PostRoundRetainedGlobalUsed=false,Profiles=profilesPath,ProfilesSha256=Hash(File.ReadAllBytes(profilesPath)),
                CampaignAncestry="Native continuation of an explicitly assisted retained14467 component. No earned NewGame or full-campaign claim.",SceneAllocationRequired=false};
            var packetPath=Path.Combine(folder,"piccolo61-charged-raw7.source-records.json");File.WriteAllText(packetPath,JsonSerializer.Serialize(packet,new JsonSerializerOptions{WriteIndented=true}));
            cases.Add(new{Item=item,PublicBpCardResult=itemResult,Packet=packetPath,PacketSha256=Hash(File.ReadAllBytes(packetPath)),Profiles=profilesPath,ProfilesSha256=Hash(File.ReadAllBytes(profilesPath)),
                NativeCheckpoint=beforePath,NativeCheckpointSha256=Hash(File.ReadAllBytes(beforePath)),AfterCheckpoint=afterPath,AfterCheckpointSha256=Hash(File.ReadAllBytes(afterPath)),
                ActualContact=contact,CurrentMissingOwner=visual is null,CurrentMovieFrames=movie.Frames,SourceVisualFidelityQualified=false,PublicBpCardUses=1,PublicCastBranches=1,PlainControlExecutions=1,RestoredTraceExecutions=1});
        }
    }
}
