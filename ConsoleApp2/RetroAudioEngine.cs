using System.IO;
using System.Media;
using System.Windows.Media;

namespace ConsoleApp2;

public enum BgmTrack
{
    None,
    Title,
    RomanceDay,
    IntimateNight,
    PoliceRaid
}

/// <summary>
/// Moteur audio 8-bit / 16-bit synthétisé intégralement en mémoire (zéro fichier externe requis).
/// </summary>
public static class RetroAudioEngine
{
    private const int SampleRate = 22050;

    private static bool _isMuted = false;
    private static BgmTrack _currentTrack = BgmTrack.None;
    private static MediaPlayer? _bgmPlayer;
    private static readonly Dictionary<BgmTrack, string> _tempBgmFiles = new();

    private static readonly byte[] _sfxBlipJules;
    private static readonly byte[] _sfxBlipNarrator;
    private static readonly byte[] _sfxClick;
    private static readonly byte[] _sfxLoveUp;
    private static readonly byte[] _sfxLoveDown;
    private static readonly byte[] _sfxRaidBoom;
    private static readonly byte[] _sfxSirenShort;
    private static readonly byte[] _sfxFanfare;

    private static DateTime _lastBlipTime = DateTime.MinValue;

    public static bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            if (_bgmPlayer != null)
            {
                _bgmPlayer.IsMuted = _isMuted;
            }
        }
    }

    static RetroAudioEngine()
    {
        _sfxBlipJules = BuildToneSequence([(270.0, 0.028, WaveShape.Square, 0.16), (310.0, 0.018, WaveShape.Square, 0.12)]);
        _sfxBlipNarrator = BuildToneSequence([(520.0, 0.022, WaveShape.Triangle, 0.14)]);
        _sfxClick = BuildToneSequence([
            (659.25, 0.045, WaveShape.Square, 0.22),
            (987.77, 0.075, WaveShape.Square, 0.22)
        ]);
        _sfxLoveUp = BuildToneSequence([
            (523.25, 0.06, WaveShape.Square, 0.24),
            (659.25, 0.06, WaveShape.Square, 0.24),
            (783.99, 0.06, WaveShape.Square, 0.24),
            (1046.50, 0.16, WaveShape.Square, 0.26)
        ]);
        _sfxLoveDown = BuildToneSequence([
            (392.00, 0.09, WaveShape.Saw, 0.24),
            (349.23, 0.09, WaveShape.Saw, 0.24),
            (311.13, 0.11, WaveShape.Saw, 0.24),
            (233.08, 0.22, WaveShape.Saw, 0.26)
        ]);
        _sfxRaidBoom = BuildRaidSound();
        _sfxSirenShort = BuildToneSequence([
            (440.0, 0.22, WaveShape.Square, 0.26),
            (587.33, 0.22, WaveShape.Square, 0.26),
            (440.0, 0.22, WaveShape.Square, 0.26),
            (587.33, 0.26, WaveShape.Square, 0.26)
        ]);
        _sfxFanfare = BuildToneSequence([
            (523.25, 0.08, WaveShape.Square, 0.24),
            (659.25, 0.08, WaveShape.Square, 0.24),
            (783.99, 0.08, WaveShape.Square, 0.24),
            (1046.50, 0.12, WaveShape.Square, 0.25),
            (783.99, 0.08, WaveShape.Square, 0.22),
            (1046.50, 0.26, WaveShape.Square, 0.28)
        ]);
    }

    public static void PlayTextBlip(bool isJulesSpeaking)
    {
        if (_isMuted) return;
        var now = DateTime.UtcNow;
        if ((now - _lastBlipTime).TotalMilliseconds < 48) return;
        _lastBlipTime = now;

        PlayWavBytes(isJulesSpeaking ? _sfxBlipJules : _sfxBlipNarrator);
    }

    public static void PlayClick() => PlayWavBytes(_sfxClick);
    public static void PlayLoveUp() => PlayWavBytes(_sfxLoveUp);
    public static void PlayLoveDown() => PlayWavBytes(_sfxLoveDown);
    public static void PlayRaidExplosion() => PlayWavBytes(_sfxRaidBoom);
    public static void PlayPoliceSiren() => PlayWavBytes(_sfxSirenShort);
    public static void PlayFanfare() => PlayWavBytes(_sfxFanfare);

    private static void PlayWavBytes(byte[] wavData)
    {
        if (_isMuted || wavData.Length == 0) return;
        try
        {
            var ms = new MemoryStream(wavData, writable: false);
            var sp = new SoundPlayer(ms);
            sp.Play();
        }
        catch
        {
            // Ignorer silencieusement si aucun périphérique audio n'est disponible
        }
    }

    public static void PlayBgm(BgmTrack track)
    {
        if (_currentTrack == track && _bgmPlayer != null) return;
        _currentTrack = track;

        try
        {
            if (_bgmPlayer == null)
            {
                _bgmPlayer = new MediaPlayer();
                _bgmPlayer.MediaEnded += (_, _) =>
                {
                    if (_bgmPlayer != null && _currentTrack != BgmTrack.None)
                    {
                        _bgmPlayer.Position = TimeSpan.Zero;
                        _bgmPlayer.Play();
                    }
                };
            }

            _bgmPlayer.Stop();

            if (track == BgmTrack.None) return;

            if (!_tempBgmFiles.TryGetValue(track, out string? path) || !File.Exists(path))
            {
                string tempDir = Path.Combine(Path.GetTempPath(), "HowToDateJules_Audio");
                Directory.CreateDirectory(tempDir);
                path = Path.Combine(tempDir, $"bgm_{track}_v1.wav");
                byte[] bytes = GenerateBgmLoop(track);
                File.WriteAllBytes(path, bytes);
                _tempBgmFiles[track] = path;
            }

            _bgmPlayer.Open(new Uri(path, UriKind.Absolute));
            _bgmPlayer.Volume = track == BgmTrack.PoliceRaid ? 0.24 : 0.18;
            _bgmPlayer.IsMuted = _isMuted;
            _bgmPlayer.Play();
        }
        catch
        {
            // Ignorer si Windows Media Player n'est pas disponible
        }
    }

    public static void StopAll()
    {
        try
        {
            _currentTrack = BgmTrack.None;
            _bgmPlayer?.Stop();
            _bgmPlayer?.Close();
        }
        catch
        {
            // Ignore
        }
    }

    private enum WaveShape
    {
        Square,
        Triangle,
        Sine,
        Saw
    }

    private static double SampleWave(double phase, WaveShape shape)
    {
        double p = phase - Math.Floor(phase);
        return shape switch
        {
            WaveShape.Square => p < 0.5 ? 1.0 : -1.0,
            WaveShape.Triangle => p < 0.5 ? (4.0 * p - 1.0) : (3.0 - 4.0 * p),
            WaveShape.Saw => 2.0 * p - 1.0,
            _ => Math.Sin(2.0 * Math.PI * p)
        };
    }

    private static byte[] BuildToneSequence((double freq, double durSec, WaveShape shape, double amp)[] notes)
    {
        int totalSamples = notes.Sum(n => Math.Max(1, (int)(n.durSec * SampleRate)));
        short[] pcm = new short[totalSamples];

        int offset = 0;
        double phase = 0;

        foreach (var (freq, durSec, shape, amp) in notes)
        {
            int count = Math.Max(1, (int)(durSec * SampleRate));
            for (int i = 0; i < count; i++)
            {
                double env = 1.0;
                int attack = Math.Min(80, count / 4);
                int release = Math.Min(350, count / 2);
                if (i < attack) env = (double)i / attack;
                else if (i > count - release) env = (double)(count - i) / release;

                double val = freq > 1.0 ? SampleWave(phase, shape) * amp * env : 0.0;
                phase += freq / SampleRate;
                pcm[offset + i] = (short)Math.Clamp(val * short.MaxValue, short.MinValue, short.MaxValue);
            }
            offset += count;
        }

        return EncodeWav(pcm);
    }

    private static byte[] BuildRaidSound()
    {
        // "CLAC" métallique + "BOOM" de porte + sirène Pin-Pon !
        int totalSamples = (int)(0.85 * SampleRate);
        short[] pcm = new short[totalSamples];
        var rng = new Random(42);
        double phase = 0;

        for (int i = 0; i < totalSamples; i++)
        {
            double t = (double)i / SampleRate;
            double sample = 0;

            if (t < 0.08)
            {
                // CLAC menottes métallique
                double env = Math.Exp(-t * 45.0);
                sample = (rng.NextDouble() * 2.0 - 1.0) * 0.45 * env + Math.Sin(2 * Math.PI * 1450 * t) * 0.35 * env;
            }
            else if (t >= 0.14 && t < 0.48)
            {
                // BOOM bélier
                double dt = t - 0.14;
                double env = Math.Exp(-dt * 9.5);
                double boomFreq = 110.0 * Math.Exp(-dt * 4.5) + 38.0;
                phase += boomFreq / SampleRate;
                sample = (rng.NextDouble() * 2.0 - 1.0) * 0.40 * env + SampleWave(phase, WaveShape.Square) * 0.45 * env;
            }
            else if (t >= 0.48)
            {
                // Pin-Pon rapide
                double dt = t - 0.48;
                double freq = dt < 0.18 ? 435.0 : 580.0;
                phase += freq / SampleRate;
                sample = SampleWave(phase, WaveShape.Square) * 0.26;
            }

            pcm[i] = (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
        }

        return EncodeWav(pcm);
    }

    private static byte[] GenerateBgmLoop(BgmTrack track)
    {
        // Génère une boucle musicale 16-bit de ~8 à 10 secondes parfaitement bouclable
        return track switch
        {
            BgmTrack.Title => RenderChiptuneLoop(
                stepSec: 0.22,
                melody: [
                    523.25, 659.25, 783.99, 1046.50, 987.77, 783.99, 659.25, 783.99,
                    698.46, 880.00, 1046.50, 880.00, 783.99, 659.25, 587.33, 659.25,
                    523.25, 659.25, 783.99, 1046.50, 1174.66, 1046.50, 987.77, 783.99,
                    698.46, 659.25, 587.33, 523.25, 587.33, 659.25, 523.25, 0.0
                ],
                bass: [
                    130.81, 196.00, 261.63, 196.00, 123.47, 196.00, 246.94, 196.00,
                    174.61, 220.00, 261.63, 220.00, 146.83, 196.00, 246.94, 196.00,
                    130.81, 196.00, 261.63, 196.00, 164.81, 246.94, 329.63, 246.94,
                    174.61, 220.00, 196.00, 246.94, 130.81, 196.00, 130.81, 130.81
                ],
                leadShape: WaveShape.Triangle,
                bassShape: WaveShape.Square),

            BgmTrack.RomanceDay => RenderChiptuneLoop(
                stepSec: 0.20,
                melody: [
                    659.25, 783.99, 880.00, 783.99, 659.25, 523.25, 587.33, 659.25,
                    698.46, 783.99, 880.00, 1046.50, 987.77, 880.00, 783.99, 0.0,
                    659.25, 783.99, 880.00, 1046.50, 987.77, 783.99, 659.25, 523.25,
                    587.33, 659.25, 698.46, 783.99, 659.25, 587.33, 523.25, 0.0
                ],
                bass: [
                    174.61, 261.63, 349.23, 261.63, 196.00, 293.66, 392.00, 293.66,
                    164.81, 246.94, 329.63, 246.94, 220.00, 329.63, 440.00, 329.63,
                    146.83, 220.00, 293.66, 220.00, 196.00, 293.66, 392.00, 293.66,
                    130.81, 196.00, 261.63, 196.00, 130.81, 196.00, 261.63, 130.81
                ],
                leadShape: WaveShape.Square,
                bassShape: WaveShape.Triangle),

            BgmTrack.IntimateNight => RenderChiptuneLoop(
                stepSec: 0.30,
                melody: [
                    440.00, 523.25, 659.25, 698.46, 659.25, 523.25, 493.88, 0.0,
                    392.00, 493.88, 587.33, 659.25, 587.33, 493.88, 440.00, 0.0,
                    349.23, 440.00, 523.25, 659.25, 587.33, 523.25, 493.88, 440.00,
                    329.63, 415.30, 493.88, 659.25, 523.25, 493.88, 440.00, 0.0
                ],
                bass: [
                    110.00, 164.81, 220.00, 164.81, 110.00, 164.81, 220.00, 164.81,
                    98.00, 146.83, 196.00, 146.83, 98.00, 146.83, 196.00, 146.83,
                    87.31, 130.81, 174.61, 130.81, 98.00, 146.83, 196.00, 146.83,
                    82.41, 123.47, 164.81, 123.47, 110.00, 164.81, 110.00, 110.00
                ],
                leadShape: WaveShape.Sine,
                bassShape: WaveShape.Triangle),

            BgmTrack.PoliceRaid => RenderChiptuneLoop(
                stepSec: 0.16,
                melody: [
                    440.00, 440.00, 587.33, 587.33, 440.00, 440.00, 587.33, 587.33,
                    440.00, 440.00, 587.33, 587.33, 659.25, 587.33, 523.25, 493.88,
                    440.00, 440.00, 587.33, 587.33, 440.00, 440.00, 587.33, 587.33,
                    698.46, 659.25, 587.33, 523.25, 493.88, 440.00, 415.30, 440.00
                ],
                bass: [
                    110.00, 220.00, 110.00, 220.00, 110.00, 220.00, 110.00, 220.00,
                    130.81, 261.63, 130.81, 261.63, 146.83, 293.66, 123.47, 246.94,
                    110.00, 220.00, 110.00, 220.00, 110.00, 220.00, 110.00, 220.00,
                    174.61, 164.81, 146.83, 130.81, 123.47, 110.00, 103.83, 110.00
                ],
                leadShape: WaveShape.Square,
                bassShape: WaveShape.Saw),

            _ => []
        };
    }

    private static byte[] RenderChiptuneLoop(double stepSec, double[] melody, double[] bass, WaveShape leadShape, WaveShape bassShape)
    {
        int steps = Math.Min(melody.Length, bass.Length);
        int samplesPerStep = Math.Max(1, (int)(stepSec * SampleRate));
        short[] pcm = new short[steps * samplesPerStep];

        double leadPhase = 0;
        double bassPhase = 0;

        for (int s = 0; s < steps; s++)
        {
            double mFreq = melody[s];
            double bFreq = bass[s];
            int baseIdx = s * samplesPerStep;

            for (int i = 0; i < samplesPerStep; i++)
            {
                double tNorm = (double)i / samplesPerStep;
                double leadEnv = tNorm < 0.05 ? tNorm / 0.05 : Math.Max(0.15, 1.0 - tNorm * 0.72);
                double bassEnv = tNorm < 0.04 ? tNorm / 0.04 : Math.Max(0.25, 1.0 - tNorm * 0.55);

                double leadVal = 0;
                if (mFreq > 1.0)
                {
                    leadVal = SampleWave(leadPhase, leadShape) * 0.22 * leadEnv;
                    leadPhase += mFreq / SampleRate;
                }

                double bassVal = 0;
                if (bFreq > 1.0)
                {
                    bassVal = SampleWave(bassPhase, bassShape) * 0.18 * bassEnv;
                    bassPhase += bFreq / SampleRate;
                }

                double mix = leadVal + bassVal;
                pcm[baseIdx + i] = (short)Math.Clamp(mix * short.MaxValue, short.MinValue, short.MaxValue);
            }
        }

        return EncodeWav(pcm);
    }

    private static byte[] EncodeWav(short[] pcm)
    {
        int byteCount = pcm.Length * 2;
        using var ms = new MemoryStream(44 + byteCount);
        using var bw = new BinaryWriter(ms);

        bw.Write("RIFF"u8);
        bw.Write(36 + byteCount);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(SampleRate);
        bw.Write(SampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(byteCount);

        foreach (short s in pcm)
        {
            bw.Write(s);
        }

        return ms.ToArray();
    }
}
