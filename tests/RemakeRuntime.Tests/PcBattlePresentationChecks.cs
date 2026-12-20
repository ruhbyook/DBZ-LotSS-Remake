using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcBattlePresentationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        if(content.Data.BattleArtwork is not{} artwork)return ["Native battle presentation artwork is absent in legacy51 content; no original battle-art/animation acceptance claimed."];
        var source=new OriginalEffectData(rom);var assertions=0;var futures=0;var frames=0;var guards=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);assertions++;}
        string Stamp(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Canon(PcSession g){Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Presentation saved state is canonical");}
        void Bad(PcSession g,Action<JsonNode> alter)
        {var json=JsonNode.Parse(g.Save())!;alter(json);try{PcSession.Restore(content,json.ToJsonString());}catch(Exception ex)when(ex is InvalidDataException or ArgumentException or InvalidOperationException){guards++;return;}throw new InvalidOperationException("Malformed presentation accepted");}
        Check(artwork.MapFlags.SequenceEqual(Enumerable.Range(0,64).Select(i=>source.ReadByte(0x02E41B+i)))&&artwork.MapBackgrounds.SequenceEqual(Enumerable.Range(0,35).Select(i=>source.ReadByte(0x1D9532+i))),"Original map/arena selectors are converted, not guessed from chapter names");
        for(var i=0;i<20;i++)Check(content.Pixels(artwork.Backgrounds[i]).SequenceEqual(PcBattleArtworkConverter.Background(source,i)),"Native resource index retains original mode0 background pixels");
        Check(artwork.Cards.Distinct().Count()==648&&artwork.CardWidth==32&&artwork.CardHeight==64,"All nine attack/defense ranks and eight card classes are bundled");
        File.WriteAllBytes(Path.Combine(root,"card-example.rgba"),content.Pixels(artwork.Cards[PcBattleArtwork.CardIndex(8,8,5)]));
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(74);
        foreach(var enemy in g.State.Battle!.Enemies){enemy.Hp=1;enemy.Bp=1;enemy.Ki=0;}
        for(var i=0;i<5;i++)g.State.Hand[i]=new(8,8,0);
        g.CommitRound(g.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray());Canon(g);
        Check(g.State.Battle!.Events.Count>0,"Real native resolution produces presentation events");
        var beforeRender=g.Save();var idle=PcBattleRenderer.Render(g);Check(g.Save()==beforeRender&&idle.Length==256*128*4,"Native arena rendering is read-only");
        File.WriteAllBytes(Path.Combine(root,"battle-idle.rgba"),idle);
        var seen=new HashSet<string>{Stamp(idle)};var originalEvents=g.State.Battle.Events.Count;
        while(g.State.Battle is{} battle&&battle.EventCursor<battle.Events.Count&&g.State.Dialogue is null&&battle.RewardReceipt is null)
        {
            var control=PcSession.Restore(content,g.Save());control.AdvanceEvent();g.BeginBattlePresentation();Canon(g);
            var savedCursor=battle.EventCursor;var economy=(g.State.Ticks,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Party),JsonSerializer.Serialize(g.State.Inventory));
            Bad(g,j=>j["Battle"]!["Presentation"]!["Frame"]=-1);Bad(g,j=>j["Battle"]!["Presentation"]!["Event"]=999);Bad(g,j=>j["Battle"]!["Presentation"]!["Frames"]=1);
            try{g.AdvanceEvent();throw new Exception("Advance bypassed a presentation");}catch(InvalidOperationException){guards++;}
            while(g.BattlePresentationActive)
            {
                var copy=PcSession.Restore(content,g.Save());var a=PcBattleRenderer.Render(g);Check(a.SequenceEqual(PcBattleRenderer.Render(copy)),"Reload preserves the exact native presentation image");seen.Add(Stamp(a));
                if(savedCursor==0&&g.State.Battle!.Presentation!.Frame%12==0)File.WriteAllBytes(Path.Combine(root,$"pose-frame-{g.State.Battle.Presentation.Frame:000}.rgba"),a);
                if(g.State.Battle!.Presentation!.Frame==16&&savedCursor==0){File.WriteAllBytes(Path.Combine(root,"battle-impact.rgba"),a);File.WriteAllText(Path.Combine(root,"battle-presentation-partial.pcsave.json"),g.Save());}
                var ev=g.TickBattlePresentation();var cloneEvent=copy.TickBattlePresentation();Check(ev==cloneEvent&&g.Save()==copy.Save(),"Native presentation resumes the same future event");futures++;frames++;
                if(ev is null)Check(savedCursor==g.State.Battle!.EventCursor&&economy==(g.State.Ticks,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Party),JsonSerializer.Serialize(g.State.Inventory)),"Display frames cannot resolve damage,reroll cards,spend items or advance story");
            }
            Check(g.Save()==control.Save(),"Finishing a presentation performs exactly the existing event continuation once");Canon(g);
        }
        Check(seen.Count>3&&frames>=42,"Native combat displays moving/impact frames rather than one static actor panel");
        File.WriteAllText(Path.Combine(root,"battle-presentation-complete.pcsave.json"),g.Save());
        // A new content build must load the previous installed native save
        // without replaying combat or inventing presentation state.
        using(var previous=new PcContent(Path.Combine(output,"pc-search-effects51/game.pcdata")))
        {var old=PcSession.New(previous,skipOpening:true);old.BeginBattle(74);var loaded=PcSession.Restore(content,old.Save());Check(!loaded.BattlePresentationActive&&loaded.State.Party.Select(p=>p.Hp).SequenceEqual(old.State.Party.Select(p=>p.Hp)),"Previous native51 combat saves remain readable without replayed effects");}
        return [$"Native battle scene:{assertions} assertions,{frames} PC presentation frames,{futures} exact saved/image futures,{guards} guards,20 original arena resources and648 card faces. Real native event resolution remains independent; no ROM/core/player files/window/audio device at runtime. Exact move choreography,projectiles,source timings/FX/audio and full campaign acceptance remain unfinished. Capture directory:{root}"];
    }
}
