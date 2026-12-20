using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcNamekFusionChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var pages=0;var guards=0;var moves=0;var routes=0;var pure=0;var replacements=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(Json(p))!;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Fusion canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Fusion exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed fusion save accepted");}
        void CompareGrowth(PcFighter p,int parameter,Action apply)
        {
            var m=new EffectVmMemory(new byte[0x20000]);var record=p.ToRecord(data);m.WriteByte(0xB00,record.SlotFlags);m.WriteByte(0xB01,p.Id);m.WriteByte(0xB02,p.Level);m.WriteWord(0xB03,p.Hp);m.WriteWord(0xB05,p.Ki);m.WriteWord(0xB07,(int)p.Bp);m.WriteByte(0xB09,(int)(p.Bp>>16));m.WriteWord(0xB0A,p.MaxHp);m.WriteWord(0xB0C,p.MaxKi);m.WriteWord(0xB0F,p.Experience);m.WriteByte(0xB11,p.Experience>>16);m.WriteByte(0xB0E,record.PriorityValue);m.WriteByte(0xB1C,2);
            m.WriteByte(0x1648,128);m.WriteByte(0x1D9,27);m.WriteByte(0x1DA,128);m.WriteByte(0x166A,0x38);m.WriteByte(0x164C,2);m.WriteByte(0x164D,parameter);m.WriteWord(0xA5,0xDBFE);m.WriteByte(0xA7,6);
            // The oracle calls the existing pure translated level routine.
            // It executes no original CPU instructions.
            PcReferenceCombat.GrantLevels(rom,m,0xB00,parameter);apply();
            Check((p.Level,p.Experience,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp)==(m.ReadByte(0xB02),m.ReadLong(0xB0F),m.ReadWord(0xB03),m.ReadWord(0xB0A),m.ReadWord(0xB05),m.ReadWord(0xB0C),(long)m.ReadLong(0xB07)),"Original additive fusion growth/cap/HP/Ki/XP/BP result");Check(p.ToRecord(data).PriorityValue==m.ReadByte(0xB0E),"Original scripted growth updates retained combat priority");pure++;
        }
        Check(source.ReadWord(0x01D477)==0xD91F&&source.ReadWord(0x01D479)==0xD92C&&source.ReadWord(0x03B6A8+0x5D*2)==0xD012,"Original fusion request/Dende choice/native entry pointers");
        var pair=Convert.FromHexString("A91022AEC601B01CA91122AEC601B014AD720109108D7201A910229BC601A911229BC6016B");
        for(var i=0;i<pair.Length;i++)Check(source.ReadByte(0x03D11F+i)==pair[i],"Original native64 inventory-pair test and one-of-each removal");
        Check(source.ReadWord(0x03B6A8+0x64*2)==0xD11F&&source.ReadWord(0x03B6A8+0x65*2)==0xD144,"Native64 item-pair removal and native65 palette flash are distinct");
        Check(source.ReadByte(0x06DC83)==0x1B&&source.ReadByte(0x06DC84)==0x65&&source.ReadByte(0x06DCB2)==0x1B&&source.ReadByte(0x06DCB3)==0x65,"Both fusion branches call palette flash65 rather than exchange64");
        var initial=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"map24-0-field")));
        Step(initial,s=>s.ToggleFlight());Check(initial.State.Flying,"Map24 flight takeoff");
        void Travel(int x,int y)
        {
            var map=data.Map(24);var start=(initial.State.X,initial.State.Y);var goal=(x,y);
            var open=new PriorityQueue<(int X,int Y),int>();var costs=new Dictionary<(int,int),int>{{start,0}};var previous=new Dictionary<(int,int),((int X,int Y) Parent,int Dx,int Dy)>();open.Enqueue(start,0);
            bool Probe(int px,int py)=>map.TerrainAt(px,py) is not(2 or 0x10);
            bool Legal((int X,int Y) at,int dx,int dy)
            {
                for(var i=1;i<=4;i++){var nx=at.X+dx*i;var ny=at.Y+dy*i;if(nx<16||ny<16||nx>map.Width-16||ny>map.Height-16)return false;if(dx!=0?!Probe(nx+dx*8,ny):!Probe(nx+4,ny+dy*4)||!Probe(nx-4,ny+dy*4))return false;}return true;
            }
            while(open.TryDequeue(out var at,out _))
            {
                if(at==goal)break;
                foreach(var (dx,dy) in new[]{(0,-1),(-1,0),(1,0),(0,1)})
                {var next=(at.X+dx*4,at.Y+dy*4);var cost=costs[at]+1;if(!Legal(at,dx,dy)||costs.TryGetValue(next,out var old)&&old<=cost)continue;costs[next]=cost;previous[next]=(at,dx,dy);open.Enqueue(next,cost+(Math.Abs(next.Item1-x)+Math.Abs(next.Item2-y))/4);}
            }
            Check(costs.ContainsKey(goal),"Legal terrain-aware flight route to the Namekians");var controls=new List<(int Dx,int Dy)>();for(var at=goal;at!=start;){var edge=previous[at];controls.Add((edge.Dx,edge.Dy));at=edge.Parent;}controls.Reverse();
            foreach(var (dx,dy) in controls){initial.State.EncounterDelay=59;Step(initial,g=>g.Move(dx,dy,true));Check(initial.State.Story is null&&initial.State.Battle is null,"Encounter-suppressed ordinary fusion approach");moves++;}Check((initial.State.X,initial.State.Y)==goal,"Native flight executes the planned route exactly");
        }
        Travel(1656,1168);Step(initial,s=>s.ToggleFlight());Check(!initial.State.Flying,"Namekian approach lands on source terrain");
        Step(initial,s=>s.Move(0,-1));var approached=initial.Save();File.WriteAllText(PcCapturePaths.State(content,output,"namek-fusion-approach"),approached);
        // Component variants retain actual earned records, then explicitly vary
        // missing NPC flags, active Dende/Scouters, damage, choice and cap.
        for(var variant=0;variant<8;variant++)
        {
            var g=PcSession.Restore(content,approached);var missing=variant==3?16:variant==4?17:0;var keep=variant is 1 or 3 or 7;
            if(missing!=0)g.State.StoryFlags.Add("quest:"+missing);
            if(missing==17){for(var i=0;i<16;i++){g.State.EncounterDelay=59;Step(g,x=>x.Move(1,0));}Step(g,x=>x.Move(0,-1));}
            if(variant!=0)
            {var d=Clone(g.State.StoredParty.Single(p=>p.Curve==11));d.Unavailable=false;d.BodyFlags=192;d.Hp=1;g.State.Party.RemoveAll(p=>p.Curve==11);g.State.Party.Add(d);Check(g.State.Party.Count(p=>p.Curve==11)==1,"Relocated Dende fixture replaces an existing survivor rather than duplicating him");}
            if(variant is 1 or 2 or 7){g.State.Inventory.Add(new(16,64));g.State.Inventory.Add(new(17,64));}
            if(variant==7){g.State.Inventory.Add(new(16,64));g.State.Inventory.Add(new(17,64));}
            if(variant==6)g.State.Inventory.Add(new(16,64));
            var piccolo=g.State.Party.Single(p=>p.Curve==2);piccolo.BattleRage=checked((byte)piccolo.ToRecord(data).PriorityValue);piccolo.Hp=7;piccolo.Ki=1;
            if(variant==5){piccolo.Level=data.Combat.LevelCaps[2];piccolo.Experience=data.Curves.Single(c=>c.Id==2).Levels.Single(l=>l.Level==piccolo.Level).Experience;}
            var originalStored=Json(g.State.StoredParty);var otherParty=Json(g.State.Party.Where(p=>p.Curve!=2));var protectedStored=Json(g.State.StoredParty.Where(p=>g.State.Party.All(a=>a.Curve!=p.Curve)));var resources=Json(new{g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.StoredGravityWins});var stock=g.State.Inventory.ToList();var priorFlag20=g.QuestFlag(20);
            Step(g,s=>s.Talk());while(g.State.Story is null&&g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}
            Check(g.State.Story?.NamekFusion is{Phase:PcNamekFusionPhase.FusionDialogue}&&g.State.Dialogue?.Script==(missing==0?266:missing==16?317:318),$"Original fusion branch variant{variant} at{g.State.X},{g.State.Y}/face{g.State.Facing}: {g.State.Story?.NamekFusion?.Phase},message{g.State.Dialogue?.Script}");
            Reject(g,s=>s.Story!.NamekFusion!.Parameter=3);Reject(g,s=>s.Story!.NamekFusion!.Parameter=s.Story.NamekFusion.Parameter==4?2:4);Reject(g,s=>s.Story!.NamekFusion!.OriginX++);Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekMap24);
            while(g.State.Story!.NamekFusion!.Phase==PcNamekFusionPhase.FusionDialogue)
            {
                var last=g.CurrentDialoguePage is not null&&g.State.Dialogue!.Operation==data.Messages.Single(m=>m.Id==g.State.Dialogue.Script).Operations.Length-1&&g.State.Dialogue.Page==data.Messages.Single(m=>m.Id==g.State.Dialogue.Script).Operations[^1].Pages!.Length-1;
                if(last)CompareGrowth(piccolo,missing==0?4:2,()=>{Step(g,s=>s.AdvanceDialogue());while(g.State.Story?.NamekFusion is{Phase:PcNamekFusionPhase.FirstFusionMovie,Timer:<17})Step(g,s=>s.TickStory());});else Step(g,s=>s.AdvanceDialogue());pages++;
            }
            while(g.State.Story?.NamekFusion?.Phase==PcNamekFusionPhase.FirstFusionMovie)Step(g,s=>s.TickStory());
            Check(Json(g.State.Party.Where(p=>p.Curve!=2))==otherParty&&Json(g.State.StoredParty)==originalStored,"Namekian growth affects only the selected active Piccolo, not other injuries/stored records");
            Check(!g.VisibleNpcs.Any(n=>n.Type==39)&&g.QuestFlag(16)&&g.QuestFlag(17)&&g.QuestFlag(7)==(missing==0),"Original fusion NPC removal and source bonus gate");
            Check(Json(g.State.Inventory)==Json(stock)&&g.QuestFlag(20)==priorFlag20,"Fusion palette native65 retains every carried card and existing exchange flag20");
            while(g.State.Dialogue?.Choice!=31)
            {if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}else Step(g,s=>s.TickStory());}
            File.WriteAllText(PcCapturePaths.State(content,output,$"namek-fusion-{variant}-choice"),g.Save());Reject(g,s=>s.Dialogue!.Choice=30);
            var partyAtChoice=g.State.Party.Select(Clone).ToArray();
            Step(g,s=>s.ChooseDialogue(keep?1:0));Check(g.QuestFlag(3)==keep,"Original Dende choice saves the source flag");
            while(g.State.Story?.NamekFusion is{} n)
            {
                if(n.Phase==PcNamekFusionPhase.BeforeOutcome&&n.Timer==31&&!keep&&!g.QuestFlag(7))CompareGrowth(piccolo,1,()=>Step(g,s=>s.TickStory()));
                else if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}
                else Step(g,s=>s.TickStory());
            }
            Check(Json(g.State.Inventory)==Json(stock)&&Json(new{g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.StoredGravityWins})==resources,"Fusion keeps other supplies/cards/RNG/Zeni/gravity");
            Check(Json(g.State.StoredParty.Where(p=>g.State.Party.All(a=>a.Curve!=p.Curve)&&p.Curve!=11))==Json(JsonSerializer.Deserialize<List<PcFighter>>(protectedStored)!.Where(p=>p.Curve!=11)),"Unrelated stored Goku/Nail/bench records remain intact");
            Check(keep?g.State.Party.Any(p=>p.Curve==11&&p.Hp==1):g.State.Party.All(p=>p.Curve!=11),"Dende choice preserves actual damaged active record or removes him");
            if(keep)Check(Json(g.State.StoredParty)==originalStored,"Keeping Dende does not prematurely store active growth");
            else foreach(var p in partyAtChoice)Check(Json(g.State.StoredParty.Single(s=>s.Curve==p.Curve))==Json(p),"Native5A stores the actual pre-choice-growth party before Dende removal");
            Check(!g.StoryNeedsTicks&&g.State.Map==24,"Fusion returns ordinary map24 control");
            File.WriteAllText(PcCapturePaths.State(content,output,$"namek-fusion-{variant}-field"),g.Save());if(variant==0)File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"namek-fusion-field.rgba"),PcFieldRenderer.Render(g));routes++;
        }
        for(var variant=0;variant<4;variant++)
        {
            var s=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(PcCapturePaths.State(content,output,$"map24-{(variant==3?3:1)}-field")))!;s.X=variant==2?1672:1656;s.Y=1168;s.Facing=1;
            if(variant is 1 or 2)s.StoryFlags.Add("quest:"+(variant==1?16:17));
            var g=PcSession.Restore(content,Json(s));var party=Json(g.State.Party);var stored=Json(g.State.StoredParty);var before=g.State.Inventory.ToList();var seen=new HashSet<PcNamekFusionPhase>();
            Step(g,x=>x.Talk());
            while(g.State.Dialogue is not null||g.State.Story?.NamekFusion is not null)
            {
                if(g.State.Story?.NamekFusion is{} n&&seen.Add(n.Phase))Reject(g,x=>x.Story!.NamekFusion!.Timer=999);
                if(g.State.Dialogue?.PendingGift is not null){Step(g,x=>x.ReplaceForGift(x.State.Inventory.FindIndex(i=>PcSession.CanDiscard(i)&&i.Id is not(6 or 29))));replacements++;}
                else if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}else Step(g,x=>x.TickStory());
            }
            Check(g.QuestFlag(2)&&g.State.Inventory.Count(i=>i.Id==6)==before.Count(i=>i.Id==6)+1&&g.State.Inventory.Count(i=>i.Id==29)==before.Count(i=>i.Id==29)+1,"Absent-Piccolo one-time Guru/Piccolo gifts, including full-bag replacement");
            Check(Json(g.State.Party)==party&&Json(g.State.StoredParty)==stored&&g.State.NamekField is null,"Gift branch does not fuse/heal/remove Namekians or change fighters");
            var stock=Json(g.State.Inventory);Step(g,x=>x.Talk());while(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}Check(g.State.Story is null&&Json(g.State.Inventory)==stock,"Repeat conversation never duplicates rewards");
            File.WriteAllText(PcCapturePaths.State(content,output,$"namek-gifts-{variant}-field"),g.Save());routes++;
        }
        return [$"Independent Namekian fusion: {routes} saved fusion/choice/cap/gift/full-bag routes,{pure} pure original growth comparisons,{moves} ordinary encounter-suppressed flight controls,{pages} dialogue confirmations,{replacements} full-bag replacements,{guards} malformed guards and{futures} exact saved futures pass.","Actual retained records and one-time gifts persist. Explicit damaged-Dende/Piccolo,Scouter,cap,missing-NPC and relocated gift components are not earned full-campaign acceptance. Source cinematic/global timing/audio/input/RNG,following guards/chase,later Frieza/finale andall53 acceptance remain open;no ROM/core executes in the runtime or these checks."];
    }
}
