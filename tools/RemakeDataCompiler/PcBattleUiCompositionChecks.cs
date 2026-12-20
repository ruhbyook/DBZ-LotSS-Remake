using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleUiCompositionChecks
{
    public static object Verify(PcContent content, OriginalEffectData source, string outputDirectory)
    {
        var comparisons = new List<object>();
        var pixelsCompared = 0;
        var fontMemory = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, fontMemory).LoadPlanar(0x088000, 0x9000);
        var font = fontMemory.Bytes.Slice(0x9000, fontMemory.ReadWord(0x89)).ToArray();
        foreach (var player in new[] { 0, 1 })
        {
            var game = Component();
            var fighter = game.State.Party[player];
            var memory = Memory();
            Write(memory, 0xB00, fighter.Id, fighter.Level, fighter.Hp, fighter.MaxHp,
                fighter.Ki, fighter.MaxKi, fighter.Bp, fighter.ToRecord(content.Data).FavoriteCardStyle);
            memory.WriteByte(0xD66, 0x27);
            new OriginalMessageWindows(source, memory).Redraw();
            var labels = new OriginalPlanningMenuArtwork(source, memory);
            labels.Label(0x18, 0x116); labels.Label(0x19, 0x122);
            labels.Label(0x1D, 0x1A2); labels.Label(0x1C, 0x222);
            OriginalHudResource.Draw(source, memory, 0x2A, 0x9A, 0);
            labels.DrawBattleSelectedStats(0);
            OriginalHudResource.Draw(source, memory, 0x2C, 0x19A, null);
            OriginalHudResource.Draw(source, memory, 0x20 + memory.ReadByte(0xB1B), 0x19C, null);
            memory.WriteByte(0xD00, 0xC1); memory.WriteByte(0xD01, fighter.Id);
            memory.WriteWord(0xD02, 32 | 120 << 8); memory.WriteByte(0xD75, 0xC0);
            memory.WriteWord(0xD7A, 0x1000);
            var video = new OriginalVideoMemory(new byte[65536], new byte[512], new byte[544]);
            var ui = new OriginalUiPortraits(source, memory);
            ui.RefreshRequested(); Upload(video, memory); ui.AppendObjects();
            video = Bind(video, memory, 0x5800);
            var original = OriginalTiledBackgroundRenderer.Render(video,
                [new(0,0), new(0,0), new(0x2C,2)], 20, 0, false,
                mode1: true, bg3Priority: true, renderHeight: 239);
            var native = PcBattleUiRenderer.Render(game,
                new(PcBattleUiMode.Cards, 0, player, 0, 0, 0, []));
            Compare("selected-" + player, native, original,
                (x, y) => x is >= 80 and < 240 && y is >= 15 and < 80);
        }
        foreach (var enemyAttacks in new[] { false, true })
        foreach (var scouter in new[] { false, true })
        {
            var game = Component();
            // Declared visual component preparation keeps both sides alive
            // so each attack-side HUD ordering must actually be exercised.
            foreach (var fighter in game.State.Party.Concat(game.State.Battle!.Enemies))
                fighter.Hp = fighter.MaxHp = 60000;
            game.CommitRound([new(0,0,0,0), new(1,1,0,0)]);
            var battle = game.State.Battle!;
            var eventIndex = battle.Events.FindIndex(ev => ev.EnemyActor == enemyAttacks &&
                ev.Target >= 0 && ev.Target < (enemyAttacks ? game.State.Party.Count : battle.Enemies.Count));
            if (eventIndex < 0) throw new InvalidDataException("The declared component must retain both attack sides.");
            while (battle.EventCursor < eventIndex) game.AdvanceEvent();
            game.State.Scouter = scouter ? new() { Item = 16, Counter = 128 } : null;
            var ev = battle.Events[eventIndex];
            var pi = ev.EnemyActor ? ev.Target : ev.Actor;
            var ei = ev.EnemyActor ? ev.Actor : ev.Target;
            var hud = game.BattleHud;
            var left = hud.Party[pi]; var right = hud.Enemies[ei];
            var memory = Memory();
            var video = new OriginalVideoMemory(new byte[65536], new byte[512], new byte[544]);
            new OriginalBattleScreenResources(source, memory, video).Initialize();
            WriteHud(0x1400, left, game.State.Party[pi]);
            WriteHud(0x1440, right, battle.Enemies[ei]);
            memory.WriteByte(0x1420, left.Id); memory.WriteByte(0x1460, right.Id);
            memory.WriteByte(0x1AE, scouter ? 128 : 0);
            memory.WriteByte(0x14C2, enemyAttacks ? 1 : 0);
            memory.WriteWord(0x14C5, 0);
            var portraits = new OriginalBattlePortrait(source, memory);
            portraits.RefreshLeft(); Upload(video, memory);
            portraits.RefreshRight(); Upload(video, memory);
            new OriginalBattleSelectionHud(source, memory).Draw();
            memory.WriteByte(0xB6, 2);
            new OriginalBattleHud(source, memory).ExecuteTick();
            memory.WriteWord(0x55, 0);
            new OriginalUiPortraits(source, memory).AppendObjects();
            video = Bind(video, memory, 0x7800);
            var original = OriginalTiledBackgroundRenderer.Render(video,
                [new(0x3C,2,0,8),new(0,0),new(0,0),new(0,0)],
                17, 1, false, renderHeight:239);
            var native = PcBattleUiRenderer.Render(game, new(PcBattleUiMode.Playback,0,pi,0,0,ei,[]));
            Compare("combat-" + (enemyAttacks ? "enemy" : "player") + (scouter ? "-numeric" : "-gauge"),
                native, original, (_, y) => y < 40 || y >= 167);

            void WriteHud(int at, PcBattleHudFighter row, PcFighter live)
            {
                Write(memory, at, row.Id, live.Level, row.Hp, row.MaxHp, row.Ki, row.MaxKi, row.Bp,
                    row.Favorite ?? live.ToRecord(content.Data).FavoriteCardStyle);
                memory.WriteByte(at+0x14, row.CardAttack ?? live.Attack);
                memory.WriteByte(at+0x15, row.CardDefense ?? live.Defense);
                memory.WriteByte(at+0x16, row.CardStyle ?? live.Style);
            }
        }
        return new { Passed = true, CompletePanelComparisons = comparisons,
            SourcePixelsCompared = pixelsCompared, IncludesBitmapGlyphAndObjPriority = true,
            IncludesSourceCardOverlapOrder = true, CombatHitPointsPrepared = 60000,
            Scope = "Generated NewGame battle component with source tile/OAM composition; no new ROM film or campaign claim." };

        PcSession Component()
        {
            var game = PcSession.New(content, skipOpening:true);
            game.State.TestAssisted = true;
            game.BeginBattle(0);
            return game;
        }
        EffectVmMemory Memory()
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x61,1); memory.WriteByte(0xD86,128);
            for (var at=0;at<512;at+=4) memory.WriteByte(0x401+at,240);
            for (var at=0;at<64;at++) memory.WriteByte(0x200+at,source.ReadByte(0x08DD44+at));
            return memory;
        }
        void Upload(OriginalVideoMemory video, EffectVmMemory memory)
        {
            foreach(var queue in new[]{0x800,0x808})
            {
                video.SetVramAddress((ushort)memory.ReadWord(queue+1),0x80);
                var start=memory.ReadWord(queue+3);
                for(var index=0;index<memory.ReadWord(queue+6);index++)
                    video.WriteVramPort((index&1)!=0,(byte)memory.ReadByte(start+index));
            }
        }
        OriginalVideoMemory Bind(OriginalVideoMemory video, EffectVmMemory memory, int map)
        {
            var vram=video.Vram.ToArray();
            font.CopyTo(vram,0x4000);
            memory.Bytes.Span.Slice(0x3000,2048).CopyTo(vram.AsSpan(map));
            return new(vram,memory.Bytes.Span.Slice(0x200,512),memory.Bytes.Span.Slice(0x400,544));
        }
        void Compare(string name, byte[] native, byte[] original, Func<int,int,bool> include)
        {
            File.WriteAllBytes(Path.Combine(outputDirectory,"composition-"+name+"-native.rgba"),native);
            File.WriteAllBytes(Path.Combine(outputDirectory,"composition-"+name+"-source.rgba"),original);
            for(var y=0;y<239;y++)
            for(var x=0;x<256;x++)
            {
                if(!include(x,y))continue;
                var at=(y*256+x)*4;
                // Transparent source corners retain the shared arena/planning
                // backdrop; every source-owned opaque pixel is exact.
                if(original[at+3]==0)continue;
                pixelsCompared++;
                if(!native.AsSpan(at,4).SequenceEqual(original.AsSpan(at,4)))
                    throw new InvalidDataException($"Whole original{ name } composition differs at{x},{y}:native{Convert.ToHexString(native.AsSpan(at,4))}/source{Convert.ToHexString(original.AsSpan(at,4))}.");
            }
            comparisons.Add(new { Name=name,SourceEqual=true,NativeSha256=Convert.ToHexString(SHA256.HashData(native)),
                SourceSha256=Convert.ToHexString(SHA256.HashData(original)) });
        }
    }

    private static void Write(EffectVmMemory memory,int at,int id,int level,int hp,int maxHp,int ki,int maxKi,long bp,int favorite)
    {
        memory.WriteByte(at,0xC0);memory.WriteByte(at+1,id);memory.WriteByte(at+2,level);
        memory.WriteWord(at+3,hp);memory.WriteWord(at+5,ki);memory.WriteWord(at+7,(int)bp);
        memory.WriteByte(at+9,(int)(bp>>16));memory.WriteWord(at+10,maxHp);memory.WriteWord(at+12,maxKi);
        memory.WriteByte(at+0x1B,favorite);
    }
}
