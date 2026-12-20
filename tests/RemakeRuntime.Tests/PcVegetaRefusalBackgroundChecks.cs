using System.Text.Json;
using System.Reflection;
using DbzLotss.RemakeCore.Content.Effects;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcVegetaRefusalBackgroundChecks
{
    internal static object Run(PcContent c,string output,bool baseline)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior refusal evidence.");Directory.CreateDirectory(output);
        var checks=0;var frames=0;var futures=0;var different=0;var legacy=0;var retainedPixels=0;var histories=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var selection=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        if(!baseline)
        {
            var root="generated/qa-vegeta-refusal-background-20261206/baseline-v3";
            var ordinaryBackdrop=File.ReadAllBytes(Path.Combine(root,"history-0-frame-24-ordinary.rgba"));
            var reference=PcSession.Restore(c,File.ReadAllText(Path.Combine(root,"history-0-frame-24.pcsave.json")));var referenceObjects=Objects(reference);
            foreach(var path in Directory.GetFiles(root,"*-frame-*.pcsave.json"))
            {
                var name=Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(path));
                var oldImage=File.ReadAllBytes(Path.Combine(root,name+".rgba"));var expected=File.ReadAllBytes(Path.Combine(root,name+"-ordinary.rgba"));
                var g=PcSession.Restore(c,File.ReadAllText(path));var saved=g.Save();var retained=g.State.Battle!.Presentation!.NativeResult!.Current;
                var repaired=(EffectBattleGraphicsResidency)typeof(PcSession).GetMethod("LegacyCardRefusalArena",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,[g.State.Battle.Presentation.NativeResult])!;
                var repairedVideo=repaired.CreateVideo();var repairedMemory=repaired.CreateMemory();
                Check(retained.Vram.AsSpan(0,0x8000).SequenceEqual(repairedVideo.Vram.Span[..0x8000])&&retained.Cgram.AsSpan(0x100).SequenceEqual(repairedVideo.Cgram.Span[0x100..])&&retained.Oam.AsSpan().SequenceEqual(repairedVideo.Oam.Span),"Legacy repair preserves all UI/OBJ graphics,actor palettes and saved OAM.");
                Check(retained.Memory.AsSpan(0x71B,0x30).SequenceEqual(repairedMemory.Bytes.Span.Slice(0x71B,0x30))&&retained.Memory.AsSpan(0x3000,0x800).SequenceEqual(repairedMemory.Bytes.Span.Slice(0x3000,0x800))&&retained.Memory.AsSpan(0x1400,0xC0).SequenceEqual(repairedMemory.Bytes.Span.Slice(0x1400,0xC0)),"Legacy caption state,all glyphs and actor records remain exact.");
                for(var i=0;i<0x80;i++)Check(repairedVideo.Cgram.Span[0x80+i]==repairedMemory.ReadByte(0x1741+i),"Restored background colours match the ordinary source palette.");
                var image=PcBattleUiRenderer.Render(g,selection);var objects=Objects(g);
                Check(g.Save()==saved,"Legacy refusal rendering does not rewrite the saved owner.");
                File.WriteAllBytes(Path.Combine(output,"inspect-"+name+".rgba"),image);
                for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                {
                    var backdrop=retained.Memory[0xAD]<3?expected:ordinaryBackdrop;
                    var pixel=(y*256+x)*4;var foreground=y>=167||objects[pixel+3]!=0;
                    if(foreground){Check(image.AsSpan((y*256+x)*4,4).SequenceEqual(oldImage.AsSpan((y*256+x)*4,4)),"Legacy repair preserves Vegeta,his shadow and the complete caption.");retainedPixels++;}
                    else if(referenceObjects[pixel+3]==0)Check(image.AsSpan(pixel,4).SequenceEqual(backdrop.AsSpan(pixel,4)),$"Legacy refusal restores the ordinary background:{name} at{x},{y}.");
                }
                File.WriteAllBytes(Path.Combine(output,"legacy-"+name+".rgba"),image);File.WriteAllText(Path.Combine(output,"legacy-"+name+".pcsave.json"),saved);
                var copy=PcSession.Restore(c,saved);g.TickBattlePresentation();copy.TickBattlePresentation();Check(copy.Save()==g.Save(),"Legacy refusal has an exact saved future.");
                Check(!g.BattlePresentationActive||g.State.Battle!.Presentation!.NativeResult!.OrdinaryRefusalArena,"First legacy tick retains the restored background.");legacy++;futures++;
            }
            // Deliberately damaged background colours model the white landscape
            // variant without altering the actor/portrait palette banks.
            var source=File.ReadAllText(Path.Combine(root,"history-1-frame-48.pcsave.json"));var state=JsonSerializer.Deserialize<PcSave>(source)!;var n=state.Battle!.Presentation!.NativeResult!;
            for(var i=0x80;i<0xC0;i+=2){n.Current.Cgram[i]=255;n.Current.Cgram[i+1]=127;}
            var broken=JsonSerializer.Serialize(state);var gWhite=PcSession.Restore(c,broken);var whiteFixed=PcBattleUiRenderer.Render(gWhite,selection);
            var normal=PcSession.Restore(c,source);Check(whiteFixed.SequenceEqual(PcBattleUiRenderer.Render(normal,selection)),"Legacy white background-palette corruption is removed without touching the actor.");
            File.WriteAllText(Path.Combine(output,"legacy-white.pcsave.json"),broken);File.WriteAllBytes(Path.Combine(output,"legacy-white-fixed.rgba"),whiteFixed);legacy++;
        }
        foreach(var history in new[]{0,1,2})
        {
            var g=Fixture();var priorTicks=0;
            for(var round=0;round<history;round++)
            {
                g.State.Ticks=(g.State.Ticks&~7L)+1;g.State.FrameCounterOffset=0;
                g.State.Hand[0]=new(8,8,5);g.State.Hand[1]=new(8,8,3);
                g.CommitRound([Order(g,0,0,1),Order(g,1,1,0)]);
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)
                {
                    Check(++priorTicks<16000,"Prior native battle animations finish.");
                    if(g.BattlePresentationActive){if(g.NativeSelectionGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattlePresentation();}else g.BeginBattlePresentation();
                }
            }
            g.State.Ticks=(g.State.Ticks+7)&~7L;g.State.FrameCounterOffset=0;
            g.State.Hand[0]=new(8,8,3);g.State.Hand[1]=new(8,8,0);
            g.CommitRound([Order(g,1,0,0),Order(g,0,1,0)]);
            Check(g.State.Battle!.Events[0].Kind==PcBattleEventKind.CardRefused,"Public orders produce Vegeta's source refusal.");
            var ordinary=PcSession.Restore(c,g.Save());ordinary.State.Battle!.NativeGraphicsResidency=null;
            g.BeginBattlePresentation();ordinary.BeginBattlePresentation();
            Check(g.State.Battle!.Presentation?.NativeResult?.CardRefusal==true,"Native refusal owns the scene.");
            var changed=0;var start=g.Save();File.WriteAllText(Path.Combine(output,$"history-{history}-entry.pcsave.json"),start);
            for(var tick=0;g.State.Battle!.Presentation?.NativeResult?.CardRefusal==true;tick++)
            {
                Check(tick<1000,"Timed Vegeta refusal finishes.");
                if(tick is 0 or 8 or 24 or 48 or 72 or 96)
                {
                    var saved=g.Save();var image=PcBattleUiRenderer.Render(g,selection);var expected=PcBattleUiRenderer.Render(ordinary,selection);
                    if(!baseline)Check(image.SequenceEqual(File.ReadAllBytes(Path.Combine("generated/qa-vegeta-refusal-background-20261206/baseline-v3",$"history-{history}-frame-{tick}-ordinary.rgba"))),"New refusal pixels match the old qualified ordinary entry at the same tick.");
                    Check(g.Save()==saved,"Refusal drawing is read only.");if(!image.SequenceEqual(expected)){changed++;different++;}
                    File.WriteAllBytes(Path.Combine(output,$"history-{history}-frame-{tick}.rgba"),image);
                    File.WriteAllBytes(Path.Combine(output,$"history-{history}-frame-{tick}-ordinary.rgba"),expected);
                    File.WriteAllText(Path.Combine(output,$"history-{history}-frame-{tick}.pcsave.json"),saved);frames++;
                    if(!baseline)
                    {
                        Check(image.SequenceEqual(expected),"Refusal retains the normal terrain background after prior attacks.");
                        var copy=PcSession.Restore(c,saved);Check(copy.Save()==saved,"Refusal save is canonical.");Check(PcBattleUiRenderer.Render(copy,selection).SequenceEqual(image),"Saved refusal reloads exact pixels.");copy.TickBattlePresentation();var sibling=PcSession.Restore(c,saved);sibling.TickBattlePresentation();Check(copy.Save()==sibling.Save(),"Saved refusal has an exact future.");futures++;
                    }
                }
                g.TickBattlePresentation();ordinary.TickBattlePresentation();
            }
            Check(g.State.Battle.Events[g.State.Battle.EventCursor].Kind!=PcBattleEventKind.CardRefused,"Refusal advances to the following action.");
            histories.Add(new{PriorRounds=history,NativeTicks=priorTicks,DifferingPictures=changed});
        }
        var report=new{Passed=true,Checks=checks,Pictures=frames,LegacyCases=legacy,RetainedForegroundPixels=retainedPixels,SavedFutures=futures,DifferingPictures=different,Histories=histories,Baseline=baseline,AssistedComponentEvidence=true,NoGameWindow=true,NoAudioDevice=true,PlayerFilesChanged=false};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
        byte[] Objects(PcSession g)
        {
            var owner=g.State.Battle!.Presentation!.NativeResult!;
            var pair=((EffectBattleFramePlayer Player,EffectBattleMessages Messages))typeof(PcSession).GetMethod("CardRefusalPlayer",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,[owner,null])!;
            pair.Messages.ExecuteTick();
            var drawing=(EffectBattleDrawingFrame)typeof(PcSession).GetMethod("DrawNativeCardRefusal",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,[pair.Player,true])!;
            var video=(EffectVideoMemory)typeof(EffectBattleDrawingFrame).GetProperty("DisplayedVideo",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(drawing)!;
            var settings=drawing.FullRaster!.Settings!;
            return EffectMode0Renderer.Render(video,settings with{MainScreen=(byte)(settings.MainScreen&16),OpaqueBackdrop=false,Rows=settings.Rows!.Select(row=>row with{MainScreen=(byte)(row.MainScreen&16)}).ToArray()});
        }
        PcOrder Order(PcSession g,int player,int card,int skill)=>new(player,card,skill,g.BattleOrderTargets(player,card,skill).First());
        PcSession Fixture()
        {
            var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=16;g.State.X=896;g.State.Y=2048;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(c.Data,66,1,25),PcFighter.Create(c.Data,80,7,25)];
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=50000;}
            g.BeginBattle(78);foreach(var p in g.State.Battle!.Enemies){p.Hp=p.MaxHp=60000;p.Bp=50000;}
            return g;
        }
    }
}
