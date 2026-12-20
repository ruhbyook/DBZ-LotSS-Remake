using System.Text.RegularExpressions;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // The old imported Namek-child fragment included neighbouring name bytes.
    // Translate a saved reveal cursor through the two repaired insertions once,
    // using the fixed ancestry ledger rather than every future parent version.
    private static void RepairGuruNameReveal(PcGameData data,PcSave state)
    {
        if(state.Story?.Guru is null||
            state.Dialogue is not{Reveal:{} reveal} d||d.Script is not(234 or 309 or 354))return;
        if(d.SourceKind!="actor"||d.SourceValue!=(d.Script==354?34:97)||d.TargetValue!=(d.Script==354?82:84))return;
        var ops=data.Messages.SingleOrDefault(m=>m.Id==d.Script)?.Operations;
        if(ops is null||(uint)d.Operation>=ops.Length||ops[d.Operation].Pages is not{} pages||(uint)d.Page>=pages.Length)return;
        var template=pages[d.Page].Text;
        if(d.Script==354&&ops[d.Operation].Value==103&&data.GuruDepartureLegacyContentIdentities.Contains(state.Content)&&
            template=="{source} leaves the\ngroup.")
        {
            var oldName=data.GuruNameLegacyContentIdentities.Contains(state.Content)?"Chiaotzu":data.ActorTextNames[34];
            MapGuruReveal(reveal,[(oldName,data.ActorTextNames[34]),(" and   \n"," "),("leave","leaves"),(" the\n"," the\n"),("group.","group.")]);
            return;
        }
        if(!data.GuruNameLegacyContentIdentities.Contains(state.Content))return;
        if(!template.Contains("{source}",StringComparison.Ordinal)&&!template.Contains("{target}",StringComparison.Ordinal))return;
        string Name(int? id,bool old)
        {
            if(id is null)return "[source]";
            if(old&&id==34)return "Chiaotzu";
            if(old&&id==84)return "lbTsumuri aDende  JBa";
            return data.ActorTextNames.GetValueOrDefault(id.Value,data.Actor(id.Value).Name);
        }
        var pieces=new List<(string Old,string New)>();var at=0;
        foreach(Match token in Regex.Matches(template,@"\{source\}|\{target\}"))
        {
            pieces.Add((template[at..token.Index],template[at..token.Index]));
            var id=token.Value=="{source}"?d.SourceValue:d.TargetValue;
            pieces.Add((Name(id,true),Name(id,false)));at=token.Index+token.Length;
        }
        pieces.Add((template[at..],template[at..]));
        MapGuruReveal(reveal,pieces);
    }
    private static void MapGuruReveal(PcDialogueReveal reveal,IReadOnlyList<(string Old,string New)> pieces)
    {
        var oldLength=pieces.Sum(p=>p.Old.Length);
        if(reveal.Cursor<0||reveal.Cursor>oldLength||reveal.TailTicks>0&&reveal.Cursor!=oldLength)
            throw new InvalidDataException("Invalid older Guru name reveal.");
        var original=0;var corrected=0;
        foreach(var piece in pieces)
        {
            if(reveal.Cursor<=original+piece.Old.Length){reveal.Cursor=corrected+Math.Min(reveal.Cursor-original,piece.New.Length);return;}
            original+=piece.Old.Length;corrected+=piece.New.Length;
        }
    }
}
