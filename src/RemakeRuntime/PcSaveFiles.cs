using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DbzLotss.RemakeRuntime;

public static class PcSaveFiles
{
    public static PcSession Read(PcContent content,string path)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Decode(() =>
        {
            var source = File.ReadAllText(path);
            var game = PcSession.LoadSave(content, source);
            using var document = JsonDocument.Parse(source);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty(PcBattlePlanningDraft.SaveProperty, out var planning) &&
                planning.ValueKind != JsonValueKind.Null)
            {
                if (planning.ValueKind != JsonValueKind.Object ||
                    !planning.TryGetProperty(nameof(PcBattlePlanningDraft.Orders), out var orders) ||
                    orders.ValueKind != JsonValueKind.Array || orders.GetArrayLength() > game.State.Party.Count)
                    throw new InvalidDataException("Invalid saved battle planning structure.");
                var draft = planning.Deserialize<PcBattlePlanningDraft>() ??
                    throw new InvalidDataException("Missing saved battle planning state.");
                draft = draft.NormalizeLegacySkillMenu(game).NormalizePendingGohan(game).NormalizeProjectTargets(game);
                draft.Validate(game);
                game.LoadedBattlePlanning = draft;
            }
            return game;
        });
    }
    public static PcSession ReadCartridge(PcContent content,string path,int slot)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Decode(()=>PcSession.ImportCartridgeSlot(content,PcCartridgeSlots.Decode(File.ReadAllBytes(path)),slot));
    }
    private static PcSession Decode(Func<PcSession> decode)
    {
        try{return decode();}
        catch(Exception error)when(error is NullReferenceException or IndexOutOfRangeException or KeyNotFoundException)
        {throw new InvalidDataException("The selected file has an invalid game-save structure.",error);}
    }

    public static void Write(PcSession game, string path) => Write(game, path, null);

    public static void Write(PcSession game, string path, PcAudioPlaybackState? audio)
        => Write(game, path, audio, null);

    public static void Write(PcSession game, string path, PcAudioPlaybackState? audio, string? previousPath)
        => Write(game, path, audio, previousPath, null);

    public static void Write(PcSession game, string path, PcAudioPlaybackState? audio, string? previousPath, PcBattlePlanningDraft? planning)
    {
        ArgumentNullException.ThrowIfNull(game);
        var snapshot=game.Save();
        planning?.Validate(game);
        if (audio is not null || planning is not null)
        {
            var state = JsonNode.Parse(snapshot)!.AsObject();
            if (audio is not null) state[nameof(PcSave.AudioPlayback)] = JsonSerializer.SerializeToNode(audio);
            if (planning is not null) state[PcBattlePlanningDraft.SaveProperty] = JsonSerializer.SerializeToNode(planning);
            snapshot = state.ToJsonString();
        }
        _=Decode(()=>PcSession.Restore(game.Content,snapshot));
        var target=Path.GetFullPath(path);
        if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReadOnly)!=0)
            throw new UnauthorizedAccessException("The selected save is read-only. Choose another file.");
        // Write and flush a sibling first. A denied/locked/interrupted write
        // never opens the existing destination for truncation.
        var temporary=Path.Combine(Path.GetDirectoryName(target)!,"."+Path.GetFileName(target)+"."+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
            {
                using(var writer=new StreamWriter(stream,new UTF8Encoding(false),4096,leaveOpen:true))writer.Write(snapshot);
                stream.Flush(flushToDisk:true);
            }
            if(File.Exists(target))File.Replace(temporary,target,previousPath is null ? null : Path.GetFullPath(previousPath));
            else File.Move(temporary,target);
        }
        finally
        {
            try{File.Delete(temporary);}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }
}
