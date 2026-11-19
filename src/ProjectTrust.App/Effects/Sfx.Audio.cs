using System.Diagnostics;
using Plugin.Maui.Audio;
using ProjectTrust.App.Services;

namespace ProjectTrust.App.Effects;

/// <summary>
/// Audio backend for <see cref="Sfx"/> (Plugin.Maui.Audio). WAV bytes are loaded once from
/// Resources/Raw/sfx, players are cached in small per-kind pools that grow on demand, and every
/// call is fire-and-forget on the thread pool. Nothing here ever throws to the caller.
/// </summary>
public static partial class Sfx
{
    /// <summary>Per-cue config: files (round-robin), default volume, max simultaneous voices, min gap.</summary>
    sealed record Cue(string[] Files, double Volume, int MaxVoices, int MinGapMs = 0);

    static readonly Dictionary<SfxKind, Cue> Cues = new()
    {
        // Files come from tools/import_sfx.py (CC0 recordings; see Resources/Raw/sfx/CREDITS.txt).
        // Several files = variants played in rotation so repeated sounds don't feel mechanical.
        [SfxKind.Tap] = new(["tap1", "tap2"], 0.45, 2, 25),
        [SfxKind.Stamp] = new(["stamp1", "stamp2"], 0.85, 2),
        [SfxKind.Type] = new(["type1", "type2", "type3"], 0.35, 3, 45),
        [SfxKind.Bell] = new(["bell"], 0.5, 1),
        [SfxKind.Paper] = new(["paper1", "paper2"], 0.55, 2, 40),
        [SfxKind.Tick] = new(["tick"], 0.55, 3, 30),
        [SfxKind.Alarm] = new(["alarm"], 0.5, 1),
        [SfxKind.Boom] = new(["boom"], 1.0, 1),
        [SfxKind.Click] = new(["click"], 0.8, 2),
        [SfxKind.Bang] = new(["bang"], 1.0, 1),
        [SfxKind.Count] = new(["count1", "count2"], 0.4, 3, 60),
        [SfxKind.Good] = new(["good"], 0.6, 1),
        [SfxKind.Bad] = new(["bad"], 0.6, 1),
        [SfxKind.Gavel] = new(["gavel"], 0.9, 1),
        [SfxKind.Lamp] = new(["lamp"], 0.75, 1),
        [SfxKind.Toggle] = new(["toggle"], 0.6, 1),
        [SfxKind.Open] = new(["open"], 0.5, 1),
        [SfxKind.Package] = new(["package1", "package2"], 0.7, 2, 40),
        [SfxKind.Polygraph] = new(["polygraph"], 0.6, 1),
    };

    sealed class Voice(IAudioPlayer player, Cue cue)
    {
        public readonly IAudioPlayer Player = player;
        public readonly Cue Cue = cue;
    }

    sealed class Pool
    {
        public readonly object Gate = new();
        public readonly List<Voice> Voices = [];
        public int Next;      // round-robin cursor (also picks the file variant for new voices)
        public long LastTick; // Stopwatch timestamp of the last accepted play
    }

    static volatile IReadOnlyDictionary<string, byte[]> Bytes = new Dictionary<string, byte[]>();
    static readonly Dictionary<SfxKind, Pool> Pools = Cues.Keys.ToDictionary(k => k, _ => new Pool());
    static readonly SemaphoreSlim LoadGate = new(1, 1);
    static Task? _warmUp;

    /// <summary>
    /// Loads all sound files and creates one player per cue in the background.
    /// Safe to call many times; never throws. Play works before this completes (it just skips).
    /// </summary>
    public static Task WarmUpAsync()
    {
        try
        {
            return _warmUp ??= Task.Run(async () =>
            {
                try
                {
                    await LoadBytesAsync().ConfigureAwait(false);
                    foreach (var (kind, pool) in Pools)
                        lock (pool.Gate)
                            if (pool.Voices.Count == 0) TryAddVoice(kind, pool);
                    Log($"ready: {Bytes.Count} files, {Pools.Values.Sum(p => p.Voices.Count)} players");
                }
                catch (Exception ex) { Log("warm-up failed: " + ex.Message); }
            });
        }
        catch { return Task.CompletedTask; }
    }

    static partial void PlayCore(SfxKind kind)
    {
        try
        {
            if (!Prefs.SoundOn) return;
            if (!Cues.TryGetValue(kind, out var cue) || !Pools.TryGetValue(kind, out var pool)) return;

            // Throttle on the caller's thread so bursts (typewriter, counters) are cheap to drop.
            var now = Stopwatch.GetTimestamp();
            lock (pool.Gate)
            {
                if (cue.MinGapMs > 0 && pool.LastTick != 0 &&
                    Stopwatch.GetElapsedTime(pool.LastTick, now).TotalMilliseconds < cue.MinGapMs)
                    return;
                pool.LastTick = now;
            }

            if (_warmUp == null) _ = WarmUpAsync();
            ThreadPool.QueueUserWorkItem(static s => PlayNow(((SfxKind, Cue, Pool))s!), (kind, cue, pool));
        }
        catch { }
    }

    static void PlayNow((SfxKind kind, Cue cue, Pool pool) a)
    {
        try
        {
            if (Bytes.Count == 0) return; // still loading (or assets missing): stay silent
            Voice? voice;
            lock (a.pool.Gate)
            {
                voice = PickVoice(a.kind, a.cue, a.pool);
            }
            if (voice == null) return;
            lock (voice) // the same voice may be restarted from two pool threads at once
            {
                var p = voice.Player;
                if (p.IsPlaying) p.Stop();
                p.Volume = voice.Cue.Volume;
                if (p.CanSeek) p.Seek(0);
                p.Play();
            }
        }
        catch (Exception ex) { Log($"play {a.kind} failed: {ex.Message}"); }
    }

    /// <summary>Round-robin over the pool; grows it (up to MaxVoices) when every voice is busy.</summary>
    static Voice? PickVoice(SfxKind kind, Cue cue, Pool pool)
    {
        var n = pool.Voices.Count;
        // Variants (Type): rotate files even when voices are idle, by creating voices up to the file count.
        if (n < Math.Min(cue.MaxVoices, cue.Files.Length) || n == 0)
            return TryAddVoice(kind, pool) ?? (n > 0 ? pool.Voices[pool.Next++ % n] : null);

        for (var i = 0; i < n; i++)
        {
            var v = pool.Voices[(pool.Next + i) % n];
            if (!SafeIsPlaying(v.Player))
            {
                pool.Next = (pool.Next + i + 1) % n;
                return v;
            }
        }
        if (n < cue.MaxVoices && TryAddVoice(kind, pool) is { } added) return added;
        // All busy and at capacity: restart the oldest in rotation.
        var r = pool.Voices[pool.Next % n];
        pool.Next = (pool.Next + 1) % n;
        return r;
    }

    static Voice? TryAddVoice(SfxKind kind, Pool pool)
    {
        try
        {
            var cue = Cues[kind];
            var file = cue.Files[pool.Voices.Count % cue.Files.Length];
            if (!Bytes.TryGetValue(file, out var data)) return null;
            var player = AudioManager.Current.CreatePlayer(new MemoryStream(data, writable: false));
            player.Volume = cue.Volume;
            var v = new Voice(player, cue);
            pool.Voices.Add(v);
            pool.Next = pool.Voices.Count - 1;
            return v;
        }
        catch (Exception ex)
        {
            Log($"create {kind} failed: {ex.Message}");
            return null;
        }
    }

    static async Task LoadBytesAsync()
    {
        await LoadGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Bytes.Count > 0) return;
            var loaded = new Dictionary<string, byte[]>();
            foreach (var file in Cues.Values.SelectMany(c => c.Files).Distinct())
            {
                try
                {
                    await using var s = await FileSystem.OpenAppPackageFileAsync($"sfx/{file}.wav").ConfigureAwait(false);
                    using var ms = new MemoryStream();
                    await s.CopyToAsync(ms).ConfigureAwait(false);
                    loaded[file] = ms.ToArray();
                }
                catch (Exception ex) { Log($"load {file} failed: {ex.Message}"); }
            }
            Bytes = loaded; // publish atomically
        }
        finally { LoadGate.Release(); }
    }

    static bool SafeIsPlaying(IAudioPlayer p)
    {
        try { return p.IsPlaying; } catch { return true; }
    }

    static void Log(string msg)
    {
        try { Demo.DevLog.Write("SFX " + msg); } catch { }
    }
}
