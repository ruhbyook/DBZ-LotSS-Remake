using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcKaiokenPresentationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var bank=content.Data.BattleArtwork?.Skills;if(bank is null||!bank.Tracks.Any(t=>t.Action==52))return ["Legacy content: no native Kaioken skill presentation acceptance claimed."];
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var checks=0;var rasters=0;var maps=0;var saved=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        var entry=Convert.FromHexString("A29E008026A2C4008021A2EA00801C");Check(Enumerable.Range(0,entry.Length).Select(i=>source.ReadByte(0x05F6EF+i)).SequenceEqual(entry),"IDA pins three16-bit table indices joining the common pure map loader");
        foreach(var pair in new[]{(Tier:0x28,Handler:0xF6EF,Index:0x9E),(Tier:0x29,Handler:0xF6F4,Index:0xC4),(Tier:0x2A,Handler:0xF6F9,Index:0xEA)})
        foreach(var lane in new[]{2,3,4})foreach(var effect in new[]{0x10,0x53})foreach(var mode in new[]{0,0x60})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1540,pair.Tier);m.WriteByte(0x1541,lane);m.WriteByte(0x1546,128);m.WriteByte(0xB7,effect);m.WriteByte(0xB0,24);m.WriteByte(0x1D6,mode);
            var expected=new byte[4096];var row=0;
            for(var index=pair.Index;;index+=2,row++)
            {
                var pointer=source.ReadWord(0x108ADD+index);if(pointer==0)break;if(row>=64)throw new InvalidDataException("Unterminated source row table");pointer|=0x100000;var margin=source.ReadByte(pointer);
                for(var column=margin;column<32-margin;column++){var tile=source.ReadByte(pointer+1+Math.Min(column,31-column)-margin);var at=row*64+column*2;expected[at]=tile;expected[at+1]=(byte)(column>=16?64:0);}
            }
            var tick=new OriginalImpactAnimation(source,m).ExecuteTick();Check(tick.Handler==pair.Handler&&tick.PpuWrites.Count==0&&m.Bytes.Span.Slice(0x10000,4096).SequenceEqual(expected),"Each formerly CPU-backed entry expands the actual source rows into the expected mirrored tile map");
            Check(m.ReadWord(0x801)==(lane==2?0x6000:lane==3?0x6800:0x7000)&&m.ReadWord(0x803)==0&&m.ReadWord(0x806)==0x580&&m.ReadByte(0x805)==127&&m.ReadByte(0x800)==128&&m.ReadByte(0x808)==0&&m.ReadByte(0x1546)==0,"Original selected-lane transfer andcompletion are retained");
            Check(m.ReadWord(lane==2?0x17DB:lane==3?0x17DF:0x17E3)==0&&m.ReadWord(lane==2?0x17DD:lane==3?0x17E1:0x17E5)==(lane==2&&mode==0x60?65520:0)&&m.ReadByte(0xB0)==(effect<32?26:24),"Menu scroll correction andphysical-effect background enable follow source conditions");maps++;
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);var b=game.State.Battle!;
        foreach(var t in PcSkillTestContexts.SourceTracks(bank).Where(t=>t.Action is 51 or 52).DistinctBy(t=>(t.Actor,t.Clip)))
        {
            var recipient=PcSkillTestContexts.Recipient(t);var favorite=PcSkillTestContexts.Favorite(t);var pid=t.Enemy?recipient:t.Actor;var eid=t.Enemy?t.Actor:recipient;var c=bank.Clips[t.Clip];var reference=new PcSkillLayerReference();var seen=new HashSet<string>();b.Presentation=null;b.PhysicalVisuals=null;
            b.Events=[new(0,t.Enemy,0,t.Action,t.Action==51?0:100,t.Result==0,false,t.Action==51?PcBattleEventKind.PowerBoost:PcBattleEventKind.Damage)];b.EventCursor=0;b.SkillVisuals=new(){[0]=new(t.Action,t.Result,t.Flags,t.Air,pid,eid){Context=t.Context}};game.BeginBattlePresentation();
            var expected=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:pid,enemyIdentity:eid,playerFavorite:t.Enemy?0:favorite,enemyFavorite:t.Enemy?favorite:0,
                observeEffects:(frame,m,v,front,body,back)=>
                {
                    var f=c.Visuals.Frames[frame];var p=c.Motion.Frames[frame];var key=string.Join('/',f.Overlays[0],f.Fills[0],f.LeftColumns,f.RightColumns,p.LeftPose,p.RightPose,p.LeftFlags,p.RightFlags,p.CameraX,p.CameraY);if(!seen.Add(key))return;b.Presentation!.Frame=frame;
                    var actual=PcBattleRenderer.Render(game,includeTerrain:false);var image=reference.Reference(m,v,actors:true,fill:f.Fills[0] is not null);
                    if(!actual.SequenceEqual(image)){File.WriteAllBytes(Path.Combine(root,"kaioken-failed-native.rgba"),actual);File.WriteAllBytes(Path.Combine(root,"kaioken-failed-original.rgba"),image);throw new InvalidOperationException("Native Kaioken composition differs:"+t+"/frame"+frame);}checks++;rasters++;
                },observeWrites:reference.Writes,observePalette:reference.Palette);
            Check(expected.Frames.SequenceEqual(c.Motion.Frames)&&expected.Cues.SequenceEqual(c.Motion.Cues),"Whole activation/beam motion,poses,camera andsound cues match source");
        }
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,57,0,20)];var fighter=g.State.Party[0];fighter.Hp=12345;fighter.MaxHp=60000;fighter.Ki=fighter.MaxKi=200;fighter.Bp=40;g.State.Hand[0]=new(8,8,5);g.BeginBattle(18);
        var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=40;foe.Ki=0;foe.Status=255;foe.Defense=8;
        var before=g.Save();var copy=PcSession.Restore(content,before);g.CommitRound([new(0,0,6,0)]);copy.CommitRound([new(0,0,6,0)]);Check(g.Save()==copy.Save(),"Actual Kaioken activation retains exact source gameplay andsaved future");
        var battle=g.State.Battle!;var activation=battle.Events.FindIndex(e=>e.Action==51&&e.Kind==PcBattleEventKind.PowerBoost);Check(activation>=0&&battle.SkillVisuals![activation].PlayerIdentity==57&&g.State.Party[0].Id==58,"Activation snapshots normal Goku before the mechanical form change");
        battle.EventCursor=activation;g.BeginBattlePresentation();Check(battle.Presentation!.SkillClip is not null&&battle.Presentation.PlayerIdentity==57,"Actual activation uses the complete native source clock andpre-boost identity");
        void Resume(string name)
        {
            battle.Presentation!.Frame=80;var state=g.Save();File.WriteAllText(Path.Combine(root,name+".pcsave.json"),state);var restored=PcSession.Restore(content,state);var ki=g.State.Party[0].Ki;var power=g.State.Party[0].Bp;var cursor=battle.EventCursor;
            Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(restored)),"Saved Kaioken pixels resume exactly");
            if(name=="native-kaioken-activation"){var bad=JsonNode.Parse(state)!;bad["Battle"]!["Events"]![cursor]!["Kind"]=0;var rejected=false;try{PcSession.Restore(content,bad.ToJsonString());}catch(InvalidDataException){rejected=true;}Check(rejected,"A power-up snapshot cannot be relabeled as a damage event");}while(g.BattlePresentationActive)Check(g.TickBattlePresentation()==restored.TickBattlePresentation(),"Saved Kaioken consumes the same remaining semantic event");
            Check(g.Save()==restored.Save()&&battle.EventCursor==cursor+1&&g.State.Party[0].Ki==ki&&g.State.Party[0].Bp==power,"Kaioken presentation advances once without repeating boost,damage,Ki cost orRNG");saved++;
        }
        Resume("native-kaioken-activation");while(battle.EventCursor<battle.Events.Count)g.AdvanceEvent();g.State.Hand[0]=new(8,8,5);g.State.Battle!.Enemies[0].Status=255;
        g.CommitRound([new(0,0,5,0)]);battle=g.State.Battle!;var beam=battle.Events.FindIndex(e=>e.Action==52&&e.Kind==PcBattleEventKind.Damage);Check(beam>=0&&battle.SkillVisuals![beam].PlayerIdentity==58,"Actual boosted beam snapshots Kaioken Goku independently oflater upkeep");battle.EventCursor=beam;g.BeginBattlePresentation();Check(battle.Presentation!.SkillClip is not null&&battle.Presentation.PlayerIdentity==58,"Actual boosted beam uses native source presentation");Resume("native-kaioken-beam");
        var bad=JsonNode.Parse(before)!;var old=PcSession.Restore(content,bad.ToJsonString());Check(old.State.Battle!.SkillVisuals is null,"Earlier saves invent no animation history");
        return [$"Native Kaioken presentation:{checks} checks,{maps} source-table/transfer vectors,{rasters} exact original composites,actual activation andboosted beam,snapshot identities57/58,{saved} saved pixel/event futures andunchanged mechanics/resources. No original CPU,window,audio device orplayer writes. Other special scenes/global acceptance remain open. Captures:{root}"];
    }
}
