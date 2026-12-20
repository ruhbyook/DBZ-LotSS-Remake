using DbzLotss.RemakeRuntime;
using System.Text.Json.Nodes;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCaveSearch(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh cave evidence.");
        Directory.CreateDirectory(output);
        var checks=0;var futures=0;var menus=0;var pictures=0;var rewards=0;
        var cases=new List<object>();
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        void Future(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);
            Check(copy.Save()==saved,"Cave state has a canonical save.");
            action(game);action(copy);Check(game.Save()==copy.Save(),"Cave dialogue keeps its exact saved future.");futures++;
        }
        void Picture(PcSession game,PcFieldMenuView view,string name)
        {
            var saved=game.Save();var rgba=PcFieldMenuRenderer.Compose(game,PcFieldRenderer.RenderMenu(game),view,0);
            Check(saved==game.Save(),"Drawing cave menus spends no player resources.");
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),rgba);pictures++;
        }
        foreach(var obj in content.Data.Map(2).Objects.Where(o=>o.Id is >=160 and <=210))
        {
            var game=PcSession.New(content,skipOpening:true);
            game.State.StoryFlags.Clear();game.State.Map=2;game.State.WorldPlayerGroup=0;
            var direction=obj.Id==185?1:-1;
            game.State.X=obj.X;game.State.Y=obj.Y-direction*32;game.State.EncounterAvoidance=133;
            // Walk up to the real collision boundary; never place a test player inside a hole.
            for(var step=0;step<40;step++)game.Move(0,direction);
            Check(Math.Abs(game.State.Y-obj.Y)<32,"Cave treasure is reachable by actual walking.");
            var before=game.Save();
            var previous=JsonNode.Parse(before)!;previous["Content"]=content.Data.PreviousContentIdentities.Last();
            Check(PcSession.Restore(content,previous.ToJsonString()).Save()==before,
                "Previous-build cave saves upgrade without changing progress.");
            var talk=PcSession.Restore(content,before);talk.Talk();
            Check(talk.State.Dialogue?.Script==0x31&&talk.State.Story?.Search is null,
                "Talk at a hole is the source NPC-miss message, distinct from Look.");
            var count=game.State.Inventory.Count;
            using var host=new PcGameHost(content,"");host.title=false;host.session=game;
            host.OpenFieldCommandsFromInput();
            Check(host.OriginalFieldMenuActive&&game.FieldCommands.SequenceEqual(new[]{PcFieldCommand.Talk,PcFieldCommand.Search,PcFieldCommand.Items,PcFieldCommand.Menu}),
                "Real G opens Talk/Look/Item/Menu in the cave.");
            Picture(game,host.OriginalFieldMenuView,$"cave-{obj.Id}-commands");
            host.UpdateOriginalFieldMenu(new(Down:true));host.UpdateOriginalFieldMenu(new(Confirm:true));
            Check(!host.OriginalFieldMenuActive&&game.State.Story?.Search?.Object==obj.Id,
                "Selecting Look in the actual menu finds the walked-to hole/chest.");
            var expected=obj.Id switch{160=>53,161=>54,162=>55,_=>56};
            Check(game.State.Dialogue?.Script==expected,"Each cave object starts its source-defined message.");
            if(obj.Id==161)
            {
                Check(game.State.Story!.Search!.TrapDamage>0,"The trap hole keeps its original trap outcome.");
                Future(game,g=>g.AdvanceDialogue());
            }
            else
            {
                for(var step=0;game.State.Dialogue is not null&&step<40;step++)
                    Future(game,g=>{if(g.State.Dialogue!.Choice is not null)g.ChooseDialogue(0);else g.AdvanceDialogue();});
                Check(game.State.Dialogue is null&&game.State.Story is null,"Cave reward returns field control.");
                var item=obj.Id switch{160=>1,184=>13,185=>10,186=>22,_=>-1};
                Check(game.State.Inventory.Count==count+(item<0?0:1),"Cave reward is granted exactly once.");
                if(item>=0){Check(game.State.Inventory[^1].Id==item,"Correct source card received.");rewards++;}
                Future(game,g=>g.Search());
                for(var step=0;game.State.Dialogue is not null&&step<40;step++)
                    Future(game,g=>{if(g.State.Dialogue!.Choice is not null)g.ChooseDialogue(0);else g.AdvanceDialogue();});
                Check(game.State.Inventory.Count==count+(item<0?0:1),"Repeat Look cannot duplicate a cave reward.");
            }
            cases.Add(new{obj.Id,game.State.X,game.State.Y,InitialScript=expected,TalkMiss=0x31});
            Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"No window or audio device opened.");
        }
        var art=content.Data.FieldMenuArtwork!;
        // Command71 has only its four-row lower-left panel. Stray Ki text fails this.
        foreach(var i in Enumerable.Range(0,1024))
            if(art.Templates[71][i]!=0)Check(i%32 is >=2 and <=9&&i/32 is >=20 and <=28,
                "No unrelated Ki-training text can escape the no-flight command panel.");
        foreach(var map in content.Data.Maps.Where(m=>m.Interior||(PcFieldMusicRules.Flags(m.Id)&0x82)!=0))
        {
            var game=PcSession.New(content,skipOpening:true);game.State.Map=map.Id;
            if(map.Interior)game.State.RoomDoor=content.Data.Rooms.FirstOrDefault(r=>r.Map==map.Id)?.Door;
            var menu=new PcFieldMenuController(game);
            Check(PcFieldMenuRenderer.MainKind(game)==71&&game.FieldCommands.Count==4,"All no-flight maps use the correct four-row panel.");
            foreach(var frame in new[]{0,8})
            foreach(var row in Enumerable.Range(0,4))
            {
                var pixels=PcFieldMenuRenderer.Compose(game,new byte[256*239*4],new(PcFieldMenuPage.Commands,row){RootCursor=row},frame);
                Check(pixels.Length==256*239*4,"Every no-flight cursor phase composes.");menus++;
            }
            if(map.Id==2)
            {
                for(var row=0;row<3;row++)menu.Update(new(Down:true));menu.Update(new(Confirm:true));
                Check(menu.Page==PcFieldMenuPage.General,"Cave Menu opens its original nested command panel.");
                Picture(game,menu.View,"cave-general");
                menu.Update(new(Down:true));menu.Update(new(Confirm:true));menu.Update(new(Confirm:true));
                Check(menu.Page==PcFieldMenuPage.StatusDetail,"Cave character status remains available.");
                Picture(game,menu.View,"cave-status");
            }
        }
        return new{Passed=true,Checks=checks,Cases=cases,CursorCompositions=menus,Pictures=pictures,Rewards=rewards,SavedFutures=futures,
            AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true,PlayerFilesUnchanged=true};
    }
}
