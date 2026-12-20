using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcNamekPursuitChecks
{
    internal static int Run(PcSession entry,string output)
    {
        var content=entry.Content;var futures=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidDataException(why);}
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {
            var before=g.Save();var replay=PcSession.Restore(content,before);Check(before==replay.Save(),"Canonical pursuit save");
            action(g);action(replay);Check(g.Save()==replay.Save(),"Retained pursuit/frame/outcome future");
            _=PcSession.Restore(content,g.Save());
            if(raster)Check(PcNamekVillageRenderer.Render(g).AsSpan().SequenceEqual(PcNamekVillageRenderer.Render(replay)),"Retained pursuit raster future");futures++;
        }
        void Reject(PcSession g,Action<PcSave> mutation)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutation(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));throw new InvalidOperationException("Invalid pursuit save accepted.");}catch(InvalidDataException){}}
        var prepared=PcSession.Restore(content,entry.Save());var party=JsonSerializer.Serialize(prepared.State.Party);var seed=prepared.State.AttackRandom;
        for(var i=0;i<15;i++)
        {Check(!prepared.State.StoryFlags.Contains("quest:25"),"Rescue flag waits for source upload fade");Step(prepared,g=>g.TickStory());}
        Check(prepared.State.StoryFlags.Contains("quest:25")&&prepared.State.Dialogue?.Script==0x15B,"Original Gohan/child rescue narration");
        var pages=0;while(prepared.State.Dialogue is not null){Step(prepared,g=>g.AdvanceDialogue());pages++;}
        Check(pages==2&&prepared.NamekPursuitActive&&JsonSerializer.Serialize(prepared.State.Party)==party&&prepared.State.AttackRandom==seed,"Rescue text starts playable pursuit without resource grants");
        var start=prepared.Save();
        for(var route=0;route<4;route++)
        {
            var g=PcSession.Restore(content,start);g.State.AttackRandom=40110; // Explicit source-component seed,not earned route evidence.
            if(route==3){g.State.Inventory.Clear();for(var i=0;i<24;i++)g.State.Inventory.Add(new(0,content.Data.Items.Single(x=>x.Id==0).Attributes));}
            var before=g.State.Party.Select(p=>(p.Hp,p.Ki,p.Experience,p.Bp)).ToArray();var hand=JsonSerializer.Serialize(g.State.Hand);var defense=g.State.DefenseRandom;var zeni=g.State.Zeni;
            Reject(g,s=>s.Story!.Village!.Pursuit=null);Reject(g,s=>s.Story!.Village!.Pursuit!.Counter=1);Reject(g,s=>s.Story!.Village!.Pursuit!.PlayerX=64);Reject(g,s=>s.StoryFlags.Remove("quest:25"));
            var target=64;
            for(var frame=1;frame<=3543;frame++)
            {
                var p=g.State.Story!.Village!.Pursuit!;ushort pad=0;
                if(route==1&&frame>=384&&frame<3399)pad=(ushort)((frame/160%4) switch{0=>0x800,1=>0x400,2=>0x100,_=>0x200});
                if(route>=2&&frame>=384)
                {if(p.Shot!=0&&p.Age==1)target=p.PlayerY>=88?23:152;pad=(ushort)(0x200|(p.PlayerY<target?0x400:p.PlayerY>target?0x800:0));}
                if(frame%64==0||frame is 1 or 384 or 448 or 3400 or 3528 or 3543)Step(g,x=>x.TickNamekPursuit(pad),frame<3543);
                else g.TickNamekPursuit(pad);
                if(route==1&&frame==768)File.WriteAllBytes(Path.Combine(output,"pc-pursuit10734-playable.rgba"),PcNamekPursuitRenderer.Render(g));
            }
            var end=g.State.Story!.Village!.Pursuit!;var expectedHits=route==0?23:route==1?8:0;
            Check(end.Hits==expectedHits&&g.State.Story.Village.Phase==PcVillagePhase.ReturnFade&&g.State.X==2688&&g.State.Y==2680,"Actual pursuit hits and original physical field-return coordinates");
            Check(g.State.StoryFlags.Contains("quest:153")&&g.State.StoryFlags.Contains("quest:19")== (route>=2),"Actual escape completion/success flags");
            for(var i=0;i<g.State.Party.Count;i++)
            {
                var p=g.State.Party[i];var old=before[i];Check(p.Ki==old.Ki&&p.Experience==old.Experience&&p.Bp==old.Bp,"Pursuit changes no Ki/XP/BP");
                if(expectedHits==0)Check(p.Hp==old.Hp,"Hitless pursuit preserves HP");else Check(p.Hp==Math.Max(6,old.Hp-Math.Max(1,(old.Hp/10)&255)*expectedHits),"Source hit-dependent HP floor6");
            }
            Check(JsonSerializer.Serialize(g.State.Hand)==hand&&g.State.DefenseRandom==defense&&g.State.Zeni==zeni,"No field cards/defense RNG/Zeni spent by minigame");
            Reject(g,s=>s.StoryFlags.Remove("quest:153"));
            if(route>=2)Reject(g,s=>s.StoryFlags.Remove("quest:19"));
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
            if(route>=2){Reject(g,s=>s.Dialogue!.SourceValue=0);Reject(g,s=>s.Dialogue!.GiftAttributes=0);}
            Check(g.State.Dialogue?.Script==(route>=2?0x15C:0x15D),"Success/failure dialogue follows retained flag");
            while(g.State.Dialogue is not null)
            {
                if(g.State.Dialogue.PendingGift is not null)
                {Check(route==3&&g.State.Inventory.Count==24,"Full-bag success waits for explicit discard");Step(g,x=>x.ReplaceForGift(0));}
                else Step(g,x=>x.AdvanceDialogue());
            }
            Check(g.State.Story is null&&g.State.Phase==PcPhase.Field&&!g.State.Flying,"Completed source script releases ordinary Namek field control");
            Check(g.State.Inventory.Count(x=>x.Id==6)==(route>=2?1:0),"Guru reward occurs only on success,once");
            if(route>=2)Check(g.State.Inventory.Single(x=>x.Id==6).Attributes==content.Data.NamekPursuit.RewardAttributes,"Actual Guru attributes retained");
            var oldItems=g.State.Inventory.Count;g.Move(0,0);Check(g.State.Story is null&&g.State.Inventory.Count==oldItems,"Returning field does not replay the escape or reward");
        }
        // Isolate the cartridge's Y=damage alias: first actor damage32 reads
        // the next identity0C and skips damage; the actual child is not immune.
        var alias=PcSession.Restore(content,start);var child=new PcFighter{Id=84,Curve=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6};alias.State.Party.Insert(1,child);
        alias.State.Party[0].Hp=320;alias.State.Party[0].MaxHp=600;alias.State.Story!.Village!.PartyOrder=alias.State.Party.Select(p=>p.Curve!.Value).ToArray();
        alias.State.Story.Village.Pursuit=new(){Frames=3542,Counter=8206,PlayerX=64,EnemyX=288,Hits=1};alias.State.Story.Village.Audio!.History.Frame=3542;Step(alias,x=>x.TickNamekPursuit(0));
        Check(alias.State.Party[0].Hp==320&&alias.State.Party[1].Hp==46,"Preserve source damage-index alias rather than invented child immunity");
        var wrapped=PcSession.Restore(content,start);wrapped.State.Party[0].Hp=2560;wrapped.State.Party[0].MaxHp=3000;
        wrapped.State.Story!.Village!.Pursuit=new(){Frames=3542,Counter=8206,PlayerX=64,EnemyX=288,Hits=1};wrapped.State.Story.Village.Audio!.History.Frame=3542;Step(wrapped,x=>x.TickNamekPursuit(0));
        Check(wrapped.State.Party[0].Hp==2559,"Original low-byte quotient zero clamps to one before multiplying hits");
        var low=PcSession.Restore(content,start);low.State.Party[0].Hp=1;low.State.StoryFlags.Add("quest:19");
        low.State.Story!.Village!.Pursuit=new(){Frames=3542,Counter=8206,PlayerX=64,EnemyX=288,Hits=1};low.State.Story.Village.Audio!.History.Frame=3542;Step(low,x=>x.TickNamekPursuit(0));
        Check(low.State.Party[0].Hp==6&&low.State.StoryFlags.Contains("quest:19"),"Preserve source HP floor and existing success flag");
        Console.WriteLine($"Independent pursuit:four complete3543-frame routes,rescue15-tick upload/two pages,actual hits23/8/0,HP/reward/full-bag/field return and {futures} canonical futures; no CPU/player files.");
        return futures;
    }
}
