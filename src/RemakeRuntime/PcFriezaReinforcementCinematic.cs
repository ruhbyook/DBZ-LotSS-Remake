namespace DbzLotss.RemakeRuntime;

public sealed class PcFriezaReinforcementCinematicData
{
    public string[] Frames { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFriezaReinforcementFilmData? CompleteFilm { get; set; }
    public static void Validate(PcGameData data)
    {
        if(data.FriezaReinforcementCinematic is not{} movie)return;
        movie.CompleteFilm?.Validate();
        var images=data.Images.ToDictionary(i=>i.Id);
        if(movie.Frames is null||movie.Frames.Length!=97||movie.Frames.Any(id=>id is null||!images.TryGetValue(id,out var image)||image.Width!=256||image.Height!=224))
            throw new InvalidDataException("Invalid Piccolo reinforcement cinematic media.");
    }
}

public sealed partial class PcSession
{
    public bool FriezaReinforcementActive=>State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn};
    public PcBattleHudFrame? FriezaReinforcementHud=>FriezaReinforcementActive?new(State.Party.Select(HudFighter).ToArray(),State.Story!.Frieza!.Combat!.SuspendedBattle!.Enemies.Select(HudFighter).ToArray()):null;
    private bool BeginFriezaReinforcementCinematic()
    {
        if(Data.FriezaReinforcementCinematic is null)return false;
        var combat=State.Story!.Frieza!.Combat!;combat.Phase=PcFriezaCombatPhase.ReinforcementPlayback;combat.Timer=0;
        if(Data.FriezaReinforcementCinematic.CompleteFilm is not null){combat.ReinforcementFrame=0;State.Ticks++;}
        State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza};return true;
    }
    private void TickFriezaReinforcementCinematic()
    {
        if(!FriezaReinforcementActive)throw new InvalidOperationException("No Piccolo reinforcement cinematic is playing.");
        var combat=State.Story!.Frieza!.Combat!;
        if(combat.ReinforcementFrame is not null){TickCompleteFriezaReinforcement();return;}
        State.Ticks++;
        if(combat.Phase==PcFriezaCombatPhase.ReinforcementReturn)
        {
            if(++combat.Timer<33)return;
            combat.Timer=0;State.Story.Scene=null;FinishFriezaReinforcementCinematic();return;
        }
        if(combat.Timer+1<Data.FriezaReinforcementCinematic!.Frames.Length){combat.Timer++;return;}
        // Source00:8B28 resets the effect lane, then source fade61 returns
        // through33 live planning frames before message272 accepts control.
        combat.Timer=0;combat.Phase=PcFriezaCombatPhase.ReinforcementReturn;
    }
    private void FinishFriezaReinforcementCinematic()
    {State.Story!.Frieza!.Combat!.Phase=PcFriezaCombatPhase.ArrivalDialogue;StartMessage(272);}
    private static void ValidateFriezaReinforcement(PcSave save,PcGameData data)
    {
        if(save.Story?.Frieza?.Combat is not{} combat)return;
        if(combat.ReinforcementFrame is{} full&&(data.FriezaReinforcementCinematic?.CompleteFilm is null||combat.Phase!=PcFriezaCombatPhase.ReinforcementPlayback||full<0||full>=224||combat.Timer!=Math.Clamp(full-26,0,96)))throw new InvalidDataException("Invalid complete Piccolo arrival cursor.");
        if(combat.Phase is not(PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn))return;
        var limit=combat.Phase==PcFriezaCombatPhase.ReinforcementReturn?33:data.FriezaReinforcementCinematic?.Frames.Length??0;
        if(data.FriezaReinforcementCinematic is null||combat.Timer<0||combat.Timer>=limit||
            save.Story.Scene is not{Kind:PcEarlySceneKind.NamekFirstFrieza,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)
            throw new InvalidDataException("Invalid saved Piccolo reinforcement cinematic.");
    }
    public byte[] RenderFriezaReinforcement()
    {
        if(!FriezaReinforcementActive)throw new InvalidOperationException("No Piccolo reinforcement cinematic is playing.");
        var combat=State.Story!.Frieza!.Combat!;
        if(combat.ReinforcementFrame is{} frame){var film=Data.FriezaReinforcementCinematic!.CompleteFilm!;return film.Pictures[film.Frames[frame]].ToArray();}
        if(combat.Phase==PcFriezaCombatPhase.ReinforcementPlayback)return Content.Pixels(Data.FriezaReinforcementCinematic!.Frames[combat.Timer]).ToArray();
        var arena=PcBattleRenderer.RenderSuspended(this,combat.SuspendedBattle!,FriezaReinforcementHud!);
        var pixels=new byte[256*224*4];for(var i=3;i<pixels.Length;i+=4)pixels[i]=255;arena.CopyTo(pixels,256*PcBattleRenderer.FirstRow*4);
        var brightness=Data.TrainingJourney.FieldEntryBrightness[combat.Timer];
        for(var i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*brightness/15);
        return pixels;
    }
}
