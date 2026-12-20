using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekDendeReference
{
    public static object Run(string rom,string contentPath,string checkpoint)
    {
        var source=new OriginalEffectData(File.ReadAllBytes(rom));using var content=new PcContent(contentPath);
        var g=PcSession.Restore(content,File.ReadAllText(checkpoint));var frames=0;var actorTicks=0;var messageTicks=0;
        while(g.DendeDeathActive&&frames<1800)
        {
            var saved=g.State.Story!.ThirdFrieza!.DendeDeath!;var module=content.NativeBattleGraphics!;
            var n=new EffectVmMemory(saved.Current.Memory);if(saved.Stage==1)new EffectBattleActorSetup(module.Data,n).ResetScroll();
            var r=new EffectVmMemory(n.Bytes.Span.ToArray());
            var data=new MessageResources(new(content.Data.BattleUi!.Results!.Resources,[new EffectGraphicsReplacement(0x088000,content.Data.BattleUi.Font)]),module.Data);
            var input=g.DendeDeathNeedsConfirmation?(byte)128:(byte)0;n.WriteByte(0x47,input);r.WriteByte(0x47,input);n.WriteByte(0x48,0);r.WriteByte(0x48,0);
            new EffectBattleMessages(data,n).ExecuteTick();new PcCaptionMessageReference(source,r,null,null,true).ExecuteTick();
            Equal(n,r,0x71B,0x80,"message state");Equal(n,r,0x3000,0x800,"message tiles");messageTicks++;
            // Compare both source actor interpreters from the same observed private
            // checkpoint. Whole-frame raster/save continuation is checked separately.
            r=new EffectVmMemory(n.Bytes.Span.ToArray());var original=new OriginalActorAnimation(source,r);
            var native=module.CreateAnimation(new EffectActorAnimationSeed(n.Bytes.Span),new EffectActorPresentationServices(module.Data,_=>{}));
            foreach(var slot in new[]{0x1400,0x1440}){original.ExecuteActorUpdate(slot);native.ExecuteActorUpdate(slot);actorTicks++;}
            Equal(native.Memory,r,0xB6,4,"readiness");Equal(native.Memory,r,0x1400,0x300,"actor/scene state");Equal(native.Memory,r,0x1300,0x18,"sound queue");
            if(input!=0)g.ConfirmDendeDeath();g.TickStory();frames++;
        }
        if(g.DendeDeathActive||g.State.Party.Any(p=>(p.RosterIdentity??p.Curve)==11)||g.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==11).Hp!=0)throw new InvalidDataException("Dende source comparison did not reach death.");
        return new{Passed=true,Frames=frames,SourceActorTicks=actorTicks,SourceMessageTicks=messageTicks,SourceSoundQueues=true,FullRasterCompared=false,NoPlayerSaveWrites=true};
    }
    private sealed class MessageResources(EffectGraphicsData messages,EffectGraphicsData graphics):IEffectGraphicsData
    {
        public byte ReadByte(int a)=>messages.TryReadByte(a,out var b)?b:graphics.ReadByte(a);
        public int ReadWord(int a)=>ReadByte(a)|ReadByte(a+1)<<8;
        public int ImpactResourcePointer(byte t)=>graphics.ImpactResourcePointer(t);
        public ReadOnlyMemory<byte>? PlanarReplacement(int a)=>messages.PlanarReplacement(a)??graphics.PlanarReplacement(a);
    }
    private static void Equal(EffectVmMemory a,EffectVmMemory b,int start,int count,string label)
    {for(var i=start;i<start+count;i++)if(a.ReadByte(i)!=b.ReadByte(i))throw new InvalidDataException($"Dende {label} differs at {i:X4}: native{a.ReadByte(i):X2}/source{b.ReadByte(i):X2}.");}
}
