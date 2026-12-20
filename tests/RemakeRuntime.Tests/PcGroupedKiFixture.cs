using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// Assisted component evidence only. Public menu/order semantics and all actual
// resulting physical rows are retained; this is not earned campaign ancestry.
internal static class PcGroupedKiFixture
{
    internal static object Export(PcContent content,string output)
    {
        output=Path.GetFullPath(output);if(Directory.Exists(output)||File.Exists(output))throw new IOException("Preserve earlier grouped Ki evidence.");
        var data=content.Data;var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
        // Natural campaign venue: recruited Earth humans can join Gohan and
        // Piccolo before the source five-Saibaman encounter19 on map5.
        // Direct venue/party/high-stat setup is declared component assistance,
        // never an earned campaign prefix or a replacement enemy roster.
        game.State.Map=5;game.State.X=1312;game.State.Y=1178;game.State.Facing=1;game.State.WorldPlayerGroup=data.Map(5).PlayerGroup;game.State.FieldTravel=null;
        game.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];
        foreach(var curve in Enumerable.Range(3,4))game.State.Party.Add(PcFighter.Create(data,data.EarthReturn.HumanActors[curve-3],curve,8));
        var casterIndex=game.State.Party.FindIndex(p=>p.Id==10);if(casterIndex<0)throw new InvalidDataException("Natural recruited Earth roster does not contain actor10.");
        var caster=game.State.Party[casterIndex];
        foreach(var player in game.State.Party){player.Hp=player.MaxHp=60000;player.Ki=player.MaxKi=60000;player.Bp=1000;}
        game.BeginBattle(19);
        foreach(var enemy in game.State.Battle!.Enemies){enemy.Hp=enemy.MaxHp=60000;enemy.Bp=1000;enemy.Ki=0;enemy.Attack=enemy.Defense=1;enemy.Style=5;}
        game.State.Hand[0]=new(8,8,5);
        void Require(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
        string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        const int skill=1;var resolved=data.ResolveAction(caster.Id,skill,game.State.Hand[0].Attack);
        var available=game.AvailableSkills(casterIndex,0).ToArray();var offered=game.BattleOrderTargets(casterIndex,0,skill).ToArray();
        Require(game.State.Battle.Enemies.Count==5,"Actual Saiyan encounter19 must supply five real enemies.");
        Require(available.Contains(skill)&&offered.Contains(PcSession.AllBattleTargets)&&PcAttackGroups.Forced(resolved.ActionId),"The actual declared Ki card/menu must offer this forced all-target skill.");
        var before=game.Save();var beforePlayers=game.State.Party.Select(p=>p.ToRecord(data)).ToArray();var beforeEnemies=game.State.Battle.Enemies.Select(p=>p.ToRecord(data)).ToArray();
        var formations=game.State.Battle.Enemies.Select(p=>p.FormationSlot).ToArray();var identities=game.State.Battle.Enemies.Select(p=>p.Id).ToArray();var hand=game.State.Hand.ToArray();var cost=game.SkillCost(casterIndex,0,skill);
        var copy=PcSession.Restore(content,before);Require(copy.Save()==before,"Public grouped predecessor must be canonical.");
        PcOrder[] orders=[new(casterIndex,0,skill,PcSession.AllBattleTargets)];game.CommitRound(orders);copy.CommitRound(orders);
        var after=game.Save();Require(copy.Save()==after&&PcSession.Restore(content,after).Save()==after,"Public grouped order must retain its exact canonical saved future.");
        var battle=game.State.Battle??throw new InvalidOperationException("Public group lost its battle owner.");
        var casts=battle.Events.Select((e,i)=>(Event:e,Index:i)).Where(v=>!v.Event.EnemyActor&&v.Event.Actor==casterIndex&&v.Event.Kind==PcBattleEventKind.GroupAttack).ToArray();
        var contacts=battle.Events.Select((e,i)=>(Event:e,Index:i)).Where(v=>!v.Event.EnemyActor&&v.Event.Actor==casterIndex&&v.Event.Action==resolved.ActionId&&v.Event.Kind==PcBattleEventKind.Damage).ToArray();
        Require(casts.Length==1&&contacts.Length==5&&contacts.Select(c=>c.Event.Target).SequenceEqual(Enumerable.Range(0,5).OrderBy(i=>formations[i])),"Actual public group must visit its five real physical targets once in formation order.");
        Require(identities.SequenceEqual(battle.Enemies.Select(p=>p.Id)),"This bounded source packet cannot alias a transformed or switched recipient.");
        Require(game.State.Party[casterIndex].Ki==beforePlayers[casterIndex].CurrentKi-cost&&!battle.Events.Any(e=>!e.EnemyActor&&e.Actor==casterIndex&&e.Kind is PcBattleEventKind.FollowUp or PcBattleEventKind.Pursuit),"Public group must debit Ki once without extra continuations.");
        var flags=data.BattleArtwork!.MapFlags[game.State.Map];
        // The old event payload has no per-contact rank. Explicit conversion
        // result fixtures cover all keys; no rank is guessed from damage.
        var cases=contacts.SelectMany((c,n)=>Enumerable.Range(0,5).Select(result=>new{Actor=beforePlayers[casterIndex].CardId,CasterIndex=casterIndex,Recipient=identities[c.Event.Target],Action=(int)resolved.ActionId,Enemy=false,Air=game.State.Flying,Flags=(int)flags,Favorite=(int)beforePlayers[casterIndex].FavoriteCardStyle,Result=result,GroupPhase=n==0?1:2,PhysicalTarget=c.Event.Target,FormationSlot=formations[c.Event.Target],NativeEvent=c.Index,Map=game.State.Map,Terrain=(int)data.Map(game.State.Map).TerrainAt(game.State.X,game.State.Y)})).ToArray();
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"before.pcsave.json"),before,new UTF8Encoding(false));File.WriteAllText(Path.Combine(output,"after.pcsave.json"),after,new UTF8Encoding(false));
        var packet=new{Format="grouped-ki-source-fixture-1",Content=content.Identity,AssistedFixture=true,OriginalCpuExecuted=false,RomRead=false,WholeCampaignAccepted=false,
            Assistance="Map5 actual Saiyan-contact pose1312/1178 and natural recruited Earth roster (Gohan/Piccolo/sourceHumanActors); direct public BeginBattle19 instead of earned story history; party and actual source enemies HP/maxHP60000 and BP1000, partyKi/maxKi60000; card0=8/8/Ki5; enemiesKi0/card1/1/Ki5. No enemy identity/formation/body/favorite/target/result/RNG substitution.",
            NaturalVenue=new{Map=5,X=1312,Y=1178,Encounter=19,CasterIndex=casterIndex,CasterName=data.Actor(caster.Id).Name,Recruitment=data.EarthParty.Recruits.Where(r=>r.Curves.Contains(caster.Curve!.Value)).ToArray(),HumanActors=data.EarthReturn.HumanActors,SourceOwners=new[]{"PcEarthReturnSession.EnterSaiyanEarth","PcEarthPartySession.ContinueRecruitmentDialogue","PcSaiyanArrivalSession.ContinueAfterFirstSaibaman"},EarnedCampaignHistory=false},
            NativeRuntimeSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location))),BeforeSha256=Hash(before),AfterSha256=Hash(after),Available=available,Targets=offered,Orders=orders,Resolved=resolved,ActionDefinition=data.Actions.Single(a=>a.Id==resolved.ActionId),Effect=resolved.ActionId+31,Hand=hand,
            BeforePlayers=beforePlayers,BeforeEnemies=beforeEnemies,BeforeFormations=formations,AfterPlayers=game.State.Party.Select(p=>p.ToRecord(data)).ToArray(),AfterEnemies=battle.Enemies.Select(p=>p.ToRecord(data)).ToArray(),AfterFormations=battle.Enemies.Select(p=>p.FormationSlot).ToArray(),Events=battle.Events,
            PublicGroupCasts=casts.Length,RealTargetContacts=contacts.Length,KiCost=cost,ActualKiBefore=beforePlayers[casterIndex].CurrentKi,ActualKiAfter=game.State.Party[casterIndex].Ki,
            GroupedSkillVisuals=contacts.Count(c=>battle.SkillVisuals?.ContainsKey(c.Index)==true),CaseScope="All5 declared visual-result fixtures for each actual contact/recipient; result rank is not inferred from old generic events.",Cases=cases};
        File.WriteAllText(Path.Combine(output,"source-cases.json"),JsonSerializer.Serialize(packet,new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
        return new{Passed=true,Stage="PublicGroupedKiSourceFixture",Content=content.Identity,Actor=beforePlayers[casterIndex].CardId,CasterName=data.Actor(caster.Id).Name,CasterIndex=casterIndex,Action=resolved.ActionId,Effect=resolved.ActionId+31,NaturalVenueMap=5,NaturalEncounter=19,ActualRecipientIdentities=identities,ActualFormationSlots=formations,PublicGroupCasts=casts.Length,RealContacts=contacts.Length,SourceCases=cases.Length,GroupedSkillVisuals=contacts.Count(c=>battle.SkillVisuals?.ContainsKey(c.Index)==true),AssistedFixture=true,CampaignAccepted=false,OriginalCpuExecuted=false,Output=output};
    }
}
