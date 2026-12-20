using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcEarlyStoryChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Reject(Action action,string name){try{action();}catch(Exception ex)when(ex is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        var data=content.Data;var source=new OriginalEffectData(rom);
        for(var i=0;i<7;i++)Check(data.EarlyStory.Captions[i]==source.ReadWord(0x04D937+i*2),"Original caption table");
        foreach(var setting in data.EarlyStory.Settings)
        {
            var at=0x040000|source.ReadWord(0x049C32+setting.Id*2);
            Check(setting.Map==source.ReadByte(at+4)&&setting.CameraX==source.ReadWord(at)&&setting.CameraY==source.ReadWord(at+2),"Original scene map/camera records");
        }
        var game=PcSession.New(content,skipOpening:true);var npc=game.VisibleNpcs.Single(n=>n.TriggerScript==1);
        game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.Move(0,-1);
        // Explicit assisted owned-card setup; grab is no longer free before support.
        game.State.TestAssisted=true;game.State.Inventory.Add(new(26,132));game.UseBattleItem(game.State.Inventory.Count-1,-1);
        game.State.Hand[0]=new(8,8,1);game.State.Hand[1]=new(1,1,2);
        game.State.Battle!.Enemies[0].Attack=2;game.State.Battle.Enemies[0].Defense=2;game.State.Battle.Enemies[0].Style=3;
        game.CommitRound([new(0,0,PcSession.GrabSkill,0),new(1,1,0,0)]);while(game.AdvanceEvent()is not null){}
        game.State.Hand[0]=new(8,8,5);game.CommitRound([new(1,0,4,0)]);while(game.AdvanceEvent()is not null){}
        PcBattleDropChecks.FinishVictory(game);Check(game.State.Story?.Stage==PcStoryStage.RaditzAftermath,"Victory automatically enters aftermath");
        var corrupt=JsonSerializer.Deserialize<PcSave>(game.Save())!;
        corrupt.Story!.Scene!.Actors[0]=corrupt.Story.Scene.Actors[0] with { Type=63, Pose=63 };
        Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(corrupt)),"unmapped cinematic actor");
        corrupt=JsonSerializer.Deserialize<PcSave>(game.Save())!;corrupt.Story!.Scene!.Step=99;
        Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(corrupt)),"invalid cinematic step");
        var earned=game.State.Party.Select(p=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!).ToArray();
        game.State.Zeni=73;game.State.Inventory.Add(new(0x17,data.Items.Single(i=>i.Id==0x17).Attributes));
        game.State.StoryFlags.Add("quest:3");game.State.StoryFlags.Add("quest:208");
        var scripts=new List<int>();var views=new HashSet<PcEarlySceneKind>();var ticks=0;var pages=0;
        while(game.State.Story?.Stage==PcStoryStage.RaditzAftermath&&ticks++<3000)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical early-story save");
            var scene=game.State.Story.Scene!;
            if(views.Add(scene.Kind))File.WriteAllBytes(Path.Combine(output,$"pc-aftermath-{scene.Kind}.rgba"),PcEarlyStoryRenderer.Render(game));
            Check(!game.Move(1,0)&&!game.ToggleFlight(),"Story owns player movement");
            if(game.State.Dialogue is {} dialogue)
            {
                if(scripts.Count==0||scripts[^1]!=dialogue.Script)scripts.Add(dialogue.Script);
                if(dialogue.Script==0x57&&dialogue.Operation==0&&dialogue.Page==0)
                    File.WriteAllBytes(Path.Combine(output,"pc-aftermath-pods-visible.rgba"),PcEarlyStoryRenderer.Render(game));
                Check(game.CurrentDialoguePage is not null,"Actual original early-story text page");pages++;
                game.AdvanceDialogue();copy.AdvanceDialogue();
            }
            else if(game.CanAdvanceHumanTraining){game.AdvanceDialogue();copy.AdvanceDialogue();}
            else{game.TickStory();copy.TickStory();}
            Check(game.Save()==copy.Save(),"Every early scene/dialogue saved future");
        }
        Check(ticks<3000&&game.State.Story is null&&scripts.SequenceEqual(new[]{0x47,0x48,0x49,0x71,0x57,0x72,0x4A,0x4B,0x73,0x74}),"Original aftermath/Saiyan/survival/training caption order");
        Check(game.State.Map==3&&game.State.X==128&&game.State.Y==56&&game.State.Facing==1&&!game.State.Flying&&game.State.Party.Single().Curve==1,"Original Gohan training field entry");
        var gohan=game.State.Party[0];var row=0x020000+source.ReadWord(0x02C13B+2)+44;
        Check(gohan.Id==source.ReadByte(0x008AE6)&&gohan.Level==5&&gohan.Bp==((long)(uint)source.ReadWord(row)|(long)source.ReadByte(row+2)<<16)&&
            gohan.Experience==(source.ReadWord(row+3)|source.ReadByte(row+5)<<16)&&gohan.MaxHp==source.ReadWord(row+6)&&gohan.MaxKi==source.ReadWord(row+8)&&gohan.Hp==gohan.MaxHp&&gohan.Ki==gohan.MaxKi,"Original direct Gohan construction");
        var piccolo=game.State.StoredParty.Single(p=>p.Curve==2);
        Check(piccolo.Level==earned[1].Level&&piccolo.Experience==earned[1].Experience&&piccolo.Bp==earned[1].Bp&&piccolo.Hp==piccolo.MaxHp&&piccolo.Ki==piccolo.MaxKi&&game.State.StoredParty.Single(p=>p.Curve==0).Hp==0,"Earned Piccolo retained and restored; Goku stays dead");
        Check(game.State.Inventory.Single().Id==0x17&&game.State.Zeni==73&&!game.QuestFlag(3)&&game.QuestFlag(208),"Resources and original flag-reset range preserved");
        Check(PcSession.Restore(content,game.Save()).Save()==game.Save(),"Training field roster save");
        File.WriteAllBytes(Path.Combine(output,"pc-gohan-training.rgba"),PcFieldRenderer.Render(game));
        var trainingNpc=game.VisibleNpcs.Single(n=>n.Id==56);
        game.State.X=trainingNpc.X;game.State.Y=trainingNpc.Y+trainingNpc.HalfHeight+7;game.State.Facing=1;
        game.State.Party[0].Hp=5;game.Talk();Check(game.State.Dialogue?.Script==299,"Piccolo checks active Gohan health without requiring Goku");
        while(game.State.Dialogue is not null)game.AdvanceDialogue();
        game.State.Party[0].Hp=game.State.Party[0].MaxHp;game.Talk();Check(game.State.Dialogue?.Script==169,"Healthy Gohan receives original training offer");
        return [$"Original aftermath/caption/travel/survival order enters Gohan's map3 field; {pages} actual text pages and every saved tick/dialogue future pass.",
            "Earned Piccolo stats are retained and healed; Goku stays dead, Gohan receives the source level5 construction, resources and flag-reset range match.",
            "Piccolo's lead-character health check works with Gohan; scene art renders from PC images. Full cinematic animation/audio remain open; sparring has separate focused checks."];
    }
}
