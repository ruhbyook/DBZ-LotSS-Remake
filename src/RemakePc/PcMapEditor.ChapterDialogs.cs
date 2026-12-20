using System.Windows.Forms;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    // Studio checks replace this to inspect a dialog instead of showing it.
    private Func<Form,DialogResult>? inspectChapter = null;

    private DialogResult ShowChapter(Form form)
    {
        if (inspectChapter==null) return form.ShowDialog(campaignHub!=form && campaignHub!=null ? campaignHub : this);
        return inspectChapter(form);
    }
}
