using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcBattlePoseChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        if(content.Data.BattleArtwork?.Poses is not{} data)return ["Legacy content has no native actor-action tracks; no pose timing acceptance claimed."];
        var source=new OriginalEffectData(rom);var bank=Enumerable.Range(0,65536).Select(i=>i<32768?(byte)0:source.ReadByte(0x1D0000+i)).ToArray();var checks=0;var poses=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        foreach(var side in new[]{0,1})foreach(var lane in new[]{0x1400,0x1440,0x1460})for(var action=0;action<5;action++)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,side);
            var s=new EffectVmControlState(m){CurrentActorSlotPointer=lane,CurrentActorPose21=5,CurrentActorAction2C=128|action};
            var native=data.Action(lane==0x1460||lane==(side==0?0x1400:0x1440),action);var complete=false;
            for(var frame=0;frame<180;frame++)
            {
                Check(native.PoseAt(frame)==(s.CurrentActorPose21&127),"Named native pose frames match the original action delay and pose producer");poses++;
                if(complete)continue;
                EffectVmActorActionInterpreter.ExecuteTick(bank,s);s.CurrentActorPose21&=127;
                complete=s.CurrentActorAction2C==0;
                if(complete)Check(native.LoopAt<0&&native.Poses.Length==frame+2,"Completion retains the final displayed pose and does not truncate the sequence");
            }
        }
        for(var id=0;id<106;id++)for(var pose=6;pose<18;pose++)foreach(var mirror in new[]{false,true})
        {
            var mask=source.ReadByte(0x059C0B+pose-6);var family=source.ReadByte(0x1ECB09+id*4);var distance=source.ReadWord(0x059C17+(family&31)*2);
            var x=(mask&4)!=0||(mask&8)!=0?0:(mask&1)!=0?-distance:(mask&2)!=0?distance:0;
            var y=(mask&4)!=0?-distance:(mask&8)!=0?distance:0;
            Check(data.Offset(id,pose,mirror)==(mirror?-x:x,y),"Native family/pose offsets retain source priority and mirrored sign");
        }
        Check(data.Action(true,0).Poses.Distinct().Count()>3&&data.Action(false,0).Poses.Distinct().Count()>3,"Physical attack and reaction use multiple actual source poses");
        // Current old52 presentation saves retain their prior display owner.
        using(var old=new PcContent(Path.Combine(output,"pc-battle-artwork52/game.pcdata")))
        {
            var previous=PcSession.New(old,skipOpening:true);previous.State.TestAssisted=true;previous.BeginBattle(74);
            foreach(var e in previous.State.Battle!.Enemies){e.Hp=1;e.Bp=1;e.Ki=0;}
            for(var i=0;i<5;i++)previous.State.Hand[i]=new(8,8,0);
            previous.CommitRound(previous.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray());previous.BeginBattlePresentation();previous.TickBattlePresentation();
            var upgraded=PcSession.Restore(content,previous.Save());
            Check(!upgraded.State.Battle!.Presentation!.PoseTimeline&&upgraded.State.Battle.Presentation.Frames==42,"An earlier partial52 save keeps its old presentation clock");
            Check(PcBattleRenderer.Render(previous).SequenceEqual(PcBattleRenderer.Render(upgraded)),"An earlier partial52 save does not invent a pose or replay combat");
            while(previous.BattlePresentationActive){previous.TickBattlePresentation();upgraded.TickBattlePresentation();}
            var expected=JsonNode.Parse(JsonSerializer.Serialize(previous.State))!;expected["Content"]=content.Identity;
            Check(expected.ToJsonString()==JsonNode.Parse(JsonSerializer.Serialize(upgraded.State))!.ToJsonString(),"Migrated display completion preserves the existing semantic future apart from its new content identity");
        }
        // Exercise the production pose guard on the decoded object. Rebuilding
        // an expanded JSON copy of every unrelated skill/texture exhausted the
        // test process and omitted required native binary entries in format55.
        var validate=typeof(PcBattlePoseData).GetMethod("Validate",BindingFlags.Static|BindingFlags.NonPublic)!;
        void Bad(Action change,Action restore)
        {
            try
            {
                change();try{validate.Invoke(null,[data]);}
                catch(TargetInvocationException ex)when(ex.InnerException is InvalidDataException error&&error.Message=="Invalid native battle pose sequences."){checks++;return;}
                throw new InvalidOperationException("Invalid pose metadata did not reach its production guard");
            }
            finally{restore();}
        }
        var loop=data.Actions[0].LoopAt;Bad(()=>data.Actions[0].LoopAt=9999,()=>data.Actions[0].LoopAt=loop);
        var actions=data.Actions;Bad(()=>data.Actions=null!,()=>data.Actions=actions);
        var keptDistance=data.OffsetDistances[0];Bad(()=>data.OffsetDistances[0]=-1,()=>data.OffsetDistances[0]=keptDistance);
        var sequence=data.Actions[0].Poses;Bad(()=>data.Actions[0].Poses=null!,()=>data.Actions[0].Poses=sequence);
        validate.Invoke(null,[data]);
        return [$"Native source pose actions:{checks} assertions,{poses} original action-frame comparisons,all five actions on both sides and auxiliary lane,106 identity offset families and old52 partial-save continuation. Motion/camera/impact/projectile choreography and original attack audio remain incomplete."];
    }
}
