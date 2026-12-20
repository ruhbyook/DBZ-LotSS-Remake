using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;
internal static class PcPursuitConverter
{
    // Static graphics already decoded by the preserved source trace. Only
    // ordinary images and finite gameplay parameters enter the player bundle.
    internal static void Populate(PcGameData game,OriginalEffectData source,string assets,Action<string,int,int,byte[],int,int> image)
    {
        var vram=File.ReadAllBytes(Path.Combine(assets,"source-last.vram"));var palette=File.ReadAllBytes(Path.Combine(assets,"source-last.cgram"));
        if(vram.Length!=65536||palette.Length!=512)throw new InvalidDataException("Invalid decoded pursuit graphics input.");
        var d=new PcNamekPursuitData{Patterns=Enumerable.Range(0,28).Select(i=>source.ReadByte(0x00C259+i)).ToArray(),Bob=Enumerable.Range(0,64).Select(i=>(byte)(source.ReadByte(0x0481FE+i*2)>>6)).ToArray(),
            RescueMasks=Enumerable.Range(0,15).Select(i=>(ushort)source.ReadWord(0x05C273+(30-i)*2)).ToArray(),RewardAttributes=game.Items.Single(i=>i.Id==6).Attributes};
        var backdrop=palette[0]|palette[1]<<8;d.Backdrop=Enumerable.Range(0,3).Select(i=>{var c=(backdrop>>(i*5))&31;return(byte)((c<<3)|(c>>2));}).ToArray();game.NamekPursuit=d;
        int W(int at)=>vram[at&65535]|vram[(at+1)&65535]<<8;
        byte[] Tile(int word,int layer,int tileBase)
        {
            var rgba=new byte[256];
            for(var y=0;y<8;y++)for(var x=0;x<8;x++)
            {
                var xx=(word&0x4000)==0?x:7-x;var yy=(word&0x8000)==0?y:7-y;var at=tileBase*8192+(word&1023)*16+yy*2;
                var color=(vram[at&65535]>>(7-xx)&1)|(vram[(at+1)&65535]>>(7-xx)&1)<<1;if(color==0)continue;
                var pal=((layer*32+((word>>10)&7)*4+color)*2)&511;var rgb=palette[pal]|palette[pal+1]<<8;var target=(y*8+x)*4;
                for(var c=0;c<3;c++){var value=(rgb>>(c*5))&31;rgba[target+c]=(byte)((value<<3)|(value>>2));}rgba[target+3]=255;
            }
            return rgba;
        }
        void Background(string id,int screen,int layer,int tileBase)
        {
            var width=(screen&1)!=0?512:256;var height=(screen&2)!=0?512:256;var rgba=new byte[width*height*4];
            for(var y=0;y<height/8;y++)for(var x=0;x<width/8;x++)
            {
                var entry=(screen&252)*512+((y&31)*32+(x&31)+(x>>5)*1024+(y>>5)*((screen&1)!=0?2048:1024))*2;
                var pixels=Tile(W(entry),layer,tileBase);
                for(var row=0;row<8;row++)pixels.AsSpan(row*32,32).CopyTo(rgba.AsSpan(((y*8+row)*width+x*8)*4,32));
            }
            image(id,width,height,rgba,0,0);
        }
        Background(d.Near,0x69,2,4);Background(d.Far,0x73,3,5);
        // C3AD builds a six-row,14-word HUD in the otherwise cleared BG1 map.
        Array.Clear(vram,0x7800,2048);
        for(var row=0;row<6;row++)for(var b=0;b<28;b++)vram[0x7800+0x592+row*64+b]=source.ReadByte(0x00C413+row*28+b);
        var ui=new byte[256*224*4];
        for(var y=0;y<28;y++)for(var x=0;x<32;x++)
        {var tile=Tile(W(0x7800+(y*32+x)*2),0,2);for(var row=0;row<8;row++)tile.AsSpan(row*32,32).CopyTo(ui.AsSpan(((y*8+row)*256+x*8)*4,32));}
        image(d.Ui,256,224,ui,0,0);
        for(var digit=0;digit<10;digit++)image(d.Digits[digit],8,8,Tile((W(0x7E64)&0xFF00)|0x80|digit,0,2),0,0);
        for(var bar=0;bar<2;bar++)image(d.Bar[bar],8,8,Tile(0x2497+bar,0,2),0,0);
        var art=new PcFieldArtConverter(source);var objects=palette.AsSpan(256,256).ToArray();
        foreach(var part in new[]{(d.Player,0x00C53B,2),(d.Enemy,0x00C4BB,0),(d.EnemyAttack,0x00C4F9,0)})
        {var p=art.Layout(part.Item2,vram,objects,part.Item3);image(part.Item1,p.Width,p.Height,p.Pixels,p.X,p.Y);}
        for(var i=0;i<3;i++)
        {var p=art.Layout(source.ReadWord(0x00FA73+i*2),vram,objects,10);image(d.Shots[i],p.Width,p.Height,p.Pixels,p.X,p.Y);}
    }
    internal static void Upgrade(string reference,string previous,string assets,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        if(game.Format!="lotss-pc-content-15"||old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Expected preserved format15 village assets.");
        var count=game.Images.Count;game.Format="lotss-pc-content-19";
        try
        {
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            void Write(string name,byte[] bytes){using var target=output.CreateEntry(name,CompressionLevel.Fastest).Open();target.Write(bytes);}
            foreach(var oldImage in game.Images)
            {
                using var stream=old.GetEntry(oldImage.Entry)!.Open();using var buffer=new MemoryStream();stream.CopyTo(buffer);var rgba=buffer.ToArray();
                if(rgba.Length!=oldImage.Width*oldImage.Height*4||Convert.ToHexString(SHA256.HashData(rgba))!=oldImage.Sha256)throw new InvalidDataException("Parent image changed.");Write(oldImage.Entry,rgba);
            }
            Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),assets,(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
            PcNamekChildConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
            PcNamekCaveConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
            PcNamekCuiConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
        }
        using(var checkedContent=new PcContent(destination+".partial",intermediateFormat:19))Console.WriteLine($"Validated {game.Images.Count} ordinary PC images,{count} preserved,and input-driven pursuit data.");
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=count,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),DecodedVramSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(assets,"source-last.vram")))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
