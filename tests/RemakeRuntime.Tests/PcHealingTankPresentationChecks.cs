using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcHealingTankPresentationChecks
{
    internal static object Run(PcContent content,byte[] rom,string fixture,string pack,string audio,string parent,string priorAudio,string output)
    {
        var checks=0;var layers=0;var futures=0;var pcmChecks=0;var preserved=0;var rendered=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var art=content.Data.HealingTankArt??throw new InvalidDataException("Missing tank textures.");
        // Byte retention proves unchanged assets without re-running the old raster catalogue.
        byte[] Read(ZipArchive zip,string name){using var source=zip.GetEntry(name)!.Open();using var bytes=new MemoryStream();source.CopyTo(bytes);return bytes.ToArray();}
        using(var old=ZipFile.OpenRead(parent))using(var current=ZipFile.OpenRead(pack))
        {
            foreach(var e in old.Entries.Where(e=>e.FullName is not("game.json" or PcImageMaskCodec.Entry or PcSkillBankCodec.Entry)))
            {Check(SHA256.HashData(Read(old,e.FullName)).AsSpan().SequenceEqual(SHA256.HashData(Read(current,e.FullName))),"Previous media/skill bytes retained");preserved++;}
            var oldBank=Read(old,PcSkillBankCodec.Entry);var newBank=Read(current,PcSkillBankCodec.Entry);
            Check(oldBank.AsSpan(0,14).SequenceEqual(newBank.AsSpan(0,14))&&oldBank.AsSpan(18).SequenceEqual(newBank.AsSpan(18)),"All prior animation bytes retained except image count header");
            Check(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(newBank.AsSpan(14,4))==content.Data.Images.Count,"Updated catalogue count owns extended textures");
            var before=JsonDocument.Parse(Read(old,"game.json")).RootElement;var after=JsonDocument.Parse(Read(current,"game.json")).RootElement;
            foreach(var property in before.EnumerateObject().Where(p=>p.Name is not("Images" or "ImageMasks" or "PreviousContentIdentities" or "Opening" or "BattleArtwork")))
                Check(System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(property.Value.GetRawText()),System.Text.Json.Nodes.JsonNode.Parse(after.GetProperty(property.Name).GetRawText())),"Unchanged original game metadata:"+property.Name);
            var beforeBattle=System.Text.Json.Nodes.JsonNode.Parse(before.GetProperty("BattleArtwork").GetRawText())!;var afterBattle=System.Text.Json.Nodes.JsonNode.Parse(after.GetProperty("BattleArtwork").GetRawText())!;
            beforeBattle["Skills"]!["BinaryBank"]!["Sha256"]=null;afterBattle["Skills"]!["BinaryBank"]!["Sha256"]=null;
            Check(beforeBattle.ToJsonString()==afterBattle.ToJsonString(),"Battle metadata retained except bank checksum");
            Check(before.GetProperty("Images").Deserialize<PcImage[]>()!.SequenceEqual(after.GetProperty("Images").Deserialize<PcImage[]>()!.Take(content.Data.Images.Count-6)),"All old image metadata preserved");
        }
        using(var old=ZipFile.OpenRead(priorAudio))using(var current=ZipFile.OpenRead(audio))
            foreach(var e in old.Entries.Where(e=>e.FullName!="audio.json"))
            {Check(SHA256.HashData(Read(old,e.FullName)).AsSpan().SequenceEqual(SHA256.HashData(Read(current,e.FullName))),"Previous PCM bytes retained");preserved++;}
        foreach(var family in Enumerable.Range(0,3))foreach(var y in Enumerable.Range(48,41))
        {
            var expected=PcHealingTankReference.Layers(rom,family,y);var pixels=new byte[256*224*4];var priority=new byte[256*224];
            foreach(var part in new[]{1,0})
            {
                var image=content.Image(art.Images[family][part]);var source=content.Pixels(image.Id);
                for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
                {
                    var dx=128-image.OriginX+xx;var dy=(part==0?y:84)-image.OriginY+yy;
                    if((uint)dx>=256||(uint)dy>=224)continue;var from=yy*image.Width+xx;var to=dy*256+dx;
                    if(source[from*4+3]==0)continue;source.AsSpan(from*4,4).CopyTo(pixels.AsSpan(to*4,4));priority[to]=image.Priority![from];
                }
            }
            Check(pixels.AsSpan().SequenceEqual(expected.Pixels)&&priority.AsSpan().SequenceEqual(expected.Priority),$"Original tank static layers family{family}Y{y}");layers++;
        }
        var bank=new PcAudioBank(audio);Check(bank.Contains(PcSession.HealingTankAudioCue),"Finite tank PCM present");var clip=bank.Clip(PcSession.HealingTankAudioCue);
        Check(clip.LoopStart is null&&clip.LoopEnd is null&&clip.Frames>40*32000/60,"Tank starts and naturally releases without an invented loop");
        var receipt=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(audio,".export.json"))).RootElement;
        var trace=receipt.GetProperty("SourceFieldEffects").EnumerateArray().Single(e=>e.GetProperty("Id").GetString()==PcSession.HealingTankAudioCue);
        var cues=trace.GetProperty("Cues").Deserialize<PcMotionCue[]>()!;var echoes=trace.GetProperty("FrameEchoes").EnumerateArray().Select(e=>e.GetByte()).ToArray();
        Check(cues.Select(c=>(c.Frame,c.Command)).SequenceEqual(new[]{(0,17),(40,145)}),"Source start11/stop91 boundaries");
        var writes=PcBattleSoundReference.Dispatch(new OriginalEffectData(rom),cues,echoes);
        Check(writes.SequenceEqual(trace.GetProperty("PortWrites").EnumerateArray().Select(w=>(w.GetProperty("Frame").GetInt32(),w.GetProperty("Command").GetInt32()))),"Original sound queue matches offline port dispatch");
        var seed=File.ReadAllText(fixture);var g=PcSession.Restore(content,seed);g.State.TestAssisted=true;g.State.Map=9;g.State.NamekField=null;g.State.CaveProgress=null;g.State.CaveBoulder=null;g.EnterRoom(24);
        for(var i=0;i<22;i++)g.Move(0,-1);g.AdvanceDialogue();g.ChooseDialogue(0);
        var mixer=new PcAudioMixer(bank){Volume=1};var player=new PcBattleAudioPlayback(bank,mixer);var phases=new HashSet<PcHealingTankPhase>();var frame=0;
        while(g.HealingTankActive)
        {
            Check(++frame<400,"Presentation completes");var n=g.State.Story!.HealingTank!;var first=phases.Add(n.Phase);
            var expectedY=n.Phase==PcHealingTankPhase.Closing?48+n.Timer:n.Phase is PcHealingTankPhase.Closed or PcHealingTankPhase.FadeOut or PcHealingTankPhase.RestoredWait?88:48;
            Check(g.HealingTankLidY==expectedY,"Native lid follows original40-step closure and reset");
            Check(PcAudioCues.ForSession(g)=="music-0-0A","Tank retains original interior music");
            player.Synchronize(g);var voices=mixer.EffectVoices;player.Synchronize(g);Check(mixer.EffectVoices==voices,"Polling does not retrigger motor");
            if(g.HealingTankAudioFrame is{} at&&at*32000/60<clip.Frames)
            {
                var restored=PcSession.Restore(content,g.Save());var replayMixer=new PcAudioMixer(bank){Volume=1};var replay=new PcBattleAudioPlayback(bank,replayMixer);replay.Synchronize(restored);
                Check(replay.ActiveCue==PcSession.HealingTankAudioCue&&replay.SamplePosition==at*32000/60,"Saved tank seeks exact PCM position");
                var actual=new short[128];replayMixer.Mix(actual);Check(actual.AsSpan().SequenceEqual(clip.Samples.AsSpan(at*32000/60*2,128)),"Saved PCM samples match finite source stem");pcmChecks++;
                var paused=replayMixer.EffectPosition(PcSession.HealingTankAudioCue);replayMixer.Paused=true;replayMixer.Mix(actual);Check(actual.All(v=>v==0)&&replayMixer.EffectPosition(PcSession.HealingTankAudioCue)==paused,"Pause holds tank PCM");
                replayMixer.Paused=false;replayMixer.EffectSpeed=5;replayMixer.Mix(actual);Check(replayMixer.EffectPosition(PcSession.HealingTankAudioCue)==paused+320,"Tab5x advances finite tank sound");
            }
            if(first||n.Phase==PcHealingTankPhase.Closing)
            {
                var copy=PcSession.Restore(content,g.Save());Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Saved moving cover raster exact");rendered++;
                if(n.Phase==PcHealingTankPhase.Closing&&n.Timer is 0 or 20 or 39)
                    File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output)!,$"tank13503-cover-{n.Timer}.rgba"),PcFieldRenderer.Render(g));
            }
            var saved=PcSession.Restore(content,g.Save());g.TickStory();saved.TickStory();Check(g.Save()==saved.Save(),"Saved tank future exact");futures++;
        }
        Check(g.HealingTankLidY==48&&g.HealingTankAudioFrame is null,"Tank releases presentation owner at field return");
        Check(File.ReadAllText(fixture)==seed,"Read-only checkpoint unchanged");
        return new{Passed=true,Checks=checks,SourceLayerComparisons=layers,SavedPcmChecks=pcmChecks,ExactSavedFutures=futures,RenderedSamples=rendered,PreservedEntries=preserved,AssistedFixture=true,OriginalCpuExecuted=false,AudioDeviceOpened=false,PlayerFilesTouched=false,FullTankGlobalTimingComplete=false,FullCampaignComplete=false};
    }
}
