using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcNormalMenuSkillFixture
{
    internal static object Export(PcContent content,string freshDirectory)
    {
        var directory=Path.GetFullPath(freshDirectory);if(Directory.Exists(directory)||File.Exists(directory))throw new IOException("Choose a fresh assisted Raditz fixture directory.");
        var checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        string Hash(byte[] value)=>Convert.ToHexString(SHA256.HashData(value));
        string Fighters(PcSession game)=>Json(game.State.Party.Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Level,p.Experience,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Defense,p.Status,p.Unavailable}));
        var game=PcSession.New(content,skipOpening:true);var initial=game.Save();var initialFighters=Fighters(game);var initialStock=Json(game.State.Inventory);var initialStored=Json(game.State.StoredParty);var initialHand=Json(game.State.Hand);
        var npc=game.VisibleNpcs.Single(n=>n.TriggerScript==1);var nearX=npc.X;var nearY=npc.Y+npc.HalfHeight+7;
        // Same bounded public-contact recipe as FirstMapDefeatChecks. These
        // are the only direct writes: assisted label and nearby field position.
        game.State.TestAssisted=true;game.State.X=nearX;game.State.Y=nearY;
        var near=game.Save();var initialNode=JsonNode.Parse(initial)!.AsObject();var nearNode=JsonNode.Parse(near)!.AsObject();
        var directChanges=initialNode.Select(p=>p.Key).Union(nearNode.Select(p=>p.Key)).Where(k=>!JsonNode.DeepEquals(initialNode[k],nearNode[k])).Order().ToArray();
        Check(directChanges.All(k=>k is "TestAssisted" or "X" or "Y"),"Only the explicit assisted label and contact approach position change directly");
        Check(game.State is{Map:0,RoomDoor:null,Flying:false,Phase:PcPhase.Field,Story:null,Battle:null}&&game.State.Party.Select(p=>p.Id).SequenceEqual(new[]{0,1}),"Unmodified new-game Goku/Piccolo roster approaches the actual outdoor Raditz NPC");
        var copy=PcSession.Restore(content,near);Check(copy.Save()==near,"Assisted approach saves canonically");
        var moved=game.Move(0,-1);var copiedMove=copy.Move(0,-1);
        Check(moved==copiedMove&&game.Save()==copy.Save(),"The same public north input reaches the same saved native contact");
        Check(game.State is{Map:0,RoomDoor:null,Flying:false,Phase:PcPhase.Battle,Story.Stage:PcStoryStage.RaditzBattle,Battle:{Encounter:5,RaditzStage:PcRaditzStage.Free,Round:1}}&&game.State.Battle.Enemies is[{Id:2}],"Public NPC trigger1 creates the real free/unheld Raditz story battle");
        Check(Fighters(game)==initialFighters&&Json(game.State.Inventory)==initialStock&&Json(game.State.StoredParty)==initialStored&&Json(game.State.Hand)==initialHand,"Contact preserves the actual starting fighter resources, roster, inventory and player cards");
        var map=content.Data.Map(game.State.Map);var terrain=(int)map.TerrainAt(game.State.X,game.State.Y);var flags=(int)content.Data.BattleArtwork!.MapFlags[game.State.Map];
        var background=game.ScriptedBattleBackground??content.Data.BattleArtwork.BackgroundIndex(game.State.Map,terrain);
        Check(flags==0&&background is >=0 and <20,"Background and flags derive from the actual native battle boundary");
        var checkpoint=Path.Combine(directory,"raditz-free.pcsave.json");var context=Path.Combine(directory,"raditz-free.records.json");var saved=game.Save();
        Check(PcSession.Restore(content,saved).Save()==saved,"Exact free-Raditz checkpoint restores canonically");
        var party=game.State.Party.Select((p,i)=>new{Index=i,Record=BattleRecordSnapshot.FromRecord(p.ToRecord(content.Data))}).ToArray();
        var enemies=game.State.Battle!.Enemies.Select((p,i)=>new{Index=i,Record=BattleRecordSnapshot.FromRecord(p.ToRecord(content.Data))}).ToArray();
        Check(party.Select(p=>p.Record.CardId).SequenceEqual(new byte[]{0,1})&&party.All(p=>(p.Record.SlotFlags&64)!=0)&&enemies is[{Index:0,Record.CardId:2}],"Export exact ready native indexed Goku0/Piccolo1 and Raditz2 records");
        Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"new-game-before-assisted-contact.pcsave.json"),initial);File.WriteAllText(Path.Combine(directory,"assisted-near-contact.pcsave.json"),near);File.WriteAllText(checkpoint,saved);
        var checkpointHash=Hash(File.ReadAllBytes(checkpoint));Check(checkpointHash==Hash(Encoding.UTF8.GetBytes(saved)),"Written diagnostic checkpoint has the exact canonical model bytes");
        File.WriteAllText(context,Json(new{NativeCheckpoint=checkpoint,NativeCheckpointSha256=checkpointHash,ContentIdentity=content.Identity,Map=game.State.Map,Flags=flags,Air=game.State.Flying,Terrain=terrain,BackgroundIndex=background,Encounter=game.State.Battle.Encounter,StoryStage=game.State.Story!.Stage.ToString(),RaditzStage=game.State.Battle.RaditzStage.ToString(),Party=party,Enemies=enemies,ExactNativeRecordModel=true,OriginalWramSnapshot=false,DeclaredAssistedBoundary=true,EarnedCampaignCheckpoint=false,PublicNpcTrigger=1,PublicContactMoves=1,DirectChanges=directChanges,RosterEdited=false,InventoryEdited=false,StatsEdited=false,CardsEdited=false,CountersEdited=false}));
        return new{Passed=true,Checks=checks,Checkpoint=checkpoint,CheckpointSha256=checkpointHash,Context=context,ContextSha256=Hash(File.ReadAllBytes(context)),ContentIdentity=content.Identity,Map=game.State.Map,Flags=flags,Terrain=terrain,BackgroundIndex=background,Encounter=5,RaditzStage="Free",PublicNpcTrigger=1,PublicContactMoves=1,Moved=moved,Approach=new{X=nearX,Y=nearY},Contact=new{game.State.X,game.State.Y},ActualPartyIds=party.Select(p=>(int)p.Record.CardId).ToArray(),DirectChanges=directChanges,DeclaredAssistedBoundary=true,EarnedCampaignCheckpoint=false,RosterEdited=false,InventoryEdited=false,StatsEdited=false,CardsEdited=false,CountersEdited=false,OriginalCpuExecuted=false,RuntimeRomRequired=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,CampaignComplete=false};
    }
}
