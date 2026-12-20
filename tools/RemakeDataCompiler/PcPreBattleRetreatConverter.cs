using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcPreBattleRetreatConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh retreat artwork output.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));
        if(source.ReadWord(0x01F871)!=0xA2AD||source.ReadWord(0x01D4FF)!=0x2E9C)throw new InvalidDataException("Unexpected source retreat owner.");
        byte[] before;using(var zip=ZipFile.OpenRead(previous))using(var input=zip.GetEntry("game.json")!.Open())using(var buffer=new MemoryStream()){input.CopyTo(buffer);before=buffer.ToArray();}
        var root=JsonNode.Parse(before)!.AsObject();var intro=root["BattleUi"]!["Introduction"]!.AsObject();
        var page=Resolve(source);
        if(intro["RetreatPage"] is{} previousPage)
        {
            var old=previousPage.Deserialize<PcEncounterCaptionPage>()??throw new InvalidDataException("Invalid previous retreat page.");
            if(old.AutomaticCompletion is not null||old.ExitTicks+1!=page.ExitTicks)
                throw new InvalidDataException("Expected the previous phase3-only retreat page.");
            // Correct only the end ownership. Existing artwork/typing must be exact.
            old.ExitTicks=page.ExitTicks;old.AutomaticCompletion=page.AutomaticCompletion;
            if(!JsonNode.DeepEquals(JsonSerializer.SerializeToNode(old),JsonSerializer.SerializeToNode(page)))
                throw new InvalidDataException("Previous retreat artwork differs from the qualified source.");
        }
        intro["RetreatPage"]=JsonSerializer.SerializeToNode(page);
        var parent=Convert.ToHexString(SHA256.HashData(before));
        foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(p=>p!.GetValue<string>()==parent))list.Add(parent);
        var partial=destination+".partial";Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        try
        {
            using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,root);}
            using(var content=new PcContent(partial,validateImagePixels:false,deferAnimations:true))if(content.Data.BattleUi?.Introduction?.RetreatPage is null)throw new InvalidDataException("Retreat artwork failed loader round trip.");
            File.Move(partial,destination);
        }
        catch{if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(destination+".retreat.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,Script=11,SourceEvent=3,SetupTicks=page.SetupTicks,ExitTicks=page.ExitTicks,Steps=page.Steps.Length,AutomaticCompletion=page.AutomaticCompletion,RequiresAcknowledgment=false,AllOtherArchiveEntriesRetained=true,NoSourceCpuExecuted=true,NoRuntimeRomRequired=true},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static PcEncounterCaptionPage Resolve(OriginalEffectData source)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x61,1);memory.WriteByte(0x25,2);memory.WriteByte(0x27,2);
        memory.WriteByte(0xD66,0x20);memory.WriteByte(0x1D0,2);memory.WriteByte(0xEA2,0x80);
        new OriginalMessageWindows(source,memory).Redraw();var script=new OriginalBattleVisualScript(source,memory);script.InitializeFieldTable();script.Start(11);
        var runner=new PcCaptionMessageReference(source,memory,null,_=>{},false);var steps=new List<PcEncounterCaptionStep>();var page=new PcEncounterCaptionPage();var setup=0;
        ushort[] Words(EffectVmMemory m)=>Enumerable.Range(0,1024).Select(i=>(ushort)m.ReadWord(0x3000+i*2)).ToArray();
        int ExitTicks(EffectVmMemory held)
        {
            var m=new EffectVmMemory(held.Bytes.Span);var r=new PcCaptionMessageReference(source,m,null,_=>{},false);m.WriteByte(0x47,0);m.WriteByte(0x48,0);
            for(var tick=0;tick<=64;tick++)
            {
                if(m.ReadByte(0x72E)>=128)
                {
                    if((m.ReadByte(0x72E)&127)!=3)throw new InvalidDataException("Retreat must end with original event3.");
                    // D4FF calls98BC field return. The runtime owns that return;
                    // no CPU or scene transition is executed by this producer.
                    return tick;
                }
                m.WriteByte(0x800,0);m.WriteByte(0x808,0);r.ExecuteTick();
            }
            throw new InvalidDataException("Retreat caption exit did not complete.");
        }
        for(var tick=0;tick<1024;tick++)
        {
            memory.WriteWord(0x4F,tick);memory.WriteByte(0x47,0);memory.WriteByte(0x48,0);memory.WriteByte(0x800,0);memory.WriteByte(0x808,0);
            var phase=memory.ReadByte(0x71B)&15;
            if(phase==3)
            {
                // Family1/236 at07:A9A1 ends FD (07:A9B5), not an FF-FF gate.
                // 01:D02D sets10;01:CDDB branches to phase6 before Blink/A/B.
                var flags=memory.ReadByte(0x71B)&0x70;var timer=memory.ReadWord(0x726);
                if(source.ReadWord(0x078F19)!=0x8F82||source.ReadByte(0x078F1B)!=7||source.ReadWord(0x07915A)!=0xA9A1||source.ReadByte(0x07A9B5)!=0xFD||flags!=0x10||timer!=0)
                    throw new InvalidDataException("Unexpected original retreat end-token/timer contract.");
                page.AutomaticCompletion=new((byte)flags,(ushort)timer);
                page.Steps=steps.ToArray();page.SetupTicks=setup;page.EnemyRevealTick=0;
                page.Continuation=memory.ReadWord(0x728);page.ExitTicks=ExitTicks(memory);
                if(page.ExitTicks!=page.AutomaticCompletion.Ticks)throw new InvalidDataException("Native retreat completion timing changed.");
                return page;
            }
            var before=Words(memory);runner.ExecuteTick();
            if(phase==1){var after=Words(memory);steps.Add(new(Enumerable.Range(0,1024).Where(i=>before[i]!=after[i]).Select(i=>new PcEncounterCaptionWrite(i,after[i])).ToArray(),memory.ReadByte(4) is 254 or 255));}
            else if(steps.Count==0)setup++;
            if(memory.ReadByte(0x72E)>=128)throw new InvalidDataException("Unexpected early retreat event.");
            if((memory.ReadByte(0x71B)&15)==1&&steps.Count==0)page.Border=Words(memory);
        }
        throw new InvalidDataException("Retreat caption did not reach its qualified automatic completion.");
    }
}
