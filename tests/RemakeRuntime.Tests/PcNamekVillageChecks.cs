using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcNamekVillageChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var cases=0;var pixelsChecked=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var replay=PcSession.Restore(content,saved);Check(replay.Save()==saved,"Village canonical save");action(g);action(replay);Check(g.Save()==replay.Save(),"Village retained future");_ = PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> mutation)
        {var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutation(saved);try{PcSession.Restore(content,JsonSerializer.Serialize(saved));}catch(Exception e)when(e is InvalidDataException or ArgumentException or InvalidOperationException){return;}throw new InvalidOperationException("Bad village save accepted");}
        Check(source.ReadWord(0x06D109+22*2)==0xD598&&source.ReadWord(0x0093EE+10*3)==0xBB71&&source.ReadWord(0x03B6A8+0x49*2)==0xCBC8,"Actual village source selectors");
        Check(data.NamekVillage.FirstScenario==source.ReadByte(0x04BCC5)&&data.NamekVillage.FirstEffect==source.ReadByte(0x05C522)&&data.NamekVillage.FirstActor==source.ReadByte(0x05C550)&&data.NamekVillage.FirstTarget==source.ReadByte(0x05C555),"Actual scripted battle request/action identities");
        foreach(var variant in Enumerable.Range(0,5))foreach(var mask in Enumerable.Range(0,8))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=808;g.State.Y=256;
            var count=variant==0?1:variant==1?6:variant==2?9:variant==3?4:5;
            PcFighter Fighter(int curve)
            {var p=PcFighter.Create(data,9,1,9);p.Curve=curve;p.Hp=5+curve;p.Ki=1;p.Experience+=curve*17;p.ActionCursor=3;p.Status=2;return p;}
            g.State.Party=Enumerable.Range(0,count).Select(Fighter).ToList();
            if(variant==3)g.State.Party[0].Hp=0;
            if(variant==4){var child=Fighter(12);child.Id=84;child.Level=0;child.Bp=0;g.State.Party.Insert(1,child);}
            // Explicit synthetic thirteen-record bank covers the actual stored
            // identity range without changing the nine on-field physical slots.
            g.State.StoredParty=Enumerable.Range(0,13).Select(Fighter).ToList();
            foreach(var pair in new[]{(4,1),(6,2),(28,4)})if((mask&pair.Item2)!=0)g.State.StoryFlags.Add($"quest:{pair.Item1}");
            g.State.StoryFlags.Add("quest:197");var reference=PcReferenceVillageParty.Prepare(rom,g.State);
            var economy=JsonSerializer.Serialize(new{g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            Step(g,x=>x.Move(0,0));Check(g.State.Story?.Stage==PcStoryStage.NamekVillage&&g.State.Story.Village?.Phase==PcVillagePhase.Prelude,"Grounded village rectangle enters named PC owner");
            Reject(g,s=>s.Story!.Village=null);Step(g,x=>x.TickStory());
            Check(g.State.Party.Select(PcReferenceVillageParty.Values).SequenceEqual(reference.Party),"Source ally construction/order "+variant+"/"+mask+" actual="+JsonSerializer.Serialize(g.State.Party.Select(PcReferenceVillageParty.Values))+" expected="+JsonSerializer.Serialize(reference.Party));
            Check(g.State.StoredParty.OrderBy(p=>p.Curve).Select(PcReferenceVillageParty.Values).SequenceEqual(reference.Stored),"Source stored actor records retain wounded stats/cursors/status");
            Check(g.State.StoryFlags.Where(f=>f.StartsWith("quest:")).Select(f=>int.Parse(f.AsSpan(6))).Order().SequenceEqual(reference.Flags),"All script16 prelude flag combinations");
            Check(g.State.Party.Single(p=>p.Curve==11) is{Id:97,Hp:55,Ki:10,Bp:10,Experience:0},"Dende identity0B is distinct from rescued child0C");
            if(variant==4)Check(g.State.Party.Select(p=>p.Curve).Take(4).SequenceEqual(new int?[]{0,1,12,2}),"Native49 swaps child with its next identity once");
            var party=JsonSerializer.Serialize(g.State.Party);var stored=JsonSerializer.Serialize(g.State.StoredParty);
            Reject(g,s=>s.Story!.Village!.PartyOrder=[1,2]);Reject(g,s=>s.Story!.Village!.Timer=33);
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==0x63,"Frieza's actual village script");
            var pages=0;
            while(g.State.Dialogue is not null)
            {
                for(var f=0;f<8;f++)Step(g,x=>x.TickStory());
                if(variant==0&&mask==0&&pages==4)
                {
                    while(g.State.Story!.Village!.Timer<33)Step(g,x=>x.TickStory());
                    var image=content.Image(data.NamekVillage.FirstImage);var sourcePixels=content.Pixels(image.Id);var rendered=PcNamekVillageRenderer.Render(g);var yy=g.State.Story!.Village!.FloatY;
                    for(var at=0;at<sourcePixels.Length/4&&pixelsChecked<32;at++)if(sourcePixels[at*4+3]!=0)
                    {var x=128-image.OriginX+at%image.Width;var y=yy-image.OriginY+at/image.Width;if((uint)x>=256||(uint)y>=224)continue;Check(sourcePixels.AsSpan(at*4,4).SequenceEqual(rendered.AsSpan((y*256+x)*4,4)),"Actual close-up pixels/palette/anchor above field background");pixelsChecked++;}
                    File.WriteAllBytes(Path.Combine(output,"pc-village10700-frieza.rgba"),rendered);
                }
                Step(g,x=>x.AdvanceDialogue());pages++;
            }
            Check(pages==5&&g.State.Story!.Village!.Phase==PcVillagePhase.BattleFade,"All five source Frieza/Namek/Dodoria pages precede scenario11");
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
            Check(g.State.Story!.Village!.Phase==PcVillagePhase.FirstBattle&&g.StoryNeedsTicks&&g.State.Battle is null,"Connected fixed first cinematic,without an ordinary player battle");
            Check(JsonSerializer.Serialize(g.State.Party)==party&&JsonSerializer.Serialize(g.State.StoredParty)==stored&&JsonSerializer.Serialize(new{g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni})==economy,"Cinematic grants no XP/healing/cards and spends no RNG/resources");
            var end=g.Save();Check(!g.Move(1,0)&&!g.ContinuePendingStory()&&g.Save()==end,"Cinematic cannot be skipped by movement/story request");
            if(variant==0&&mask==0)futures+=PcVillageSceneChecks.Run(g,output);
            Reject(g,s=>s.Story!.Village!.Phase=PcVillagePhase.FriezaDialogue);cases++;
        }
        // Enter through an actual legal walking step, not only an already
        // placed interior point. The long earned campaign route is separate.
        var crossed=false;
        foreach(var y in Enumerable.Range(256,144))
        {
            var walking=PcSession.New(content,skipOpening:true);walking.State.Map=9;walking.State.WorldPlayerGroup=1;walking.State.X=807;walking.State.Y=y;
            if(!walking.Move(1,0)||walking.State.X!=808)continue;
            Step(walking,g=>g.Move(0,0));Check(walking.State.Story?.Stage==PcStoryStage.NamekVillage,"Legal grounded crossing starts village");crossed=true;break;
        }
        Check(crossed,"An accessible walking edge reaches the village rectangle");
        Check(pixelsChecked==32,"Village art actually sampled");
        return [$"Independent village prelude/Frieza narration passes {cases} pure source roster/flag cases and {futures} saved futures,including Dende,KO/full-slot behavior,thirteen stored identities and single child swap.",
            "Natural map9 village trigger reaches the original five dialogue pages and fixed scenario11/effect60/Namek35/Dodoria27 animation; prior player stats/resources remain intact and decoded close-up pixels/anchors are checked without CPU/player files.",
            "Following cave/Cui/later Namek,complete background/layer/palette/fade/input timing/audio and the independent campaign remain unfinished; altered roster/flag fixtures establish component behavior only."];
    }
}
