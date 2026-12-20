using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcOtherworldEscapeChecks
{
    internal static object Run(PcContent content,byte[] rom,string report)
    {
        var data=content.Data;var checks=0;var futures=0;var returns=0;var frames=0;var guards=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical otherworld save");action(g);action(copy);Check(g.Save()==copy.Save(),"Exact otherworld saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Bad(PcSession g,Action<PcSave> mutation)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutation(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed otherworld Escape accepted");}
        PcSession Entry()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=142;g.State.Facing=1;g.State.WorldPlayerGroup=0;g.State.KingKaiStage=3;
            g.State.Party=[PcFighter.Create(data,57,0,27)];g.State.StoredParty=[PcFighter.Create(data,9,1,20),PcFighter.Create(data,1,2,6)];
            g.State.StoredParty[1].Hp=0;g.State.StoredParty[1].Ki=1;g.State.StoredParty[1].Unavailable=true;
            g.State.GokuShipField=new(){NamekOrder=[1]};g.State.GokuShipField.GravityWins[0]=5;
            g.State.StoryFlags.UnionWith(["quest:0","quest:8","quest:29","quest:64","quest:128","quest:130","quest:197"]);
            g.State.FieldTravel=new(){EntryMap=9,X=2160,Y=2688,BaseX=2160,BaseY=2688};
            g.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Phase=PcGravityPhase.PiccoloMapRequest,SceneRequested=true,StartDay=4,Won=true}};
            g=PcSession.Restore(content,g.Save());for(var i=0;i<81;i++)Step(g,x=>x.TickStory());
            Check(g.State.Story is null&&g.State.PiccoloField is not null&&g.State.Map==1&&g.State.FieldTravel is{EntryMap:1,X:112,Y:128,BaseX:112,BaseY:128},"Actual 81-tick chapter entry replaces the Namek checkpoint with source spawn");
            return g;
        }
        PcFieldEscapeReference.Check(rom);
        var source=new OriginalEffectData(rom);
        Check(source.ReadWord(0x06FCDF+4)==112&&source.ReadWord(0x06FCDF+6)==128,"Source map1 initial checkpoint");
        byte[] init=[0xBF,0xDF,0xFC,6,0x8D,0xAA,1,0x8D,0xC0,1,0x8D,0xC4,1];
        for(var i=0;i<init.Length;i++)Check(source.ReadByte(0x009345+i)==init[i],"Source spawn stores both current and base checkpoint");
        Check(data.Rooms.Where(r=>r.ExteriorMap==1).Select(r=>(r.Door,r.Map)).SequenceEqual(new[]{(22,48)}),"Otherworld has only the ordinary King Kai house, no checkpoint-healer");
        var baseState=Entry().Save();
        foreach(var stage in new[]{0,1,3})foreach(var interior in new[]{false,true})
        {
            var g=PcSession.Restore(content,baseState);g.State.PiccoloField!.TrainingStage=stage;
            if(stage==3)g.State.StoryFlags.Add("quest:0");
            g.State.X=112;g.State.Y=168;g.State.Inventory=[new(0,200),new(22,64),new(22,64),new(3,200)];
            var healer=data.Rooms.First(r=>r.ExteriorMap==1);
            if(interior)Step(g,x=>x.EnterRoom(healer.Door));
            var goal=PcFieldEscapeReference.Goal(rom,1,g.State.FieldTravel!);
            // 06:E837 reconstructs ready rows and clears transient battle
            // defense/favorite/rage bytes. These are not earned HP/Ki/BP/XP.
            var reconstructed=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(g.State.Party))!;
            foreach(var p in reconstructed)if((p.ToRecord(data).SlotFlags&64)!=0){p.BattleDefense=null;p.BattleFavorite=null;p.BattleRage=null;}
            var retained=JsonSerializer.Serialize(new{Party=reconstructed,g.State.StoredParty,g.State.PiccoloField,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            Check(g.CanUseEscape(2)&&g.CanUseFieldUtility(2),"Escape available in stable Piccolo field/King Kai house at each training stage");
            Step(g,x=>Check(x.UseFieldUtility(2)==22,"Native field item dispatch"));
            Check(g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,22,3}),"Only selected duplicate consumed");
            Bad(g,s=>s.Story!.Escape!.Destination=new(9,112,128,1));Bad(g,s=>s.FieldTravel!.X=104);Bad(g,s=>s.FieldTravel!.EntryMap=9);
            var seen=new HashSet<PcFieldEscapePhase>();var ticks=0;
            while(g.State.Story?.Escape is{} n)
            {
                Check(++ticks<1000,"Otherworld Escape terminates");
                if(seen.Add(n.Phase)){Check(PcFieldRenderer.Render(g).Length==256*224*4,"Otherworld Escape phase renders");frames++;}
                if(stage==0&&!interior&&n.Phase==PcFieldEscapePhase.FadeIn&&n.Timer==0)File.WriteAllText(Path.ChangeExtension(report,"fade-in.pcsave.json"),g.Save());
                Step(g,x=>x.TickStory());
            }
            Check(g.State.Map==goal.Map&&g.State.X==goal.X&&g.State.Y==goal.Y&&g.State.RoomDoor is null&&!g.State.Flying&&!g.QuestFlag(32),"Source-local return, landing and flag cleanup");
            var after=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.PiccoloField,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            if(retained!=after){File.WriteAllText(report+".resource-before.json",retained);File.WriteAllText(report+".resource-after.json",after);}
            Check(retained==after,$"Earned party/roster/training resources preserved after source battle-row cleanup stage{stage}/room{interior}");
            if(stage==0&&!interior)File.WriteAllBytes(Path.ChangeExtension(report,"returned.rgba"),PcFieldRenderer.Render(g));
            Check(g.CanOpenFieldItems&&g.Move(1,0),"Field control restored after Escape");returns++;
        }
        var older=PcSession.Restore(content,baseState);older.State.FieldTravel=new(){EntryMap=9,X=2160,Y=2688,BaseX=2160,BaseY=2688};older.State.Inventory=[new(22,64)];
        Bad(older,s=>s.FieldTravel!.EntryMap=48);Bad(older,s=>s.FieldTravel!.PreviousMap=48);Bad(older,s=>s.FieldTravel!.X=65536);
        var savedOlder=older.Save();older=PcSession.Restore(content,savedOlder);
        Check(older.Save()!=savedOlder&&older.State.FieldTravel is{EntryMap:1,X:112,Y:128}&&older.CanUseEscape(0),"Older Namek checkpoint repairs to the known otherworld chapter initializer");
        Check(PcSession.Restore(content,older.Save()).Save()==older.Save(),"Repaired older save is canonical");
        var room=data.Rooms.Single(r=>r.ExteriorMap==1);older.State.X=112;older.State.Y=168;Step(older,x=>x.EnterRoom(room.Door));
        Check(older.State.FieldTravel is{EntryMap:1,X:112,Y:128}&&older.CanUseEscape(0),"Ordinary King Kai house retains the chapter checkpoint");
        var noHistory=PcSession.Restore(content,baseState);noHistory.State.FieldTravel=null;noHistory.State.Inventory=[new(22,64)];
        noHistory=PcSession.Restore(content,noHistory.Save());Check(noHistory.CanUseEscape(0)&&noHistory.State.FieldTravel is{EntryMap:1,X:112,Y:128},"Older missing history uses the uniquely known chapter initializer, no invented healer visit");
        var ordinary=PcSession.New(content,skipOpening:true);ordinary.State.Inventory=[new(22,64)];Check(ordinary.CanUseEscape(0),"Ordinary field Escape remains available");
        return new{Passed=true,Checks=checks,SavedFutures=futures,Returns=returns,RenderedPhases=frames,MalformedRefusals=guards,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,Scope="Assisted connected Piccolo entry, local Escape at three training stages, King Kai house/checkpoint ownership, saved playback and control return. Exact global timing/audio and earned campaign acceptance remain open; ship behavior is checked separately."};
    }
}
