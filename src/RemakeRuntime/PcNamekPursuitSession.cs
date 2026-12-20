namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    public bool NamekPursuitActive=>State.Story?.Village?.Phase==PcVillagePhase.Pursuit;
    public void TickNamekPursuit(ushort held)
    {
        if(!NamekPursuitActive||(held&~0xF00)!=0)throw new InvalidOperationException("No pursuit directional input is active.");
        State.Ticks++;State.Story!.Scene!.Frames++;AdvanceNamekPursuit(held);
    }
    private void AdvanceNamekPursuit(ushort held)
    {
        var owner=State.Story!.Village!;var previousHits=owner.Pursuit!.Hits;var seed=State.AttackRandom;PcNamekPursuit.Step(Data.NamekPursuit,owner.Pursuit!,held,ref seed);State.AttackRandom=seed;ObservePursuitAudio(previousHits);
        if(!owner.Pursuit!.Completed)return;
        var hits=owner.Pursuit.Hits;
        if(hits==0)QuestFlag(19,true);
        else
        {
            // The cartridge uses the multiplication result as Y for its0C
            // comparison,not the current physical slot X. Preserve that alias
            // across the typed party fields rather than granting child immunity.
            byte PartyByte(int at)
            {
                var slot=at/32;var offset=at%32;if(slot>=State.Party.Count)return 0;var p=State.Party[slot];
                long value=offset switch{0=>p.Hp>0&&!p.Unavailable?192:128,1=>p.Id,2=>p.Level,3 or 4=>p.Hp>>((offset-3)*8),5 or 6=>p.Ki>>((offset-5)*8),7 or 8 or 9=>p.Bp>>((offset-7)*8),10 or 11=>p.MaxHp>>((offset-10)*8),12 or 13=>p.MaxKi>>((offset-12)*8),14=>p.Curve==12?1:Data.Curves.FirstOrDefault(c=>c.Id==p.Curve)?.Levels.FirstOrDefault(l=>l.Level==p.Level)?.Rage??Data.Actor(p.Id).Rage,15 or 16 or 17=>p.Experience>>((offset-15)*8),19=>p.ActionCursor,20=>p.Attack,21=>p.Defense,22=>p.Style,23=>p.BattleDefense??Data.Actor(p.Id).Defense,25=>p.Status,27=>p.BattleFavorite??Data.Actor(p.Id).Favorite,28=>p.RosterIdentity??p.Curve??0,_=>0};return unchecked((byte)value);
            }
            foreach(var p in State.Party.Where(p=>p.Hp>0&&!p.Unavailable))
            {var damage=Math.Max(1,(p.Hp/10)&255)*hits;if(PartyByte(28+damage)!=12)p.Hp=Math.Max(6,p.Hp-damage);}
        }
        QuestFlag(153,true);State.X=2688;State.Y=2680;State.Flying=false;owner.Phase=PcVillagePhase.ReturnFade;owner.Timer=0;EnsureVillageAudio();
    }
}
