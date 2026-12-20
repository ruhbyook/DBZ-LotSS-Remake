using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcFieldAudioChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var cases=0;var rooms=0;var futures=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);cases++;}
        void Cue(PcSession g,string? expected)
        {var saved=g.Save();Check(PcAudioCues.ForSession(g)==expected&&g.Save()==saved,"Music selection preserves gameplay state and chooses source cue");var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcAudioCues.ForSession(copy)==expected,"Loaded game retains field music context");futures++;}
        var branch=Convert.FromHexString("ADE7012908D004A9008002A902CD0313F00909808D0313224A8404ADA101100EADE7014AB004A904801BA90A8017ADE7010AB0160A0A0AB0210AB01A0A0AB00E0AB00FA90322A185046BA90780F7A90980F3A90C80EFA90680EBA90580E7");
        for(var i=0;i<branch.Length;i++)Check(source.ReadByte(0x008D4E+i)==branch[i],"Actual original field/interior music bank/priority branch");
        // Literal expected map results from the source8D4E branch and48 source flag records.
        int[] commands=[3,9,7,7,7,3,7,9,7,12,7,12,7,7,7,7,12,7,12,7,9,7,12,12,12,12,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,7,3];
        for(var map=0;map<48;map++)
        {
            var flags=source.ReadByte(0x02E41B+map);Check(PcFieldMusicRules.Flags(map)==flags,"Every decoded source map flag retained");
            Check(PcFieldMusicRules.Select(flags,false)==new PcMusicCue(0,commands[map]),"Every source ordinary-field music selector");
            Check(PcFieldMusicRules.Select(flags,true)==new PcMusicCue(0,(flags&1)==0?4:10),"Interior retains source exterior sound family");
        }
        (byte Flags,bool Interior,int Bank,int Music)[] priorities=[(0x98,false,2,7),(0x18,false,2,5),(8,false,2,6),(2,false,0,9),(1,false,0,12),(0,false,0,3),(0x98,true,2,4),(0x99,true,2,10)];
        foreach(var v in priorities)Check(PcFieldMusicRules.Select(v.Flags,v.Interior)==new PcMusicCue(v.Bank,v.Music),"Source bit priority and bank selection");
        var opening=PcSession.New(content);Cue(opening,"victory");var pages=0;var openingTicks=0;
        while(opening.OpeningActive||opening.State.Dialogue is not null)
        {if(opening.CanAdvanceOpening||!opening.OpeningActive&&opening.State.Dialogue is not null){opening.AdvanceDialogue();Check(++pages<16,"Opening pages terminate");}if(opening.OpeningActive){opening.TickStory();Check(++openingTicks<16384,"Native opening field handoff terminates");}}
        Check(opening.State.Dialogue is null,"Original opening pages reach field control");Cue(opening,"music-0-03");
        foreach(var map in data.Maps.Where(m=>m.Id<48))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map.Id;g.State.X=Math.Clamp(map.SpawnX,0,map.Width-1);g.State.Y=Math.Clamp(map.SpawnY,0,map.Height-1);
            Cue(g,new PcMusicCue(0,commands[map.Id]).Id);
        }
        foreach(var room in data.Rooms.Where(r=>r.Door is not(4 or 9 or 50 or 63 or 158 or 159)&&r.ExteriorMap<48&&data.Map(r.ExteriorMap).Objects.Any(o=>o.Id==r.Door&&o.Enterable)))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=room.ExteriorMap;g.State.X=room.ReturnX;g.State.Y=room.ReturnY;
            Cue(g,new PcMusicCue(0,commands[room.ExteriorMap]).Id);g.EnterRoom(room.Door);Cue(g,new PcMusicCue(0,(source.ReadByte(0x02E41B+room.ExteriorMap)&1)==0?4:10).Id);
            g.ExitRoom();Cue(g,new PcMusicCue(0,commands[room.ExteriorMap]).Id);rooms++;
        }
        var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"audio12108-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        var late=PcSession.Restore(content,File.ReadAllText(Path.Combine(previous,"guards-0-outcome.pcsave.json")));Cue(late,"music-0-0C");late.State.TestAssisted=true;
        late.EnterRoom(122);Cue(late,"music-0-0A");File.WriteAllText(PcCapturePaths.State(content,output,"music-namek-room"),late.Save());late.ExitRoom();Cue(late,"music-0-0C");
        late.State.Inventory.Add(new(22,64));late.UseFieldUtility(late.State.Inventory.Count-1);Check(late.State.Story?.Stage==PcStoryStage.FieldEscape,"Actual retained late-Namek Escape starts");Cue(late,"music-0-0C");
        while(late.StoryNeedsTicks)late.TickStory();Cue(late,"music-0-0C");File.WriteAllText(PcCapturePaths.State(content,output,"music-namek-return"),late.Save());
        // Contexts without an ordinary field owner remain explicit rather than inferring a scene score.
        var unresolved=PcSession.New(content,skipOpening:true);unresolved.State.GokuShipField=new();Check(PcAudioCues.ForSession(unresolved)=="music-0-04","Ship carries its native interior music context");
        return [$"Independent field audio:48 source map flags/field/interior selectors,8 source priority vectors,{rooms} actual room entry/return paths,{futures} canonical music contexts and retained late-Namek room/Escape saves pass. Selection preserves gameplay state;cinematic/title music and physical output remain outside this scope."];
    }
}
