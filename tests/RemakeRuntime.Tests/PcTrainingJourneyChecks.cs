using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcTrainingJourneyChecks
{
    internal static string[] Run(PcContent content, byte[] rom, string output)
    {
        var data=content.Data;var futures=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Reject(Action act,string name){try{act();}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or InvalidDataException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical journey save");
            action(game);action(copy);Check(game.Save()==copy.Save(),"Saved training journey future");futures++;
        }
        byte[] SourceFade(int command,int initial,bool request)
        {
            var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x716,command);memory.WriteByte(0x29,initial);
            var values=new List<byte>();if(request)values.Add((byte)initial);
            while(memory.ReadByte(0x716)!=0){new OriginalFrameServices(new OriginalEffectData(rom),memory).ExecuteScreenFade();values.Add((byte)memory.ReadByte(0x29));}
            return values.ToArray();
        }
        Check(data.TrainingJourney.ExitBrightness.SequenceEqual(SourceFade(0x82,15,true))&&data.TrainingJourney.FieldEntryBrightness.SequenceEqual(SourceFade(0x61,0,false)),"Source exit/entry fade brightness and holds");
        Check(data.TrainingJourney.ArrivalTransforms.Length==148,"Original148-tick planet arrival");
        var seen=new HashSet<string>();var images=new HashSet<string>();var totalPages=0;
        foreach(var level in new[]{1,3,4,5,9,47})
        {
            var game=PcSession.New(content,skipOpening:true);game.State.Map=3;game.State.X=128;game.State.Y=51;game.State.Facing=1;
            var gohan=PcFighter.Create(data,9,1,5);gohan.Bp=100000;gohan.Hp=gohan.MaxHp=1000;
            var goku=PcFighter.Create(data,0,0,level);goku.Hp=0;goku.Bp+=731;goku.MaxKi+=19;goku.Status=2;
            var piccolo=PcFighter.Create(data,1,2,4);piccolo.Hp=piccolo.MaxHp=20;piccolo.Bp=100;
            game.State.Party=[gohan];game.State.StoredParty=[goku,piccolo];game.State.StoryFlags.Add("chapter:gohan-training");
            game.State.Zeni=73;game.State.Inventory.Add(new(0x17,data.Items.Single(i=>i.Id==0x17).Attributes));game.State.StoryFlags.Add("quest:208");
            Step(game,g=>g.Talk());while(game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());
            while(game.StoryNeedsTicks)Step(game,g=>g.TickStory());
            for(var rounds=0;game.State.Phase==PcPhase.Battle&&rounds<20;rounds++)
            {
                game.State.Hand[0]=new(8,8,1);Step(game,g=>g.CommitRound([new(0,0,0,0)]));
                while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)Step(game,g=>g.AdvanceEvent());
            }
            Check(game.State.Phase==PcPhase.Victory,"Isolated sparring fixture reaches actual victory");
            Step(game,g=>PcBattleDropChecks.FinishVictory(g));
            while(game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());
            Check(game.State.Story?.Scene?.Kind==PcEarlySceneKind.SnakeWay,"Gift/farewell/caption5 enters Snake Way");
            var trained=JsonSerializer.Serialize(game.State.Party.Single());var storedPiccolo=JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==2));
            var hand=JsonSerializer.Serialize(game.State.Hand);var inventory=JsonSerializer.Serialize(game.State.Inventory);
            goku=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(goku))!;goku.Hp=goku.MaxHp;goku.Ki=goku.MaxKi;
            var expected=PcReferenceCombat.LevelUp(rom,goku.ToRecord(data),0,goku.Experience,((level<4?7:8)-level)&255);
            var scripts=new List<int>();var ticks=0;var arrivalTicks=0;var fieldTicks=0;
            while(game.State.Story is not null&&ticks++<1200)
            {
                var scene=game.State.Story.Scene!;
                var id=scene.Kind+"-"+(scene.Kind==PcEarlySceneKind.SnakeWay?scene.Step:scene.Kind==PcEarlySceneKind.PlanetArrival?scene.Frames/48:0);
                if(level==1&&seen.Add(id))
                    File.WriteAllBytes(Path.Combine(output,"pc-journey-"+id+".rgba"),PcEarlyStoryRenderer.Render(game));
                Check(!game.Move(1,0)&&!game.ToggleFlight(),"Journey owns field input");
                if(game.State.Dialogue is {} dialogue)
                {
                    if(scripts.Count==0||scripts[^1]!=dialogue.Script)scripts.Add(dialogue.Script);
                    if(scene.Kind==PcEarlySceneKind.SnakeWay&&scene.Timer==0)
                        for(var i=0;i<40;i++)Step(game,g=>g.TickStory());
                    Check(game.CurrentDialoguePage is not null,"Actual journey dialogue page");totalPages++;Step(game,g=>g.AdvanceDialogue());
                }
                else
                {
                    if(scene.Kind==PcEarlySceneKind.PlanetArrival)
                    {
                        arrivalTicks++;
                        if(level==1&&scene.Frames%16==0)images.Add(Convert.ToHexString(SHA256.HashData(PcEarlyStoryRenderer.Render(game))));
                    }
                    if(scene.Kind==PcEarlySceneKind.KingKaiFieldEntry)fieldTicks++;
                    Step(game,g=>g.TickStory());
                }
            }
            Check(ticks<1200&&game.State.Map==7&&game.State.Party.Single().Curve==0&&scripts.SequenceEqual(new[]{0x58,0x76}),"Original Snake Way/caption6/planet/map7 order");
            Check(arrivalTicks==148&&fieldTicks==33,"Arrival and field-entry cadence");
            var actual=game.State.Party.Single();
            Check(actual.Level==expected.Level&&actual.Bp==expected.Bp&&actual.Hp==expected.Hp&&actual.Ki==expected.Ki&&actual.MaxHp==expected.MaxHp&&actual.MaxKi==expected.MaxKi&&actual.Experience==expected.Experience&&actual.Status==0,"Earned Goku restoration/grant and field status cleanup match source");
            Check(JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==1))==trained&&JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==2))==storedPiccolo,"Gohan gains and stored Piccolo retained");
            Check(JsonSerializer.Serialize(game.State.Hand)==hand&&JsonSerializer.Serialize(game.State.Inventory)==inventory&&game.State.Zeni==73&&game.QuestFlag(208)&&!game.QuestFlag(0)&&game.State.TrainingOpponent is null&&game.State.TrainingLosses==0,"Resources,extended flags and chapter reset preserved");
            Check(game.State.X==112&&game.State.Y==128&&game.State.Facing==0&&!game.State.Flying,"Original map7 field spawn");
            Step(game,g=>g.Move(0,1));Check(game.State.Y==129,"King Kai field control restored");
            if(level==1)File.WriteAllBytes(Path.Combine(output,"pc-journey-kaio-field.rgba"),PcFieldRenderer.Render(game));
            var npc=game.VisibleNpcs.Single(n=>n.Id==103);game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.State.Facing=1;
            Step(game,g=>g.Talk());Check(game.State.Story?.Stage==PcStoryStage.KingKaiIntroduction&&game.State.Dialogue?.Script==0x11E,"King Kai actual service starts first introduction");
        }
        Check(images.Count>=6,"Planet arrival has changing visible images");
        var corrupt=PcSession.New(content,skipOpening:true).State;
        corrupt.Story=new(){Stage=PcStoryStage.TrainingJourney,Scene=new(){Kind=PcEarlySceneKind.SnakeWay,Step=99}};
        Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(corrupt)),"corrupt journey cursor/location");
        return [$"Independent training victory connects Snake Way/message58,caption6,148-tick planet arrival and33-tick map7 field entry; {futures} canonical saved futures pass.",
            "Six Goku level/cap/wrapped-grant cases match pure source while trained Gohan,stored Piccolo,items/cards/Zeni and extended flags remain intact.",
            "Decoded PC backgrounds/actors/arrival overlays render; King Kai field moves and starts his actual script67 introduction. Full audio/presentation acceptance remains open."];
    }
}
