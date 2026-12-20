using System.Windows.Forms;
using Target = DbzLotss.RemakePc.StudioPointer.Target;

namespace DbzLotss.RemakePc;

internal sealed partial class PcWorkshop
{
    internal Func<Form,DialogResult>? Inspect { get; set; }
    private static IEnumerable<Control> Fields(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            if (child is Panel or FlowLayoutPanel)
                foreach (var nested in Fields(child)) yield return nested;
        }
    }

    internal static Button ButtonNamed(Control owner,string name) =>
        Fields(owner).OfType<Button>().First(b=>b.Text.Trim()==name);
    internal DialogResult Show(Form form,IWin32Window owner)
    {
        using var pointer = guide.Guiding ? new StudioPointer(form,()=>Hint(form)) : null;
        return Inspect == null ? form.ShowDialog(owner) : Inspect(form);
    }

    private static Target? Hint(Form form)
    {
        var fields = Fields(form).ToArray();
        T Get<T>(string name) where T:Control => fields.OfType<T>().First(b=>b.AccessibleName==name);
        Target Confirm() => new((Button)form.AcceptButton!,"Confirm");
        Target Button(string text) => new(ButtonNamed(form,text),text);
        var title = form.Text;
        switch (title)
        {
            case "Duplicate fighter":
                if (Get<TextBox>("Fighter ID").Text!="spark") return new(Get<TextBox>("Fighter ID"),"Type spark");
                if (Get<TextBox>("Name (7 letters)").Text is "" or "New") return new(Get<TextBox>("Name (7 letters)"),"Name the robot Spark");
                return Confirm();
            case "Recolor fighter":
                return Get<NumericUpDown>("Hue shift").Value == 0 ? new(Get<NumericUpDown>("Hue shift"),"Try 120 degrees") : Confirm();
            case "Sprite frames   /   spark":
                var poses=fields.OfType<ListBox>().Single();
                if (poses.Items.Contains("charge")) return Button("Apply sheet");
                if (poses.Items.Contains("flash"))
                {
                    if (poses.SelectedItem?.ToString()!="flash") return new(poses,"Select flash");
                    var label=fields.OfType<TextBox>().Single();
                    return label.Text.Trim()!="charge" ? new(label,"Type charge") : Button("Rename");
                }
                return poses.SelectedItem?.ToString()=="guard" ? Button("Flash copy") : new(poses,"Select guard");
            case "Duplicate move":
                return Get<TextBox>("New move ID").Text!="surge" ? new(Get<TextBox>("New move ID"),"Type surge") : Confirm();
            case "Level attacks":
                if (Get<StudioPicker>("Primary").Text!="surge") return new(Get<StudioPicker>("Primary"),"Choose surge");
                var extra = fields.OfType<CheckedListBox>().Single();
                if (!extra.CheckedItems.Contains("piston") || extra.CheckedItems.Contains("ion-lance"))
                    return new(extra,"Check piston only");
                return Confirm();
            case "New film":
                return Get<TextBox>("Film ID").Text!="wake" ? new(Get<TextBox>("Film ID"),"Type wake") : Confirm();
            case "Shot    /    60 frames per second":
                if (string.IsNullOrWhiteSpace(Get<TextBox>("Caption").Text)) return new(Get<TextBox>("Caption"),"Write a short warning");
                return Confirm();
            case "Event properties":
                if (fields.OfType<CheckBox>().FirstOrDefault(c=>c.Text=="Repeat event") is { Checked:true } repeat) return new(repeat,"Turn off Repeat");
                var art=Get<StudioPicker>("Sprite");
                return art.Text!="fighter/spark/field" ? new(art,"Choose fighter/spark/field") : Confirm();
            case "sentry   /   Step 1":
                var pages = Get<TextBox>("Dialogue pages");
                if (pages.Text.Trim() is "" or "Standby.") return new(pages,"Write a challenge");
                if (Get<StudioPicker>("Cutscene").Text!="wake") return new(Get<StudioPicker>("Cutscene"),"Choose wake");
                if (Get<StudioPicker>("Next") is { SelectedIndex: > 0 } next) return new(next,"Choose Following step");
                var foe = Get<StudioPicker>("Base battle");
                if (!foe.Text.StartsWith("spark ")) return new(foe,"Choose spark level 1");
                return Button("Apply step");
        }
        if (title.EndsWith("/   Actor tracks"))
        {
            var tracks=fields.OfType<ListBox>().Single();
            return Button(tracks.Items.Cast<string>().Any(t=>t.Contains("fighter/spark/field")) ? "Apply tracks" : "Add actor");
        }
        if (title.StartsWith("Actor movement"))
        {
            if (!Get<TextBox>("Poses").Text.Contains("fighter/spark/field"))
                return Get<StudioPicker>("Sprite").Text!="fighter/spark/field" ?
                    new(Get<StudioPicker>("Sprite"),"Choose fighter/spark/field") : Button("Use only this");
            if (Get<NumericUpDown>("To X").Value==Get<NumericUpDown>("From X").Value)
                return new(Get<NumericUpDown>("To X"),"Set To X to 152");
            if (Get<NumericUpDown>("To Y").Value==Get<NumericUpDown>("From Y").Value)
                return new(Get<NumericUpDown>("To Y"),"Set To Y to 88");
            return Confirm();
        }
        return null;
    }
}
