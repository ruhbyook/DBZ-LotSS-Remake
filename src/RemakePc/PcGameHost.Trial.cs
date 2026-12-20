using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal bool StudioTest { get; set; }
    private bool inspecting,journalOpen;
    private int journalOffset,variable;
    private string? checkpoint;
    private string[]? simulation;
    private void DrawJournal()
    {
        var rows=session.Journal().ToArray();
        journalOffset=Math.Clamp(journalOffset,0,Math.Max(0,rows.Length-17));
        Raylib.DrawRectangle(82,52,1116,696,Back);
        Text("QUESTS    /    PARTY STATUS",110,76,26,Accent);
        int y=133;
        if(rows.Length==0)Text("No active objectives.",110,y,20);
        foreach(var line in rows.Skip(journalOffset).Take(17)){Text(line,110,y,20);y+=30;}
        Text("Up / Down   Scroll        F10   Close",110,692,20,Accent);
    }
    private string[] Variables()=>session.DebugKeys().ToArray();
    private int trialOffset;
    private string? restartPoint;

    // CommitRound replaces the entire state. Keep the original snapshot across
    // turns and transformations, but never carry it across a load or map exit.
    private bool TrialInput()
    {
        if(session.State.Battle==null) restartPoint=null;
        else if(session.State.Phase==PcPhase.Battle) restartPoint??=session.Save();
        if(Key(KeyboardKey.F6)){simulation=null;inspecting=!inspecting;trialOffset=0;debt=0;return true;}
        if(Key(KeyboardKey.F8) && restartPoint!=null)
        {
            InstallLoadedSession(PcSession.Restore(content,restartPoint));
            return true;
        }
        if(inspecting)
        {
            if(Key(KeyboardKey.Escape)) inspecting=false;
            if(Key(KeyboardKey.T)){simulation=simulation==null?session.ProbeTrial():null;trialOffset=0;}
            if(Key(KeyboardKey.C))checkpoint=session.Save();
            if(Key(KeyboardKey.R) && checkpoint!=null){InstallLoadedSession(PcSession.Restore(content,checkpoint));restartPoint=null;}
            var keys=Variables();
            if(keys.Length>0)
            {
                if(Key(KeyboardKey.Tab))variable++;
                variable%=keys.Length;
                if(Key(KeyboardKey.Left))session.AdjustTrial(keys[variable],-1);
                if(Key(KeyboardKey.Right))session.AdjustTrial(keys[variable],1);
            }
            if(Key(KeyboardKey.Down))trialOffset++;
            if(Key(KeyboardKey.Up))trialOffset=Math.Max(0,trialOffset-1);
            return true;
        }
        if(!paused && Key(KeyboardKey.F7) && session.SkipTrialScene()){ResetOrders();debt=0;return true;}
        return false;
    }

    private void DrawTrial()
    {
        var lines=simulation??session.TrialReport().ToArray();
        trialOffset=Math.Clamp(trialOffset,0,Math.Max(0,lines.Length-17));
        Raylib.DrawRectangle(82,52,1116,696,Back);
        Raylib.DrawRectangle(82,52,1116,56,Panel);
        Text("PLAYTEST     /     "+(content.Mod?.Id??"Campaign")+"     /     "+session.State.Phase,108,66,26,Accent);
        int y=124;
        foreach(var line in lines.Skip(trialOffset).Take(17)){Text(line,110,y,20);y+=29;}
        var keys=Variables();
        if(keys.Length>0)Text("Tab   Select     Left / Right   Change     "+session.TrialValue(keys[variable%keys.Length]),110,626,19,Accent);
        Text("T   Toggle route test     C   Store checkpoint     R   Restore"+(checkpoint==null?" (empty)":" ready"),110,658,18);
        Text("Up / Down   Scroll        F6   Resume        F7   Skip scene        F8   Restart battle",110,695,20,Accent);
    }
}
