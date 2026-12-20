using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

// A first actual ordinary-Namek input for a reusable selected-Ki owner/template.
// Not a new pair-specific scene and not an earned campaign checkpoint.
internal static class PcNamekBarrageFixtureChecks
{
    internal static object Run(PcContent content,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh Namek barrage fixture folder.");Directory.CreateDirectory(destination);
        var checks=0;var futures=0;var data=content.Data;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Canonical native Namek barrage predecessor");action(g);action(copy);Check(g.Save()==copy.Save(),"Exact public Namek barrage saved future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Canonical native Namek barrage successor");futures++;}
        var game=PcSession.New(content,1234,skipOpening:true);game.State.TestAssisted=true;
        game.State.Map=9;game.State.X=640;game.State.Y=256;game.State.WorldPlayerGroup=1;
        game.State.Party=[PcFighter.Create(data,9,1,5),PcFighter.Create(data,10,3,10)];
        var map=data.Map(9);var cameraX=Math.Clamp(game.State.X-128,0,Math.Max(0,map.Width-256));var cameraY=Math.Clamp(game.State.Y-120,0,Math.Max(0,map.Height-224));
        var encounterRegion=map.Regions.FirstOrDefault(r=>(cameraX>>8)>=r.MinX&&(cameraX>>8)<((r.MaxX+1)&255)&&(cameraY>>8)>=r.MinY&&(cameraY>>8)<((r.MaxY+1)&255));
        Check(!game.State.Flying&&Enumerable.Range(-4,9).All(yy=>Enumerable.Range(-4,9).All(xx=>map.TerrainAt(game.State.X+xx*4,game.State.Y+yy*4)==0)),"Actual standing tile and collision footprint are ordinary ground, not water/flying-only terrain");
        Check(encounterRegion is{Rate:>0}&&encounterRegion.Groups.Contains(19),"Exact camera-based encounter region at actual ground position supplies19");
        Check(game.VisibleNpcs.All(n=>Math.Abs(n.X-game.State.X)>n.HalfWidth+16||Math.Abs(n.Y-game.State.Y)>n.HalfHeight+16)&&game.VisibleObjects.All(o=>Math.Abs(o.X-game.State.X)>o.HalfWidth+16||Math.Abs(o.Y-game.State.Y)>o.HalfHeight+16),"Actual nearby NPC/object collision footprint is clear");
        Step(game,g=>Check(g.Move(1,0),"Public walking can advance on selected ordinary Namek ground"));Check(game.State is{Map:9,X:641,Y:256,Flying:false,Phase:PcPhase.Field},"Real ground step has no water/door/story substitution");
        Step(game,g=>Check(g.Move(-1,0),"Public walking can return on selected ordinary Namek ground"));Check(game.State is{Map:9,X:640,Y:256,Flying:false,Phase:PcPhase.Field},"Real return step retains qualified field control");
        Step(game,g=>g.BeginBattle(19));var battle=game.State.Battle!;
        Check(battle.Enemies.Select(e=>e.Id).SequenceEqual(new[]{6,6,6,6,6}),"Actual five Saibaman source formation");
        var originalParty=JsonSerializer.Serialize(game.State.Party);var originalEnemies=JsonSerializer.Serialize(battle.Enemies);var originalHand=JsonSerializer.Serialize(game.State.Hand);
        var declaredSeed=(game.State.AttackRandom,game.State.DefenseRandom);
        // Declared isolated component assistance: HP buffer keeps actual order
        // observable; source sleep suppresses unrelated opposing actions. Leave
        // all BP/levels/Ki/maxKi/RNG/positions/formation and economy unchanged.
        foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;}
        foreach(var enemy in battle.Enemies){enemy.Hp=enemy.MaxHp=60000;enemy.Status=129;}
        game.State.Hand[0]=game.State.Hand[0] with{Attack=5,Style=5};
        Check(declaredSeed==(game.State.AttackRandom,game.State.DefenseRandom),"Fixture assistance does not change native random state");
        var resolved=game.Data.ResolveAction(9,1,5);var available=game.AvailableSkills(0,0).ToArray();var targets=game.BattleOrderTargets(0,0,1).ToArray();
        var menuWitness=new{Actor=game.State.Party[0].Id,game.State.Party[0].Level,game.State.Party[0].Ki,game.State.Party[0].MaxKi,Favorite=game.State.Party[0].ToRecord(data).FavoriteCardStyle,Card=game.State.Hand[0],Resolved=resolved,Available=available,Targets=targets};
        var menuDiagnostic=JsonSerializer.Serialize(menuWitness);File.WriteAllText(Path.Combine(destination,"menu-input.json"),JsonSerializer.Serialize(menuWitness,new JsonSerializerOptions{WriteIndented=true}));
        Check(resolved is{ActionId:3,KiCost:4},"Source Gohan slot1/selector39 Attack5 resolves raw3/fourKi: "+menuDiagnostic);
        Check(available.Contains(1),"Constructed Gohan can afford and publicly select barrage: "+menuDiagnostic);
        Check(targets.Contains(0),"Public barrage offers actual chosen enemy0: "+menuDiagnostic);
        var players=game.State.Party.Select(p=>p.ToRecord(data)).ToArray();var enemies=battle.Enemies.Select(e=>e.ToRecord(data)).ToArray();
        var selectedRecord=JsonSerializer.Deserialize<BattleRecord>(JsonSerializer.Serialize(players[0]))!;
        selectedRecord.ActionId=3;selectedRecord.CardAttack=game.State.Hand[0].Attack;selectedRecord.CardDefense=game.State.Hand[0].Defense;selectedRecord.Mode=5;selectedRecord.Control=128;
        selectedRecord.ActionMetadata=resolved.Metadata;selectedRecord.ActionScale=resolved.Scale;
        var before=game.Save();var beforePath=Path.Combine(destination,"gohan9-namek-barrage.before.pcsave.json");File.WriteAllText(beforePath,before);
        var stock=JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty});var ki=game.State.Party[0].Ki;
        Step(game,g=>g.CommitRound([new(0,0,1,0)]));battle=game.State.Battle!;
        var index=battle.Events.FindIndex(e=>!e.EnemyActor&&e.Actor==0&&e.Target==0&&e.Action==3&&e.Kind==PcBattleEventKind.Damage);
        Check(index>=0&&game.State.Party[0].Ki==ki-4,"Actual public chosen-target Gohan barrage executes with one original Ki debit");
        Check(stock==JsonSerializer.Serialize(new{game.State.Inventory,game.State.Zeni,game.State.StoredParty}),"Fixture cast preserves stock, money and stored roster");
        var afterPath=Path.Combine(destination,"gohan9-namek-barrage.after.pcsave.json");File.WriteAllText(afterPath,game.Save());
        var retainedModifier=battle.RetainedAttackModifier;
        var exactOwner=battle.SkillVisuals?.GetValueOrDefault(index);while(battle.EventCursor<index)Step(game,g=>g.AdvanceEvent());
        Step(game,g=>g.BeginBattlePresentation());var shown=battle.Presentation!;
        if(exactOwner is null)Check(shown.SkillClip is null&&shown.MotionClip is null&&shown.Frames==42,"Current missing selected Ki owner visibly uses its honest42frame fallback");
        var terrain=data.Map(9).TerrainAt(game.State.X,game.State.Y);var art=data.BattleArtwork!;var background=game.ScriptedBattleBackground??art.BackgroundIndex(9,terrain);
        var packet=new{ContentIdentity=content.Identity,NativeCheckpoint=beforePath,NativeCheckpointSha256=Hash(File.ReadAllBytes(beforePath)),AfterCheckpoint=afterPath,AfterCheckpointSha256=Hash(File.ReadAllBytes(afterPath)),
            Map=game.State.Map,MapFlags=art.MapFlags[9],X=game.State.X,Y=game.State.Y,Terrain=terrain,GroundStandingQualified=true,CameraX=cameraX,CameraY=cameraY,CameraRegion=encounterRegion,ReachabilityScope="Actual public two-step ground/collision and exact camera-region check; assisted placement, not an earned route.",BackgroundIndex=background,VenueSha256=Hash(content.Pixels(art.Backgrounds[background])),Encounter=19,Air=false,
            Actor=9,Action=3,Effect=0x22,Skill=1,Card=0,Target=0,PlayerIndex=0,SelectedEnemyIndex=0,SelectedEnemyIdentity=enemies[0].CardId,Resolved=resolved,
            Hand=JsonSerializer.Deserialize<JsonElement>(before).GetProperty("Hand"),Players=players,Enemies=enemies,
            SelectedActorRecord=selectedRecord,SelectedTargetRecord=enemies[0],SelectedActorFamily=art.Poses!.Families[9],SelectedTargetFamily=art.Poses.Families[6],SelectedActorAttributes=art.LargeActors[9],SelectedTargetAttributes=art.LargeActors[6],
            SourceFlow14C7=2,SourceFlowQualification="Ordinary chosen-only raw3 OR02 from qualified17 entry; no grouped bits. Source miss forces14D3=1 independently of retained prepass modifier.",Formations=battle.Enemies.Select(e=>e.FormationSlot).ToArray(),
            ActualEvents=battle.Events,ActualEventIndex=index,ActualRetainedModifier=retainedModifier,FinalModifierQualification="After-round last-global diagnostic only; may belong to a later ally attack. Not proof of the Gohan event modifier.",ActualVisual=exactOwner,ObservedMovie=new{shown.SkillClip,shown.MotionClip,shown.Frames,shown.PlayerIdentity,shown.EnemyIdentity},
            DeclaredNewGameSeed=1234,AssistedComponent=true,DeclaredFixtureLevels=new{Gohan=5,Krillin=10},PublicSkillDiagnostics=menuWitness,DeclaredAssistance=new{MapAndRoster=true,PartyHpBuffer=60000,EnemyHpBuffer=60000,EnemyStatus=129,CardAttack=5,CardStyle=5,OriginalParty=originalParty,OriginalEnemies=originalEnemies,OriginalHand=originalHand},
            RandomStateEdited=false,StatsOtherThanHpEdited=false,StockEdited=false,CampaignAncestry="Declared assisted native ordinary-Namek component; no earned campaign prefix or import.",SceneAllocationRequired=false};
        var packetPath=Path.Combine(destination,"gohan9-namek-barrage.records.json");File.WriteAllText(packetPath,JsonSerializer.Serialize(packet,new JsonSerializerOptions{WriteIndented=true}));
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,PublicCasts=1,Packet=packetPath,PacketSha256=Hash(File.ReadAllBytes(packetPath)),MissingNativeOwner=exactOwner is null,ObservedMovieFrames=shown.Frames,ExpectedMissingFallbackFrames=42,
            SourceFidelityQualified=false,CampaignComplete=false,AssistedNativeComponent=true,OriginalCpuExecuted=false};
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
