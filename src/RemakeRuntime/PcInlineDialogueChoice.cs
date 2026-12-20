namespace DbzLotss.RemakeRuntime;

public sealed record PcInlineDialogueChoice(PcDialoguePage Page,int Operation,int Kind,bool Pending);
public sealed partial class PcSession
{
    // These original prompts embed their options in the preceding text page.
    // Keep that page visible while its following event owns the decision.
    public PcInlineDialogueChoice? InlineDialogueChoice
    {
        get
        {
            if(State.Dialogue is not{} d||d.WaitTicks!=0||d.Shop is not null||d.PendingGift is not null||d.UnportedEvent is not null)return null;
            var ops=Data.Messages.Single(m=>m.Id==d.Script).Operations;
            var at=d.Operation;var pending=d.Choice is null;
            if(pending)
            {
                if((uint)at>=ops.Length||ops[at].Kind!="text"||ops[at].Pages is not{} pages||d.Page!=pages.Length-1)return null;
                at++;
            }
            if(at<1||at>=ops.Length||ops[at].Kind!="event"||ops[at].Value is not(4 or 6 or 25 or 27 or 28 or 29 or 31 or 42 or 45)||
                !pending&&d.Choice!=ops[at].Value||ops[at-1].Pages is not{Length:>0} prior)return null;
            if (ops[at].Value == 6 && (d.Script != 29 || State.Story?.OptionalTraining?.Phase != PcOptionalTrainingPhase.Offer)) return null;
            if (ops[at].Value == 42 && (d.Script != 331 || State.Story?.OptionalTraining?.Phase != PcOptionalTrainingPhase.Continue)) return null;
            // The crank handlers call the same original YES/NO selector.
            // Retain their preceding question for both fresh and solved rooms.
            if(ops[at].Value is 28 or 29&&(State.Story?.Search is not{CrankPrompt:true}||d.Script!=(ops[at].Value==28?227:228)))return null;
            if(ops[at].Value==31&&(d.Script!=267||State.Story?.NamekFusion?.Phase!=PcNamekFusionPhase.DendeOffer))return null;
            if(ops[at].Value==45&&(d.Script!=293||State.Story?.Gravity is not{Phase:PcGravityPhase.Instructions,SceneRequested:false}))return null;
            // Resolve substitutions through the same saved dialogue context.
            var projection=new PcDialogueState{Script=d.Script,Operation=at-1,Page=prior.Length-1,
                SourceValue=d.SourceValue,SourceKind=d.SourceKind,TargetValue=d.TargetValue,Money=d.Money};
            var page=ResolveDialoguePage(Data,projection)!;
            if(ops[at].Value==25)
            {
                if(d.Script!=0xC2||State.Story?.Stage!=PcStoryStage.NamekSurvivors)return null;
                // The patched ROM retains its dots-only page. Event25 draws
                // its choice cursor independently of the translated text.
            }
            return new(page,at,ops[at].Value,pending);
        }
    }
}
