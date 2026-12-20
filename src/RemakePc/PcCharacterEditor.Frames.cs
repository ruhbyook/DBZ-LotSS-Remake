using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;
namespace DbzLotss.RemakePc;

internal sealed partial class PcCharacterEditor
{
    internal static byte[] Assemble(IReadOnlyList<byte[]> cells)
    {
        if(cells.Count is <1 or >32 || cells.Any(c=>c.Length!=64*64*4))throw new InvalidDataException("Use 1 to 32 frames of 64 x 64.");
        byte[] sheet=new byte[64*64*4*cells.Count];
        for(int i=0;i<cells.Count;i++)
            for(int y=0;y<64;y++)Array.Copy(cells[i],y*256,sheet,(y*cells.Count+i)*256,256);
        return sheet;
    }
    internal void Frames()
    {
        if(current<0)return;
        var names=Actor.Poses.ToList();
        var pixels=PcModTools.ReadPng(PcModFiles.FileIn(root,Actor.Sheet),64*names.Count,64);
        var cells=new List<byte[]>();
        for(int i=0;i<names.Count;i++)
        {
            var frame=new byte[16384];
            for(int y=0;y<64;y++)Array.Copy(pixels,(y*names.Count+i)*256,frame,y*256,256);
            cells.Add(frame);
        }
        using var form=new StudioForm{Text="Sprite frames   /   "+Actor.Id,Font=Body,BackColor=Ink,ForeColor=TextColor,
            ClientSize=new(754,450),MinimumSize=new(730,435),StartPosition=FormStartPosition.CenterParent};
        var list=Choices();StyleList(list);list.Dock=DockStyle.Left;list.Width=185;
        var preview=new StudioCanvas{Dock=DockStyle.Fill,AllowDrop=true};
        var label=Box(140);
        int Index()=>list.SelectedIndex;
        void Select(int index)
        {
            list.Items.Clear();list.Items.AddRange(names.ToArray());
            list.SelectedIndex=Math.Clamp(index,0,names.Count-1);
        }
        list.SelectedIndexChanged+=(_,_)=>{if(Index()>=0){label.Text=names[Index()];preview.Invalidate();}};
        preview.Paint+=(_,e)=>{
            if(Index()<0)return;
            var g=e.Graphics;
            int k=Math.Max(1,Math.Min(preview.Width,preview.Height)/64),x=(preview.Width-64*k)/2,y=(preview.Height-64*k)/2;
            using var brush=new SolidBrush(Surface);
            for(int j=0;j<8;j++)for(int i=j%2;i<8;i+=2)g.FillRectangle(brush,x+i*8*k,y+j*8*k,8*k,8*k);
            using var sprite=BitmapOf(cells[Index()],64,64);
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(sprite,x,y,k*64,k*64);
        };
        void Add(byte[] bytes,string prefix)
        {
            if(cells.Count==32)throw new InvalidDataException("A sheet holds 32 poses.");
            string id=prefix;
            for(int i=1;names.Contains(id);i++)id=prefix+"-"+i;
            names.Add(id);cells.Add(bytes);Select(cells.Count-1);
        }
        void Import(string[] files,bool replace)
        {
            if(!replace && files.Length+cells.Count>32)throw new InvalidDataException("A sheet holds 32 poses.");
            var rows=files.Select(f=>PcModTools.ReadPng(f,64,64)).ToArray();
            if(replace){cells[Index()]=rows.Single();preview.Invalidate();return;}
            for(int i=0;i<rows.Length;i++)
            {
                string key=Path.GetFileNameWithoutExtension(files[i]);
                Add(rows[i],PcModFiles.ValidId(key) && key.Length<=58?key:"frame");
            }
        }
        void Browse(bool replace)
        {
            using var file=new OpenFileDialog{Filter="64 x 64 PNG|*.png",Multiselect=!replace};
            if(file.ShowDialog(form)==DialogResult.OK)Import(file.FileNames,replace);
        }
        preview.DragEnter+=(_,e)=>{if(e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;};
        preview.DragDrop+=(_,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] files)StudioUi.Guard(form,()=>Import(files,false));};
        void MoveBy(int direction)
        {
            int a=Index(),b=a+direction;if((uint)b>=cells.Count)return;
            (names[a],names[b])=(names[b],names[a]);(cells[a],cells[b])=(cells[b],cells[a]);Select(b);
        }
        void FlashCopy()
        {
            // Lighten opaque pixels without filling transparent PNG backgrounds.
            var flash = cells[Index()].ToArray();
            for (int i=0; i<flash.Length; i+=4)
            {
                if (flash[i+3]==0) continue;
                for (int c=0; c<3; c++) flash[i+c] += (byte)((255-flash[i+c])/2);
            }
            Add(flash,"flash");
        }
        var buttons=Bar(Tool("Add PNGs",()=>Browse(false),Blue),Tool("Replace",()=>Browse(true)),Tool("Duplicate",()=>Add(cells[Index()],"frame")), Tool("Flash copy", FlashCopy),
            Tool("Up",()=>MoveBy(-1)),Tool("Down",()=>MoveBy(1)),Tool("Remove",()=>{
                int i=Index();if(names[i]=="idle")throw new InvalidDataException("Keep the idle pose.");
                names.RemoveAt(i);cells.RemoveAt(i);Select(i);
            }),Tool("Apply sheet",()=>{
                string relative=Actor.Id+"-frames-"+Guid.NewGuid().ToString("N")[..8]+".png";
                CaptureRows();var next=Actor with {Sheet=relative,Poses=names.ToArray()};
                PcModTools.WritePng(Path.Combine(root,relative),Assemble(cells),64*cells.Count,64);
                var draft=cast.ToArray();draft[current]=next;
                library.SaveFile(root,file,draft,true);
                cast[current]=next;pose.Items.Clear();pose.Items.AddRange(next.Poses);pose.SelectedIndex=Index();
                RefreshArt();Record();form.Close();
            },Green));
        buttons.Dock=DockStyle.Bottom;
        var top=Bar(label,Tool("Rename",()=>{
            string id=label.Text.Trim();int i=Index();
            if(names[i]=="idle" || !PcModFiles.ValidId(id) || names.Contains(id))throw new InvalidDataException("Keep idle and choose a unique pose ID.");
            names[i]=id;Select(i);
        }),Note("Drop 64 x 64 PNGs here. Keep poses used by attacks or scenes."));
        form.Controls.AddRange([preview,list,buttons,top]);Select(pose.SelectedIndex);ShowTool(form);
    }
}
