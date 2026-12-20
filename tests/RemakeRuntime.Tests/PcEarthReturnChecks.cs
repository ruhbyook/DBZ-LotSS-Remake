using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcEarthReturnChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var compared=0;string? beforeField=null;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Reject(Action action,string name){try{action();}catch(Exception ex)when(ex is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Step(PcSession game,Action<PcSession> action)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(saved==copy.Save(),"Canonical Earth-return save");action(game);action(copy);Check(game.Save()==copy.Save(),"Saved Earth-return future");futures++;}
        PcSession Fixture(byte cards)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=7;g.State.X=128;g.State.Y=95;g.State.Facing=1;
            var goku=PcFighter.Create(data,0x39,0,9);goku.Hp=Math.Max(1,goku.MaxHp-1);
            g.State.Party=[goku];g.State.StoredParty=[PcFighter.Create(data,0,0,8),PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,6)];
            g.State.KingKaiStage=3;g.State.KingKaiCardsUsed=cards;g.State.StoryFlags.Add("quest:0");g.State.StoryFlags.Add("quest:3");g.State.StoryFlags.Add("quest:208");g.State.StoryFlags.Add("chapter:king-kai");
            g.State.Inventory.Add(new(5,data.Items.Single(i=>i.Id==5).Attributes));g.State.Zeni=73;return g;
        }
        void Match(PcSession game,PcReferenceEarth.Result source)
        {
            bool Fighter(PcFighter p,PcReferenceEarth.Fighter q)=>p.Id==q.Identity&&p.Curve==q.Curve&&p.Level==q.Level&&p.Hp==q.Hp&&p.Ki==q.Ki&&p.MaxHp==q.MaxHp&&p.MaxKi==q.MaxKi&&p.Bp==q.Bp&&p.Experience==q.Experience&&p.Status==q.Status&&p.ActionCursor==q.Cursor;
            Check(game.State.Map==5&&game.State.X==source.X&&game.State.Y==source.Y&&game.State.Facing==source.Facing&&game.State.WorldPlayerGroup==source.WorldGroup,"Original Earth field coordinates/facing");
            for(var i=0;i<2;i++)Check(Fighter(game.State.Party[i],source.Party[i]),$"Source earned Earth actor {i}");
            for(var curve=0;curve<7;curve++)Check(Fighter(game.State.StoredParty.Single(p=>p.Curve==curve),source.Stored[curve]),$"Source stored Earth actor {curve}");
            for(var id=0;id<256;id++)Check(game.QuestFlag(id)==((source.Flags[id>>3]&(1<<(id&7)))!=0),"Source Earth arrival flags");
            compared++;
        }
        foreach(var cards in new byte[]{15,16,46})
        {
            var game=Fixture(cards);var hand=JsonSerializer.Serialize(game.State.Hand);var inventory=JsonSerializer.Serialize(game.State.Inventory);var pages=new List<int>();var ticks=0;
            Step(game,g=>g.Talk());
            for(var i=0;game.State.Story is not null&&game.State.Story.Stage!=PcStoryStage.GokuArrival&&i<2000;i++)
            {
                var scene=game.State.Story.Scene;
                if(scene?.Kind==PcEarlySceneKind.SaiyanArrival&&scene.Step==2&&scene.Timer==63)
                {
                    beforeField??=game.Save();var expected=PcReferenceEarth.Prepare(rom,data,game.State);Step(game,g=>g.TickStory());Match(game,expected);continue;
                }
                if(cards==16&&scene?.Kind==PcEarlySceneKind.Revival&&scene.Step==2)File.WriteAllBytes(Path.Combine(output,"pc-earth-revival.rgba"),PcEarlyStoryRenderer.Render(game));
                if(game.State.Dialogue is {} dialogue)
                {
                    pages.Add(dialogue.Script);Check(game.CurrentDialoguePage is not null,"Actual revival/arrival page");Step(game,g=>g.AdvanceDialogue());
                }
                else
                {
                    Check(game.StoryNeedsTicks,"Earth-return scene has a connected continuation");
                    if(cards==16&&scene?.Kind==PcEarlySceneKind.Revival&&scene.Step==2)File.WriteAllBytes(Path.Combine(output,"pc-earth-revival.rgba"),PcEarlyStoryRenderer.Render(game));
                    if(cards==16&&scene?.Kind==PcEarlySceneKind.SaiyanArrival&&scene.Timer==127)File.WriteAllBytes(Path.Combine(output,"pc-earth-arrival.rgba"),PcEarlyStoryRenderer.Render(game));
                    Step(game,g=>g.TickStory());ticks++;
                }
            }
            Check((cards<16?game.State.Story?.Stage==PcStoryStage.GokuArrival:game.State.Story is null)&&ticks<2000,"Revival/arrival releases its next owner");
            Check(pages.Contains(119)&&pages.Count(id=>id==86)==2&&pages.Contains(121)&&pages.Contains(68)&&pages.Contains(122)&&pages.Count(id=>id==344)==3,"Actual source caption7/summoning/wish/caption9/arrival/Earth dialogue order");
            Check(JsonSerializer.Serialize(game.State.Hand)==hand&&JsonSerializer.Serialize(game.State.Inventory)==inventory&&game.State.Zeni==73&&game.State.KingKaiCardsUsed==cards&&game.QuestFlag(208),"Earth return preserves supplies/counter/extended flags");
            Check(game.State.PendingFieldScript is null&&(cards<16?game.State.Story?.Stage==PcStoryStage.GokuArrival:game.State.Story is null),"Source immediate Goku script10 branch starts its real owner");
            if(cards>=16){Check(game.ToggleFlight(),"Earth field control restored");Step(game,g=>g.Move(1,0));Check(game.State.X==data.Map(5).SpawnX+2,"Playable Earth flight moves at its normal two-pixel speed");}
            else Check(!game.Move(1,0),"Immediate Goku story owns control instead of silently skipping");
        }
        Check(beforeField is not null,"Reached actual Earth preparation boundary");
        foreach(var cards in new byte[]{0,15,16,17,18,19,20,24,25,35,36,45,46,255})
        foreach(var level in new[]{1,7,8,48})
        {
            var state=PcSession.Restore(content,beforeField!).State;state.KingKaiCardsUsed=cards;
            var piccolo=PcFighter.Create(data,1,2,level);piccolo.Hp=1;piccolo.Ki=0;piccolo.Status=2;piccolo.ActionCursor=5;
            state.StoredParty.RemoveAll(p=>p.Curve==2);state.StoredParty.Add(piccolo);
            var expected=PcReferenceEarth.Prepare(rom,data,state);var game=PcSession.Restore(content,JsonSerializer.Serialize(state));Step(game,g=>g.TickStory());Match(game,expected);
        }
        var bad=PcSession.Restore(content,beforeField!).State;bad.Story!.Scene!.Step=7;
        Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(bad)),"corrupt arrival stage");
        bad=PcSession.Restore(content,beforeField!).State;bad.Map=0;Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(bad)),"wrong revival map");
        return [$"Independent caption7/Shenron summon/wish/caption9/Saiyan arrival/Earth entry pass {futures} canonical saved futures.",
            $"{compared} Earth roster/HP/Ki/level/cap/wrap/arrival-threshold cases match the existing pure source preparation; resources and extended flags persist.",
            "Fast-training script10 starts the connected Goku arrival owner; full revival/landing choreography,source frame/RNG/raster/audio,remaining campaign and complete PC features remain open."];
    }
}
