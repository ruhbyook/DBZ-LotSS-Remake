namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Desktop character tools retain the fighter's original roster identity,
    // independently of the sprite/body selected by a later chapter or Copy.
    public string CharacterDisplayName(PcFighter fighter)
    {
        var identity=fighter.RosterIdentity??fighter.Curve;
        string name;
        if(identity is{} roster&&Data.BattleUi is{} art&&art.Labels.TryGetValue(roster,out var label))
        {
            var glyphs=art.Glyphs.GroupBy(pair=>pair.Value).ToDictionary(group=>group.Key,group=>group.First().Key);
            name=label.All(glyph=>glyphs.ContainsKey(glyph))
                ? string.Concat(label.Select(glyph=>glyphs[glyph])).Trim()
                : Data.ActorTextNames.GetValueOrDefault(fighter.Id,Data.Actor(fighter.Id).Name);
        }
        else name=Data.ActorTextNames.GetValueOrDefault(fighter.Id,Data.Actor(fighter.Id).Name);
        if(fighter.Kaioken is{Active:true})return name+" (Kaio-Ken)";
        if(fighter.CopyOrigin is not null)return name+" (Copy)";
        if(fighter.BodyChangeOrigin is not null)return name+" (Body Change)";
        if(PcGiantForms.IsGiant(fighter.Id))return name+" (Great Ape)";
        if((identity==0&&(fighter.Id is 59 or 60))||(identity==1&&(fighter.Id is 63 or 102))||(identity==7&&fighter.Id==75))
            return name+" (Super Saiyan)";
        return name;
    }
}
