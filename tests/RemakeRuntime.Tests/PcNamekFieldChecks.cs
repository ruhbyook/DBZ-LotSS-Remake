using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcNamekFieldChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);var cases=0;var futures=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        var prefix=Convert.FromHexString("AD70013024C220ADA201C928039018C9C003B013ADA401C90001900BC99001B006E220A916");
        for(var i=0;i<prefix.Length;i++)Check(source.ReadByte(0x03F3A1+i)==prefix[i],"IDA-confirmed village trigger source");
        int[] bits=[0,3,7,24,27,29,30];
        foreach(var point in new[]{(807,256),(808,256),(959,399),(960,399),(808,255),(808,400),(312,872),(359,919),(311,872),(360,919),(336,871),(336,920),(384,880)})
        foreach(var mask in Enumerable.Range(0,128))foreach(var flight in new[]{false,true})
        {
            var flags=bits.Where((_,i)=>(mask&(1<<i))!=0).ToArray();
            var expected=PcReferenceNamekField.Request(point.Item1,point.Item2,flight,flags,127);
            if(!flight&&PcSession.NearNamekShip(point.Item1,point.Item2)&&new[]{0,3,7,27}.All(flags.Contains)&&!flags.Contains(24)&&expected.Script!=25)expected=new(26,true,127,null);
            else if(!flight&&flags.Contains(24)&&PcSession.NearNamekShip(point.Item1,point.Item2)&&new[]{0,3,7,27}.All(flags.Contains)&&expected.Script is null)expected=new(null,true,127,null);
            var game=PcSession.New(content,skipOpening:true);game.State.Map=9;game.State.WorldPlayerGroup=1;game.State.X=point.Item1;game.State.Y=point.Item2;game.State.Flying=flight;
            game.State.NamekField=new(){ReminderTicks=127};foreach(var f in flags)game.State.StoryFlags.Add($"quest:{f}");
            var save=game.Save();var resources=JsonSerializer.Serialize(new{game.State.Party,game.State.Hand,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni});
            game.Move(0,0);
            Check((game.State.PendingFieldScript??(game.State.Story?.Stage==PcStoryStage.NamekVillage?22:game.State.Story?.Stage==PcStoryStage.NamekCui?25:game.State.Story?.Stage==PcStoryStage.NamekDodoria?26:null))==expected.Script&&game.QuestFlag(24)==expected.ShipFlag&&game.State.NamekField.ReminderTicks==expected.Clock&&game.State.Dialogue?.Script==expected.Message,"Pure original Namek field request comparison");
            Check(JsonSerializer.Serialize(new{game.State.Party,game.State.Hand,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni})==resources,"Field requests spend no player resources");
            if(cases%31==0)
            {var copy=PcSession.Restore(content,save);copy.Move(0,0);Check(copy.Save()==game.Save(),"Namek field saved next request");_ = PcSession.Restore(content,game.Save());futures++;}
            cases++;
        }
        var reminder=PcSession.New(content,skipOpening:true);reminder.State.Map=9;reminder.State.WorldPlayerGroup=1;reminder.State.X=416;reminder.State.Y=880;
        foreach(var f in new[]{0,3,7,27,29})reminder.State.StoryFlags.Add($"quest:{f}");
        for(var i=0;i<127;i++)reminder.Move(0,0);Check(reminder.State.Dialogue is null,"Reminder waits128 ordinary idle frames");
        reminder.Move(0,0);Check(reminder.State.Dialogue?.Script==0xD1,"Source ship-danger reminder");
        var saved=reminder.Save();var replay=PcSession.Restore(content,saved);reminder.AdvanceDialogue();replay.AdvanceDialogue();futures++;
        Check(reminder.State.Dialogue is null&&reminder.Save()==replay.Save()&&reminder.State.NamekField?.ReminderTicks==0,"Reminder event26 closes and resets saved interval");
        reminder.State.X=336;reminder.State.Y=896;reminder.Move(0,0);
        Check(reminder.State.PendingFieldScript is null&&reminder.State.Story?.Stage==PcStoryStage.NamekDodoria&&reminder.QuestFlag(24),"Returning near ship requests story only once");
        return [$"Independent Namek field triggers pass {cases} pure original village/Cui/ship coordinate/flag/flight comparisons and {futures} saved futures,including128 idle-frame reminders.",
            "Village,Cui and ship requests preserve player resources and retain unfinished story owners explicitly; reminders resume field control. Full requested encounters and the independent campaign remain unfinished."];
    }
}
