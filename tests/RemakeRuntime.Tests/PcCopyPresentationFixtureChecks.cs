using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCopyPresentationFixtureChecks
{
    // Declared component assistance constructs combat setup, then actual
    // public repeated Body Change/reorder acquires the Imite. No campaign claim.
    internal static object Run(PcContent content,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh Copy fixture folder.");Directory.CreateDirectory(destination);
        var checks=0;var futures=0;var captures=0;var casts=0;var data=content.Data;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> input)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Copy fixture predecessor canonical");input(g);input(copy);Check(g.Save()==copy.Save(),"Copy fixture exact public saved future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Copy fixture successor canonical");futures++;}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=17;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=1;
        game.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20),PcFighter.Create(data,0,0,20),PcFighter.Create(data,1,2,20)];
        Check(data.Map(17).Regions.Any(r=>r.Groups.Contains(63)),"Actual post-Ginyu regional63 supplies Imite");game.BeginBattle(63);
        Check(game.State.Battle!.Enemies.Select(e=>e.Id).SequenceEqual(new[]{5,5,5,28,28}),"Real encounter63 body list");
        void Prepare(int captain)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=300;p.Bp=1;p.Status=129;}game.State.Party[captain].Status=0;game.State.Party[captain].Bp=0x700000;
            foreach(var e in game.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}game.State.Hand[0]=new(8,8,5);
        }
        Prepare(0);Step(game,g=>g.CommitRound([new(0,0,4,0)]));captures++;Drain(game);
        Check(game.State.Party[0].Id==49&&game.State.Party.All(p=>p.Id!=5),"One cast does not claim Imite acquisition");
        Step(game,g=>g.ReorderParty([1,0,2,3]));Prepare(1);Step(game,g=>g.CommitRound([new(1,0,4,1)]));captures++;Drain(game);
        Check(game.State.Party[0] is{Id:5,BodyChangeOrigin:9}&&game.State.Battle!.BodyChange is{State:2,Player:1},"Actual repeated Body Change/reorder acquires Imite outside bound player1");
        var acquired=game.Save();var fixtures=new List<PcCopyPresentationSourceProbe.Fixture>();
        foreach(var self in new[]{false,true})foreach(var latch in new[]{1,2})
        {
            var g=PcSession.Restore(content,acquired);var b=g.State.Battle!;
            foreach(var p in g.State.Party){p.Status=129;p.Bp=1001;p.Hp=1000;p.MaxHp=1500;}
            var actor=g.State.Party[0];actor.Status=0;actor.Hp=self?1200:300;actor.Ki=10;actor.BattleDefense=47;
            foreach(var e in b.Enemies){e.Status=129;e.Ki=0;e.Bp=1;e.Attack=e.Defense=1;e.Style=0;e.BattleRage=0;}
            g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=(ushort)latch; // Explicit compatible component inputs, not observed future/oracle.
            var selected=self?4:0;var players=g.State.Party.Select(p=>p.ToRecord(data)).ToArray();var enemies=b.Enemies.Select(p=>p.ToRecord(data)).ToArray();
            players[0].CardAttack=players[0].CardDefense=8;players[0].Mode=5;players[0].Control=(byte)(128|selected);players[0].ActionId=64;players[0].ActionMetadata=players[0].ActionScale=255;
            var sourceIndex=self?0:3;Check(BattleRecordFlags.SelectStrongestCopySource(players)==players[sourceIndex],"Actual physical roster selects the declared ally/self source");
            var name=(self?"self5-chosen28":"ally1-chosen5")+"-latch"+latch;var before=g.Save();var beforePath=Path.Combine(destination,name+".before.pcsave.json");File.WriteAllText(beforePath,before);
            Step(g,x=>x.CommitRound([new(0,0,1,selected)]));casts++;
            var eCopy=g.State.Battle!.Events.Single(e=>e.Kind==PcBattleEventKind.Copy&&!e.EnemyActor);
            Check(eCopy.Actor==0&&eCopy.Target==selected&&g.State.Party[0].Id==players[sourceIndex].CardId&&g.State.Party[0].Ki==0&&g.State.Party[0].CopyOrigin==5,"Actual Copy changed the caster from physical source and preserved chosen foe event role");
            var afterPath=Path.Combine(destination,name+".after.pcsave.json");File.WriteAllText(afterPath,g.Save());
            fixtures.Add(new(){Name=name,BeforeSave=beforePath,BeforeSha256=Hash(System.Text.Encoding.UTF8.GetBytes(before)),AfterSave=afterPath,AfterSha256=Hash(File.ReadAllBytes(afterPath)),
                PlayerIndex=0,SelectedEnemy=selected,ExpectedSourceIndex=sourceIndex,Map=g.State.Map,MapFlags=data.BattleArtwork!.MapFlags[g.State.Map],Air=g.State.Flying,Players=players,Enemies=enemies,
                FieldX=g.State.X,FieldY=g.State.Y,Terrain=data.Map(g.State.Map).TerrainAt(g.State.X,g.State.Y),ScriptedBackground=g.ScriptedBattleBackground,
                Background=g.ScriptedBattleBackground??data.BattleArtwork.BackgroundIndex(g.State.Map,data.Map(g.State.Map).TerrainAt(g.State.X,g.State.Y)),
                NativeVenueSha256=Hash(content.Pixels(data.BattleArtwork.Backgrounds[g.ScriptedBattleBackground??data.BattleArtwork.BackgroundIndex(g.State.Map,data.Map(g.State.Map).TerrainAt(g.State.X,g.State.Y))])),
                DeclaredOfflineVisualLatch=latch,Expected=g.State.Party[0].ToRecord(data)});
        }
        var fixtureFile=Path.Combine(destination,"copy-fixtures.json");File.WriteAllText(fixtureFile,JsonSerializer.Serialize(fixtures,new JsonSerializerOptions{WriteIndented=true}));
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,ActualCaptureCasts=captures,ActualCopyCasts=casts,FixtureFile=fixtureFile,FixtureSha256=Hash(File.ReadAllBytes(fixtureFile)),
            ContentIdentity=content.Identity,AssistedComponent=true,CampaignAccepted=false,SourceMovieQualified=false,SourceCpuExecuted=false};
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
}
