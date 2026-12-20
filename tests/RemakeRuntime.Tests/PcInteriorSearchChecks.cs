using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcInteriorSearchChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var m=new EffectVmMemory();
        var terrain=new OriginalFieldTerrain(source,new OriginalFieldMap(source,50,true),m);
        var root=PcCapturePaths.Root(content,output);var vectors=0;var futures=0;var guards=0;var routes=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Bytes(int a,byte[] b){for(var i=0;i<b.Length;i++)Check(source.ReadByte(a+i)==b[i],"Pinned special Search source");}
        Bytes(0x03A0DA,[0xAD,0xA2,1,0x10,0x1D,0xAD,0x88,0x0D,0xC9,0x41]);
        Bytes(0x06D72F,[12,22,19,16,22,133,19,17,22,136,19,18,22,255]);
        Bytes(0x06D744,[19,83,13,58,5,218,0,1]);
        Check(source.ReadWord(0x06D109+30*2)==0xD72F,"Special Search names fieldscript30");
        m.WriteByte(0x1A1,128);
        var targets=new List<(int X,int Y,int Facing)>();
        for(var x=16;x<=240;x+=2)for(var y=16;y<=240;y+=4)for(var f=0;f<4;f++)
        {
            m.WriteWord(0x1A2,x);m.WriteWord(0x1A4,y);m.WriteByte(0xD59,f);m.WriteByte(0x1BC,0);terrain.CheckMovement();
            var raw=m.ReadByte(0xD88);Check(PcInteriorSearchRules.Terrain(data.Map(50),x,y,f)==raw,"Interior Search uses original ordered collision probes");
            foreach(var found in new[]{false,true})Check(PcInteriorSearchRules.Target(x,(byte)raw,found)==((x&128)!=0&&raw==source.ReadByte(0x03A0E3)&&!found),"Original target low-byte sign/terrain/quest gate");
            if((x&128)!=0&&raw==65)targets.Add((x,y,f));vectors++;
        }
        Check(targets.Count>0,"Actual room contains the hidden Search target");
        PcSession At((int X,int Y,int Facing) point,int zeni=0)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.StoryFlags.Clear();g.State.Map=11;g.State.X=816;g.State.Y=1904;g.State.WorldPlayerGroup=data.Map(11).PlayerGroup;g.State.TestAssisted=true;g.EnterRoom(59);
            g.State.X=point.X;g.State.Y=point.Y;g.State.Facing=point.Facing;g.State.Zeni=zeni;return g;
        }
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Interior Search canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Interior Search saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g){for(var i=0;i<8&&g.State.Dialogue is not null;i++)Step(g,h=>h.AdvanceDialogue());Check(g.State.Dialogue is null&&g.State.Story is null,"Interior Search releases field control");}
        void Bad(PcSession g,Action<PcSave> mutate)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutate(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed interior treasure accepted");}
        foreach(var point in targets.Where((_,i)=>i%Math.Max(1,targets.Count/8)==0).Take(8))foreach(var zeni in new[]{0,960,999})
        {
            var g=At(point,zeni);var party=JsonSerializer.Serialize(g.State.Party);var inventory=JsonSerializer.Serialize(g.State.Inventory);var rng=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks);
            Step(g,h=>h.Search());Check(g.State.Story?.Search?.InteriorTreasure==true&&g.State.Dialogue is{Script:218,Money:58}&&g.QuestFlag(22)&&g.State.Zeni==zeni,"One-time flag precedes original58 Zeni narration, not receipt");
            Check(g.CurrentDialoguePage!.Text.Contains("there"),"Original first text is retained");
            if(routes==0)
            {
                File.WriteAllText(Path.Combine(root,"interior-search-receipt.pcsave.json"),g.Save());File.WriteAllBytes(Path.Combine(root,"interior-search.rgba"),PcFieldRenderer.Render(g));
                Bad(g,s=>s.Story!.Search!.InteriorTreasure=false);Bad(g,s=>s.Story!.Search!.Object=0);Bad(g,s=>s.Story!.Search!.Item=1);Bad(g,s=>s.Dialogue!.Money=40);Bad(g,s=>s.Dialogue!.Script=6);Bad(g,s=>s.StoryFlags.Remove("quest:22"));Bad(g,s=>s.Story!.Search!.Effect=new());Bad(g,s=>s.Story!.Search!.EmptyTheft=true);
                var locked=g.Save();Check(!g.Move(1,0)&&!g.CanOpenFieldItems&&!g.CanOpenCharacterTools&&g.Save()==locked,"Interior Search excludes unrelated control atomically");guards++;
            }
            Step(g,h=>h.AdvanceDialogue());Check(g.State.Zeni==zeni,"No premature receipt after first text");
            Step(g,h=>h.AdvanceDialogue());Check(g.CurrentDialoguePage!.Text.Contains("58"),"Exact58 Zeni amount is shown");
            Step(g,h=>h.AdvanceDialogue());Check(g.State.Zeni==Math.Min(999,zeni+58)&&g.State.Story is null,"Source unsigned currency cap and receipt occur once");
            Check(party==JsonSerializer.Serialize(g.State.Party)&&inventory==JsonSerializer.Serialize(g.State.Inventory)&&rng==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks),"Treasure cannot heal, alter inventory, roll RNG or spend ticks");
            var after=g.State.Zeni;Step(g,h=>h.Search());Check(g.State.Dialogue?.Script==6,"Repeat target returns original empty result");Drain(g);Check(g.State.Zeni==after,"Repeated search cannot duplicate Zeni");
            Step(g,h=>h.ExitRoom());Step(g,h=>h.EnterRoom(59));g.State.X=point.X;g.State.Y=point.Y;g.State.Facing=point.Facing;
            Step(g,h=>h.Search());Check(g.State.Dialogue?.Script==6&&g.QuestFlag(22),"Actual room rebuild retains consumed treasure flag");Drain(g);routes++;
        }
        foreach(var point in new[]{(64,168,0),(128,168,0),(192,168,0)})
        {var g=At(point);Step(g,h=>h.Search());Check(g.State.Dialogue?.Script==6&&!g.QuestFlag(22),"Unmatched room59 target returns empty ground without claiming treasure");Drain(g);}
        // Find a route through the production collision owner, then execute
        // every walking command from the actual room spawn (no target warp).
        var walking=At((128,168,0));var canStand=typeof(PcSession).GetMethod("CanStand",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        bool Stand(int x,int y,int f)=>(bool)canStand.Invoke(walking,new object[]{x,y,false,f})!;
        var directions=new[]{(0,1),(0,-1),(-1,0),(1,0)};
        var queue=new Queue<(int X,int Y)>();var parents=new Dictionary<(int X,int Y),((int X,int Y) From,int Facing)>();
        var start=(walking.State.X,walking.State.Y);queue.Enqueue(start);parents.Add(start,(start,-1));
        ((int X,int Y) Point,int Facing)? goal=null;
        while(queue.Count>0&&goal is null)
        {
            var at=queue.Dequeue();
            for(var f=0;f<4;f++)
            {
                var next=(at.X+directions[f].Item1,at.Y+directions[f].Item2);var allowed=(f==0?at.Y<data.Map(50).Height-16:f==1?at.Y>=16:f==2?at.X>=16:at.X<data.Map(50).Width-16)&&Stand(at.X,at.Y,f);
                if(!allowed&&PcInteriorSearchRules.Target(at.X,PcInteriorSearchRules.Terrain(data.Map(50),at.X,at.Y,f),false)){goal=(at,f);break;}
                if(allowed&&parents.TryAdd(next,(at,f)))queue.Enqueue(next);
            }
        }
        Check(goal is not null,"Hidden pickup is reachable from normal room spawn");
        var target=goal!.Value;var commands=new List<int>();var cursor=target.Point;
        while(cursor!=start){var link=parents[cursor];commands.Add(link.Facing);cursor=link.From;}commands.Reverse();commands.Add(target.Facing);
        foreach(var f in commands)Step(walking,h=>h.Move(directions[f].Item1,directions[f].Item2));
        Check((walking.State.X,walking.State.Y)==target.Point,"Actual walking follows collision route without coordinates edits");
        Step(walking,h=>h.Search());Check(walking.State.Story?.Search?.InteriorTreasure==true,"Walking reaches actual hidden Search receipt");
        File.WriteAllText(Path.Combine(root,"interior-search-walking.pcsave.json"),walking.Save());File.WriteAllBytes(Path.Combine(root,"interior-search-walking.rgba"),PcFieldRenderer.Render(walking));
        Drain(walking);Check(walking.State.Zeni==58,"Actual room walking/Search grants hidden58 Zeni");
        var host=Path.Combine(root,"interior-search-host.json");DbzLotss.RemakePc.PcInstallVerification.Saved(content,Path.Combine(root,"interior-search-receipt.pcsave.json"),host);
        return [$"Native special interior Search: {vectors} direct original ordered-probe cases,{routes} assisted58-Zeni/repeat/reentry routes,{futures} saved futures,{guards} guards,{commands.Count} actual room walking commands and one read-only saved-host continuation. Source presentation/audio/global timing and full campaign acceptance remain unfinished."];
    }
}
