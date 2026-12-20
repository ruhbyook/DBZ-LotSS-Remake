using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;

internal static class PcTimeFreezeFixtureChecks
{
    internal static object Run(PcContent content,string existingBattlePath,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh Time Freeze fixture output.");Directory.CreateDirectory(destination);
        var bytes=File.ReadAllBytes(existingBattlePath);var original=System.Text.Encoding.UTF8.GetString(bytes);var checks=0;var futures=0;
        string Hash(byte[] input)=>Convert.ToHexString(SHA256.HashData(input));
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        void Canonical(PcSession g){var save=g.Save();Check(PcSession.Restore(content,save).Save()==save,"Canonical native Time Freeze boundary");}
        var game=PcSession.Restore(content,original);Check(game.State is{Map:16,X:896,Y:2048,Flying:false,Battle:{Encounter:77,Round:1}}&&game.State.Party.Select(p=>p.Id).SequenceEqual(new[]{66,80})&&
            game.State.Battle.Enemies.Select(e=>(e.Id,e.FormationSlot)).SequenceEqual(new[]{(40,1),(37,2)}),"Exact emitted Ginyu pair: real Gohan/Vegeta identities and sparse Recoome/Guldo formation");
        var originalResources=JsonSerializer.Serialize(new{game.State.Party,game.State.Battle.Enemies,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom});
        var economy=JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty,game.State.StoredGravityWins});
        // Reuse the already-established PcGinyuFieldChecks action34 isolated
        // component assistance. This is not an earned or unedited round.
        game.State.Battle.Enemies[0].Hp=0;game.State.Party[1].Hp=0;var player=game.State.Party[0];player.Hp=player.MaxHp=60000;player.Bp=100;player.Ki=player.MaxKi=100;
        game.State.Hand[0]=new(1,8,0);var guldo=game.State.Battle.Enemies[1];guldo.Hp=guldo.MaxHp=60000;guldo.Bp=100000;guldo.Attack=5;guldo.Defense=8;guldo.Style=5;game.State.AttackRandom=1;
        guldo.ActionCursor=(byte)Enumerable.Range(0,6).First(c=>{var r=guldo.ToRecord(content.Data);r.ActionCursor=(byte)c;return PcEnemyActions.Resolve(content.Data,r,1).ActionId==34;});
        Check(guldo.Ki==270&&economy==JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty,game.State.StoredGravityWins}),"Declared fixture leaves Guldo Ki, economy, stored roster and gravity history unchanged");Canonical(game);
        var beforePath=Path.Combine(destination,"guldo-time-freeze.before.pcsave.json");File.WriteAllText(beforePath,game.Save());var before=game.Save();
        var plain=PcSession.Restore(content,before);var restored=PcSession.Restore(content,before);PcOrder[] orders=[new(0,0,0,1)];
        Check(game.AvailableSkills(0,0).Contains(0)&&game.BattleOrderTargets(0,0,0).Contains(1),"Actual legal public physical order leaves selected Guldo available to cast");
        plain.CommitRound(orders);var contacts=game.CommitRoundWithTimeFreezeTrace(orders);var loadedContacts=restored.CommitRoundWithTimeFreezeTrace(orders);
        Check(plain.Save()==game.Save()&&restored.Save()==game.Save()&&contacts.SequenceEqual(loadedContacts),"Nonsaved trace/plain/restored public round have byte-identical complete gameplay and contact snapshots");Canonical(game);futures++;
        var afterPath=Path.Combine(destination,"guldo-time-freeze.after.pcsave.json");File.WriteAllText(afterPath,game.Save());
        var battle=game.State.Battle!;var witness=new{contacts,battle.Events,Party=game.State.Party,Enemies=battle.Enemies};File.WriteAllText(Path.Combine(destination,"actual-contact-diagnostic.json"),JsonSerializer.Serialize(witness,new JsonSerializerOptions{WriteIndented=true}));
        Check(contacts.Count==1,"One scoped actual Time Freeze contact: "+JsonSerializer.Serialize(contacts));var contact=contacts[0];
        Check(contact is{EnemyCast:true,Grouped:false,PlayerIndex:0,EnemyIndex:1,EnemyFormation:2,Map:16,Air:false,Action:34}&&contact.Event is{EnemyActor:true,Actor:1,Target:0,Action:34,Damage:0,Missed:false,Kind:PcBattleEventKind.TimeFreeze},"Actual selected enemy/recipient slots and Time Freeze event");
        var actor=JsonSerializer.Deserialize<BattleRecord>(contact.ActorBeforeJson)!;var target=JsonSerializer.Deserialize<BattleRecord>(contact.TargetBeforeJson)!;var successor=JsonSerializer.Deserialize<BattleRecord>(contact.TargetAfterJson)!;
        Check(actor.CardId==37&&target.CardId==66&&actor.CurrentKi==270&&content.Data.ResolveAction(37,3,5).KiCost==10&&battle.Enemies[1].Ki==260,"Source10Ki spent exactly once by actual Guldo; original captured identities retained");
        var statusExpected=JsonSerializer.Deserialize<BattleRecord>(contact.TargetBeforeJson)!;PcGinyuControlSkills.Apply(34,(byte)contact.Latch,statusExpected,[statusExpected]);
        Check(JsonSerializer.Serialize(successor)==JsonSerializer.Serialize(statusExpected)&&successor.CurrentHp==target.CurrentHp&&battle.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Kind==PcBattleEventKind.StatusSkipped),"Actual latch/status4 successor and same-round skipped target order match qualified mechanics");
        Check(economy==JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty,game.State.StoredGravityWins}),"Actual status cast does not spend stock/money or alter stored roster/gravity history");
        var party=JsonSerializer.Deserialize<BattleRecord[]>(contact.PartyBeforeJson)!;var enemies=JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemiesBeforeJson)!;
        // Source85:89B8 waits for initialized actors before A435 applies status4.
        // Use the observed PRE-status records for source staging; retain the
        // native immediate successor separately instead of silently borrowing it.
        var art=content.Data.BattleArtwork!;var terrain=content.Data.Map(contact.Map).TerrainAt(game.State.X,game.State.Y);var arena=game.ScriptedBattleBackground??art.BackgroundIndex(contact.Map,terrain);
        var flow=AttackScaleSetup.Evaluate(34,(art.LargeActors[target.CardId]&128)!=0,(byte)contact.Staged,(byte)contact.Latch,0).FlowFlags;
        var normalized=new{Party=party.Select((r,i)=>new{Index=i,Record=r}),Enemies=enemies.Select((r,i)=>new{Index=i,Formation=battle.Enemies[i].FormationSlot,Record=r}),SelectedPlayerIndex=contact.PlayerIndex,SelectedEnemyIndex=contact.EnemyIndex,
            contact.Map,contact.Flags,contact.Air,Encounter=77,Terrain=terrain,BackgroundIndex=arena,SourceFlow14C7=(int)flow};
        while(battle.EventCursor<contact.EventIndex)game.AdvanceEvent();var fixedHud=game.BattleHud;Canonical(game);game.BeginBattlePresentation();Canonical(game);futures++;
        var presentation=battle.Presentation!;var missing=battle.SkillVisuals?.GetValueOrDefault(contact.EventIndex) is not{Scene:21};
        if(missing)Check(presentation is{SkillClip:null,MotionClip:null,Frames:42,PlayerIdentity:66,EnemyIdentity:37,EnemyAttacks:true},"Pre-owner actual Time Freeze visibly uses generic42 fallback in correct roles");
        var packet=new{ContentIdentity=content.Identity,InputCheckpoint=Path.GetFullPath(existingBattlePath),InputCheckpointSha256=Hash(bytes),NativeCheckpoint=beforePath,NativeCheckpointSha256=Hash(File.ReadAllBytes(beforePath)),AfterCheckpoint=afterPath,AfterCheckpointSha256=Hash(File.ReadAllBytes(afterPath)),
            NormalizedContext=normalized,Actor=37,Action=34,Effect=0x41,EnemyCast=true,SourceSide14C2=1,SelectedPlayerIndex=contact.PlayerIndex,SelectedEnemyIndex=contact.EnemyIndex,EnemyFormation=2,SelectedActorRecord=actor,SelectedTargetBeforeStatus=target,SelectedTargetRecord=target,SelectedTargetAfterStatus=successor,
            ActualLocalResult=new{Hits=contact.RawHits,Rank=contact.RawRank,RawDamage=contact.RawDamage,Damage24=contact.RawDamage,NativeModifier=contact.Modifier,Modifier=contact.RawHits==0?1:contact.Modifier,contact.Latch,contact.Staged},LocalResultObservedBeforeStatusHandler=true,SourceFlow14C7=(int)flow,SourceFlowQualification="Pure source-qualified AttackScaleSetup(action34,initial0) output, not a retained PC register; no Barrage OR02. Independent common-entry/group-flow pin must agree before source acceptance.",
            SourceSetupPhase="Observed native pre-status/pre-Ki records. Source85:89B8/A435 confirms status applies after actor readiness; source Ki-debit staging must be explicitly derived if needed.",ActualCasterKiBefore=actor.CurrentKi,ActualCasterKiAfter=battle.Enemies[1].Ki,ActualEvents=battle.Events,ActualEventIndex=contact.EventIndex,ActualTrace=contact,FixedPreEventHud=fixedHud,ObservedPresentation=new{presentation.Frames,presentation.SkillClip,presentation.PlayerIdentity,presentation.EnemyIdentity,presentation.EnemyAttacks},
            ActualVisual=battle.SkillVisuals?.GetValueOrDefault(contact.EventIndex),VenueSha256=Hash(content.Pixels(art.Backgrounds[arena])),DeclaredAssistance=new{Origin="PcGinyuFieldChecks action34 component fixture",OriginalResources=originalResources,OtherEnemyHp=0,OtherPlayerHp=0,PlayerHpAndMaxHp=60000,PlayerBp=100,PlayerKiAndMaxKi=100,GuldoHpAndMaxHp=60000,GuldoBp=100000,GuldoAttack=5,GuldoDefense=8,GuldoStyle=5,AttackRandom=1,guldo.ActionCursor},
            AssistedNativeComponent=true,EarnedCampaignCheckpoint=false,OriginalCpuExecuted=false,StatsCardsAndAttackSeedEdited=true,EconomyAndStoredRosterEdited=false,FiniteKiTrainingSessionUsed=false};
        var packetPath=Path.Combine(destination,"guldo-time-freeze.records.json");File.WriteAllText(packetPath,JsonSerializer.Serialize(packet,new JsonSerializerOptions{WriteIndented=true}));
        var profilePath=Path.Combine(destination,"actual-profiles.json");File.WriteAllText(profilePath,JsonSerializer.Serialize(new[]{new{Hits=contact.RawHits,Rank=contact.RawRank,RawDamage=contact.RawDamage,Damage24=contact.RawDamage,NativeModifier=contact.Modifier,Modifier=contact.RawHits==0?1:contact.Modifier,contact.Latch}},new JsonSerializerOptions{WriteIndented=true}));
        var bad=PcSession.Restore(content,before);var badSave=bad.Save();var rejected=false;try{_=bad.CommitRoundWithTimeFreezeTrace([new(0,0,0,-999)]);}catch(ArgumentException){rejected=true;}Check(rejected&&bad.Save()==badSave,"Detached trace preserves atomic invalid-order refusal");
        Check(Hash(File.ReadAllBytes(existingBattlePath))==Hash(bytes),"Existing source checkpoint remains read-only");
        return new{Passed=true,Checks=checks,SavedFutures=futures,PublicRounds=1,EnemyTimeFreezeCasts=contacts.Count,KiDebit=10,ActualLocalProfileObserved=true,Packet=packetPath,PacketSha256=Hash(File.ReadAllBytes(packetPath)),ActualProfiles=profilePath,MissingNativeMovie=missing,ObservedMovieFrames=presentation.Frames,AssistedNativeComponent=true,EarnedCampaignCheckpoint=false,OriginalCpuExecuted=false,CampaignComplete=false};
    }
}
