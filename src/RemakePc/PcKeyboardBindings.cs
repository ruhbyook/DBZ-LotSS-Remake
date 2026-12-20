using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;
namespace DbzLotss.RemakePc;

internal enum PcKeyboardButton { Up, Down, Left, Right, A, B, X, Y, L, R, Start, Select }
internal sealed class PcKeyboardBindings
{
    private static readonly KeyboardKey[] Original = [KeyboardKey.Up,KeyboardKey.Down,KeyboardKey.Left,KeyboardKey.Right,
        KeyboardKey.H,KeyboardKey.G,KeyboardKey.Y,KeyboardKey.T,KeyboardKey.Q,KeyboardKey.E,KeyboardKey.Space,KeyboardKey.Enter];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter(null,false) } };
    private sealed record FileData(int Version,Dictionary<PcKeyboardButton,KeyboardKey> Bindings);
    private readonly Dictionary<PcKeyboardButton,KeyboardKey> keys;
    private PcKeyboardBindings(Dictionary<PcKeyboardButton,KeyboardKey> values) { keys=new(values); }
    internal static PcKeyboardBindings Defaults() => new(Enumerable.Range(0,Original.Length).ToDictionary(i=>(PcKeyboardButton)i,i=>Original[i]));
    internal KeyboardKey this[PcKeyboardButton button] => keys[button];
    internal KeyboardKey Resolve(KeyboardKey logical)
    {var i=Array.IndexOf(Original,logical);return i<0?logical:keys[(PcKeyboardButton)i];}
    internal bool Pressed(KeyboardKey logical,Func<KeyboardKey,bool> query)=>query(Resolve(logical));
    internal bool Held(KeyboardKey logical,Func<KeyboardKey,bool> query)=>query(Resolve(logical));
    internal static bool Reserved(KeyboardKey key)=> key is KeyboardKey.Null or KeyboardKey.Escape or KeyboardKey.Tab or
        KeyboardKey.F1 or KeyboardKey.F2 or KeyboardKey.F3 or KeyboardKey.F4 or KeyboardKey.F5 or KeyboardKey.F9 or KeyboardKey.F11 or
        KeyboardKey.W or KeyboardKey.A or KeyboardKey.S or KeyboardKey.D or KeyboardKey.I or KeyboardKey.J or KeyboardKey.K or
        KeyboardKey.P or KeyboardKey.R or KeyboardKey.M or KeyboardKey.Comma or KeyboardKey.Period or
        KeyboardKey.PageUp or KeyboardKey.PageDown or KeyboardKey.Delete or KeyboardKey.Three or KeyboardKey.Five or KeyboardKey.Eight or
        KeyboardKey.LeftShift or KeyboardKey.RightShift or KeyboardKey.LeftControl or KeyboardKey.RightControl or
        KeyboardKey.LeftAlt or KeyboardKey.RightAlt or KeyboardKey.LeftSuper or KeyboardKey.RightSuper;
    internal bool TryAssign(PcKeyboardButton button,KeyboardKey key,out PcKeyboardBindings result,out string message)
    {
        result=this;
        if(!Enum.IsDefined(button)||!Enum.IsDefined(key)||Reserved(key))
        {message="That key is reserved for movement aliases or PC shortcuts.";return false;}
        var values=new Dictionary<PcKeyboardButton,KeyboardKey>(keys);var other=keys.FirstOrDefault(p=>p.Value==key);
        if(keys.Any(p=>p.Value==key)&&other.Key!=button)
        {values[other.Key]=keys[button];message=$"Swapped {button} and {other.Key}.";}
        else message=$"{button}: {Name(key)}";
        values[button]=key;result=new(values);return true;
    }
    internal static string Name(KeyboardKey key)=>key switch
    {KeyboardKey.Space=>"Space",KeyboardKey.Enter=>"Enter",KeyboardKey.Apostrophe=>"'",KeyboardKey.Slash=>"/",KeyboardKey.Backslash=>"\\",KeyboardKey.Equal=>"=",KeyboardKey.Minus=>"-",_=>key.ToString()};
    internal static string PathFor(string? profile)=>Path.Combine(profile??Path.GetDirectoryName(PcPlayerSaveStore.DefaultDirectory)!,"keyboard.json");
    internal static PcKeyboardBindings Read(string? profile)
    {
        try
        {
            using var file=File.OpenRead(PathFor(profile));if(file.Length>8192)return Defaults();
            var data=JsonSerializer.Deserialize<FileData>(file,Json);
            if(data is not{Version:1,Bindings:{} values}||values.Count!=Original.Length||
                Enumerable.Range(0,Original.Length).Any(i=>!values.ContainsKey((PcKeyboardButton)i))||
                values.Any(p=>!Enum.IsDefined(p.Key)||!Enum.IsDefined(p.Value)||Reserved(p.Value))||values.Values.Distinct().Count()!=Original.Length)return Defaults();
            return new(values);
        }
        catch(Exception error)when(PcPlayerSaveStore.Recoverable(error)){return Defaults();}
    }
    internal void Write(string? profile)
    {
        var path=PathFor(profile);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(file,new FileData(1,keys),Json);file.Flush(true);}File.Move(temp,path,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
