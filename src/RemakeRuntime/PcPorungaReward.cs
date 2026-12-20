namespace DbzLotss.RemakeRuntime;

public sealed class PcPorungaRewardData
{
    public int ChoiceFrame { get; set; }=698;
    public int MoonChoiceFrame { get; set; }=699;
    public PcDendeClip[] MoonVariants { get; set; }=[];

    internal void Validate(PcGameData data)
    {
        if(ChoiceFrame!=698||MoonChoiceFrame!=699||MoonVariants is null||MoonVariants.Length!=2)
            throw new InvalidDataException("Invalid Porunga reward branches.");
        for(var i=0;i<2;i++)
        {
            var clip=MoonVariants[i];var previous=data.Dende.Variants[i*2+1];
            if(clip is null||clip.Frames is null||clip.Pauses is null||clip.Frames.Length!=previous.Frames.Length+1||clip.GiftFrame!=700||
                clip.Pauses.Length!=previous.Pauses.Length||!clip.Pauses.Select(p=>p.Frame).SequenceEqual(previous.Pauses.Select(p=>p.Frame+(p.Frame>=ChoiceFrame?1:0)))||
                clip.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||!clip.Frames.Take(698).SequenceEqual(previous.Frames.Take(698))||
                clip.Frames.Any(id=>!data.Images.Any(image=>image.Id==id&&image.Width==256&&image.Height==224)))
                throw new InvalidDataException("Incomplete Moon/Tail reward movie.");
        }
    }

    internal static void ValidateChoice(PcSave save,PcGameData data)
    {
        var n=save.Story!.Dende!;
        if(n.RewardItem is null)return; // Existing saves retain their default choice.
        if(n.RewardItem!=20||data.Dende.Rewards is not{} rewards||(n.Variant&1)==0||n.Phase<PcDendePhase.Playback||
            n.Frame<rewards.MoonChoiceFrame)
            throw new InvalidDataException("Invalid saved Porunga reward choice.");
    }
}

public sealed partial class PcSession
{
    public int PorungaRewardItem=>State.Story?.Dende?.RewardItem??15;
    public bool PorungaRewardChoosing=>Data.Dende.Rewards is{} rewards&&State.Dialogue is null&&
        State.Story?.Dende is{Phase:PcDendePhase.Playback} n&&(n.Variant&1)!=0&&
        n.Frame==(n.RewardItem==20?rewards.MoonChoiceFrame:rewards.ChoiceFrame);

    public void SelectPorungaReward(int item)
    {
        if(!PorungaRewardChoosing||item is not(15 or 20))throw new InvalidOperationException("Choose a current Porunga reward.");
        // 04:CFFF toggles selection122E;04:D36B stores15 or14hex. Source
        // Moon media includes its extra directional frame before confirmation.
        // Selection owns no inventory,resources,flags or battle RNG.
        var n=State.Story!.Dende!;n.RewardItem=item==20?20:null;
        n.Frame=item==20?Data.Dende.Rewards!.MoonChoiceFrame:Data.Dende.Rewards!.ChoiceFrame;
    }
}
