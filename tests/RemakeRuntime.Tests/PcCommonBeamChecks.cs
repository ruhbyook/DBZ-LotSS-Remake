using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
internal static class PcCommonBeamChecks
{
    internal static string[] Run(PcContent content,string output)
    {
        var bank=content.Data.BattleArtwork?.Skills;
        if(bank is null||!bank.Tracks.Any(t=>t.Action==2))return ["Legacy content: common-beam presentation acceptance is not claimed."];
        using var parent=new PcRetainedContent(Path.Combine(output,"pc-common-beams12754/game.pcdata"));var previous=parent.Data.BattleArtwork!.Skills!;
        if(content.Data.Format is "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55"&&bank.Clips.Any(c=>c.Visuals.Frames.Any(f=>f.Overlays.Length!=1||f.Fills.Length!=1)))throw new InvalidOperationException("Caster-specific frames must contain one style.");
        var checks=0;var rounds=0;var saves=0;var boosts=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(bank.Tracks.Take(previous.Tracks.Length).SequenceEqual(previous.Tracks),"Prior skill context and saved clip indices are exact");
        for(var i=0;i<previous.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],previous.Clips[i]),"Prior skill frames, effects, cues and layers are exact");
        foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Prior image metadata and pixels are exact");
        Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"Prior candidate saves retain their content identity");
        void Resume(PcSession game,int cursor,string name)
        {
            var b=game.State.Battle!;b.EventCursor=cursor;game.BeginBattlePresentation();
            Check(b.Presentation!.SkillClip is not null,"An actual common move selects its native scene");b.Presentation.Frame=80;
            var json=game.Save();File.WriteAllText(Path.Combine(root,name+".pcsave.json"),json);var copy=PcSession.Restore(content,json);
            Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(copy)),"Saved common-move pixels resume exactly");
            var resources=JsonSerializer.Serialize(new{game.State.Party,b.Enemies,game.State.AttackRandom,game.State.DefenseRandom,b.EnemyOnceFlags,b.EnemyPowerBoosted});
            while(game.BattlePresentationActive)Check(game.TickBattlePresentation()==copy.TickBattlePresentation(),"Saved common move has the same remaining event");
            Check(game.Save()==copy.Save()&&b.EventCursor==cursor+1,"The native scene consumes exactly one event");
            Check(resources==JsonSerializer.Serialize(new{game.State.Party,b.Enemies,game.State.AttackRandom,game.State.DefenseRandom,b.EnemyOnceFlags,b.EnemyPowerBoosted}),"Rendering does not repeat damage, BP boost, Ki cost or RNG");saves++;
        }
        foreach(var (actor,curve,action) in new[]{(0,0,2),(1,2,6),(1,2,8),(9,1,10),(59,0,2),(11,4,2),(60,2,6),(13,6,25),(57,0,2),(62,2,8),(63,1,10)})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,actor,curve,20)];var p=g.State.Party[0];
            p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=10000;g.State.Hand[0]=new(8,8,5);g.BeginBattle(18);
            var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=1;foe.Ki=0;foe.Status=255;foe.Defense=1;
            var slot=-1;
            for(byte attack=8;;attack--){g.State.Hand[0]=new(attack,8,5);slot=g.AvailableSkills(0,0).FirstOrDefault(s=>content.Data.ResolveAction(actor,s,attack).ActionId==action,-1);if(slot>=0||attack==0)break;}
            Check(slot>=0,$"A real player card exposes common beam {actor}/{action}");var before=g.Save();var copy=PcSession.Restore(content,before);g.CommitRound([new(0,0,slot,0)]);copy.CommitRound([new(0,0,slot,0)]);
            Check(g.Save()==copy.Save(),"Actual common-beam round retains its exact saved gameplay future");var b=g.State.Battle!;
            var cursor=b.Events.FindIndex(e=>!e.EnemyActor&&e.Action==action&&e.Kind==PcBattleEventKind.Damage);
            Check(cursor>=0&&b.SkillVisuals?.ContainsKey(cursor)==true&&b.SkillVisuals[cursor].PlayerIdentity==actor,"Actual damage retains the common-beam caster snapshot");
            Resume(g,cursor,$"common-beam-{actor}-{action}");rounds++;
        }
        foreach(var actor in new[]{47,51,56})
        {
            var encounter=content.Data.Encounters.Where(e=>e.Slots.Contains(actor)).OrderBy(e=>e.Slots.Count(id=>id is not null)).First();
            var player=actor==56?59:0;var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,player,0,20)];var p=g.State.Party[0];
            p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=40;g.State.Hand[0]=new(4,8,0);g.BeginBattle(encounter.Id);
            var b=g.State.Battle!;foreach(var e in b.Enemies){e.Hp=e.MaxHp=60000;e.Bp=40;e.Ki=255;e.Status=e.Id==actor?(byte)0:(byte)255;e.Attack=4;e.Defense=8;e.Style=5;}
            var index=b.Enemies.FindIndex(e=>e.Id==actor);b.Enemies[index].Hp=30000;
            var before=g.Save();var copy=PcSession.Restore(content,before);g.CommitRound([new(0,0,0,index)]);copy.CommitRound([new(0,0,0,index)]);
            Check(g.Save()==copy.Save(),"Enemy AI power-up has the same saved gameplay future");b=g.State.Battle!;
            var cursor=b.Events.FindIndex(e=>e.EnemyActor&&e.Actor==index&&e.Action==44&&e.Kind==PcBattleEventKind.PowerBoost);
            Check(cursor>=0&&b.SkillVisuals?.ContainsKey(cursor)==true&&b.SkillVisuals[cursor].EnemyIdentity==actor&&b.SkillVisuals[cursor].PlayerIdentity==player,"Actual enemy AI power-up snapshots the caster and opposing fighter");
            Check(b.Enemies[index].Bp==(actor==47?50:60)&&b.EnemyPowerBoosted!.Contains(b.Enemies[index].FormationSlot),"Actual enemy boost applies the source quarter/half power change once");
            b.EventCursor=cursor;g.BeginBattlePresentation();var invalid=JsonNode.Parse(g.Save())!;invalid["Battle"]!["Events"]![cursor]!["Kind"]=0;
            var rejected=false;try{PcSession.Restore(content,invalid.ToJsonString());}catch(InvalidDataException){rejected=true;}Check(rejected,"Enemy power-up snapshots cannot be relabeled as damage");b.Presentation=null;
            Resume(g,cursor,$"enemy-power-up-{actor}");boosts++;
        }
        return [$"Native common beams: {checks} checks, {rounds} actual player rounds, {boosts} actual enemy AI power-ups, {saves} saved pixel/event/resource futures. All earlier images, tracks, clip indices and sound cues retained. Altered-stat isolated fixtures are component evidence; full campaign and specialized staging remain open. Captures:{root}"];
    }
}
