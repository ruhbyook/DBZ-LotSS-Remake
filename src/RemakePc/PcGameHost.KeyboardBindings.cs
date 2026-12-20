using Raylib_cs;
namespace DbzLotss.RemakePc;
internal readonly record struct PcKeyboardEditorInput(bool Up=false,bool Down=false,bool Left=false,bool Right=false,bool Confirm=false,bool Back=false,KeyboardKey Key=KeyboardKey.Null);
internal sealed partial class PcGameHost
{
    private PcKeyboardBindings keyboardBindings=PcKeyboardBindings.Read(saveDirectory);
    private bool keyboardEditorOpen;
    private int keyboardRow,keyboardListening=-1;
    private string keyboardMessage="Choose a button, then press a key. Used keys swap.";
    private static readonly PcKeyboardButton[] KeyboardRows=[PcKeyboardButton.Up,PcKeyboardButton.X,PcKeyboardButton.Down,PcKeyboardButton.Y,
        PcKeyboardButton.Left,PcKeyboardButton.L,PcKeyboardButton.Right,PcKeyboardButton.R,PcKeyboardButton.A,PcKeyboardButton.Start,PcKeyboardButton.B,PcKeyboardButton.Select];
#if LOTSS_MCP
    private bool KeyboardPressed(KeyboardKey key) => automationPress && KeyboardHeld(key);
    private bool KeyboardHeld(KeyboardKey key) => keyboardBindings.Held(key, automationKeys.Contains);
#else
    private bool KeyboardPressed(KeyboardKey key)=>keyboardBindings.Pressed(key,k=>Raylib.IsKeyPressed(k));
    private bool KeyboardHeld(KeyboardKey key)=>keyboardBindings.Held(key,k=>Raylib.IsKeyDown(k));
#endif
    private void OpenKeyboardEditor()
    {paused=true;debt=0;keyboardEditorOpen=true;keyboardListening=-1;keyboardRow=0;controllerInput.Suspend();}
    private void StoreKeyboardBindings(PcKeyboardBindings next)
    {
        keyboardBindings=next;
        try{next.Write(saveDirectory);}
        catch(Exception error)when(PcPlayerSaveStore.Recoverable(error))
        {keyboardMessage="Keys changed for this session; the settings file could not be saved.";}
    }
    private void ActivateKeyboardRow(bool physical)
    {
        if(keyboardRow==13){keyboardEditorOpen=false;keyboardListening=-1;controllerInput.Suspend();return;}
        if(keyboardRow==12){keyboardMessage="Default keyboard controls restored.";StoreKeyboardBindings(PcKeyboardBindings.Defaults());return;}
        if(physical)while(Raylib.GetKeyPressed()!=0){}
        keyboardListening=keyboardRow;keyboardMessage="Press a key for "+KeyboardRows[keyboardRow]+". Esc cancels.";
    }
    // The editor keeps standard recovery keys even when gameplay A/B are
    // assigned to arrows or Enter. Controllers retain their logical buttons.
    private PcKeyboardEditorInput ReadKeyboardEditorInput(Func<KeyboardKey,bool> pressed,KeyboardKey captured)=>new(
        Up:pressed(KeyboardKey.Up)||pressed(KeyboardKey.W)||ControllerPressed(KeyboardKey.Up),
        Down:pressed(KeyboardKey.Down)||pressed(KeyboardKey.S)||ControllerPressed(KeyboardKey.Down),
        Left:pressed(KeyboardKey.Left)||pressed(KeyboardKey.A)||ControllerPressed(KeyboardKey.Left),
        Right:pressed(KeyboardKey.Right)||pressed(KeyboardKey.D)||ControllerPressed(KeyboardKey.Right),
        Confirm:pressed(KeyboardKey.Enter)||ControllerPressed(KeyboardKey.H),
        Back:pressed(KeyboardKey.Escape)||ControllerPressed(KeyboardKey.G),Key:captured);
    private bool UpdateKeyboardEditor(PcKeyboardEditorInput? injected=null)
    {
        if(!keyboardEditorOpen)return false;
        var input=injected??ReadKeyboardEditorInput(k=>Raylib.IsKeyPressed(k),
            keyboardListening>=0?(KeyboardKey)Raylib.GetKeyPressed():KeyboardKey.Null);
        if(keyboardListening>=0)
        {
            if(input.Back&&input.Key is KeyboardKey.Null or KeyboardKey.Escape){keyboardListening=-1;keyboardMessage="Binding cancelled.";return true;}
            if(input.Key!=KeyboardKey.Null)
            {
                if(input.Key==KeyboardKey.Escape){keyboardListening=-1;keyboardMessage="Binding cancelled.";}
                else if(keyboardBindings.TryAssign(KeyboardRows[keyboardListening],input.Key,out var next,out var message))
                {keyboardListening=-1;keyboardMessage=message;StoreKeyboardBindings(next);}
                else keyboardMessage=message;
            }
            return true;
        }
        if(input.Back){keyboardEditorOpen=false;controllerInput.Suspend();return true;}
        if(input.Up)keyboardRow=(keyboardRow+12)%14;else if(input.Down)keyboardRow=(keyboardRow+2)%14;
        if(input.Left||input.Right)keyboardRow^=1;
        if(input.Confirm)ActivateKeyboardRow(injected is null);return true;
    }
    private static readonly System.Text.RegularExpressions.Regex KeyboardHintKeys = new(@"\b(H|G|Y|T|Q|E|Space|Enter)\b");
    private string KeyboardHints(string value)
    {
        if(value.StartsWith("SNES:",StringComparison.Ordinal)||value.StartsWith("Hold ",StringComparison.Ordinal))return value;
        // Only explicit PC instruction lines use these tokens. Story prose and
        // already formatted binding rows must never be rewritten.
        if(!(value.Contains("H/Enter",StringComparison.Ordinal)||value.Contains("H / Enter",StringComparison.Ordinal)||
            value.Contains("H:",StringComparison.Ordinal)||value.Contains("G:",StringComparison.Ordinal)||
            value.Contains("H assign",StringComparison.Ordinal)||value.Contains("Q/E",StringComparison.Ordinal)||value.StartsWith("Move:",StringComparison.Ordinal)))return value;
        var result=KeyboardHintKeys.Replace(value,m=>PcKeyboardBindings.Name(keyboardBindings.Resolve(Enum.Parse<KeyboardKey>(m.Value))));
        if(value.StartsWith("Move:",StringComparison.Ordinal)&&
            (keyboardBindings[PcKeyboardButton.Up]!=KeyboardKey.Up||keyboardBindings[PcKeyboardButton.Down]!=KeyboardKey.Down||
             keyboardBindings[PcKeyboardButton.Left]!=KeyboardKey.Left||keyboardBindings[PcKeyboardButton.Right]!=KeyboardKey.Right))
            result=result.Replace("arrows",string.Join("/",new[]{PcKeyboardButton.Up,PcKeyboardButton.Down,PcKeyboardButton.Left,PcKeyboardButton.Right}.Select(KeyboardButtonName)),StringComparison.Ordinal);
        return result;
    }
    private string KeyboardButtonName(PcKeyboardButton button)=>PcKeyboardBindings.Name(keyboardBindings[button]);
    private void DrawKeyboardEditor()
    {
        Raylib.DrawRectangle(190,65,900,675,Back);Text("Keyboard controls",230,90,30);
        Text("Arrows / WASD: choose   Enter / pad A: change   Esc / pad B: back",230,136,19);
        for(var i=0;i<14;i++)
        {
            var x=230+(i%2)*415;var y=185+(i/2)*66;var rect=new Rectangle(x,y,390,48);
            Raylib.DrawRectangleRec(rect,Panel);if(i==keyboardRow)Raylib.DrawRectangleLinesEx(rect,2,Accent);
            var label=i<12?KeyboardRows[i]+": "+KeyboardButtonName(KeyboardRows[i]):i==12?"Reset defaults":"Done";
            Text(label,x+16,y+12,21,keyboardListening==i?Accent:Ink);
            if(keyboardListening<0&&Raylib.IsMouseButtonPressed(MouseButton.Left)&&Raylib.CheckCollisionPointRec(ui.ToLogical(Raylib.GetMousePosition()),rect))
            {keyboardRow=i;ActivateKeyboardRow(true);}
        }
        Text(keyboardMessage,230,660,18,Accent);Text("Esc/F1 pause, Tab fast-forward and PC shortcuts stay available. Settings save automatically.",230,704,15);
    }
}
