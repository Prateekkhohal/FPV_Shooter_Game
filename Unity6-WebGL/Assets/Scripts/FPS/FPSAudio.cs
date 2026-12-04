using UnityEngine;

/// Sound effect ids. Every clip is synthesised at start-up, so the build ships no audio files.
public enum FPSSound { Shot, Hit, Kill, Hurt, Reload, Empty, Pickup, EnemyShot, TankShot, Jump, WaveStart, Death, Blip, Spawn }

/// Procedural SFX plus an 8-second synth bed that loops. The bed starts on the first player gesture (WebGL autoplay rule).
public class FPSAudio : MonoBehaviour
{
    static FPSAudio I;
    const int SR = 22050;
    const string MuteKey = "fps_mute";
    static readonly float[] Bass = { 55f, 55f, 65.4f, 55f, 73.4f, 55f, 49f, 55f, 55f, 55f, 65.4f, 82.4f, 73.4f, 65.4f, 55f, 49f };

    AudioSource sfx, music;
    AudioClip[] clips;

    public static bool Muted { get; private set; }

    public static FPSAudio Create() => new GameObject("FPSAudio").AddComponent<FPSAudio>();

    void Awake()
    {
        I = this;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false; sfx.spatialBlend = 0f;
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false; music.loop = true; music.spatialBlend = 0f; music.volume = .28f;

        clips = new AudioClip[14];
        Add(FPSSound.Shot, "shot", .25f, SynShot);
        Add(FPSSound.Hit, "hit", .08f, SynHit);
        Add(FPSSound.Kill, "kill", .35f, SynKill);
        Add(FPSSound.Hurt, "hurt", .3f, SynHurt);
        Add(FPSSound.Reload, "reload", .4f, SynReload);
        Add(FPSSound.Empty, "empty", .06f, SynEmpty);
        Add(FPSSound.Pickup, "pickup", .4f, SynPickup);
        Add(FPSSound.EnemyShot, "enemyshot", .2f, SynEnemyShot);
        Add(FPSSound.TankShot, "tankshot", .7f, SynTankShot);
        Add(FPSSound.Jump, "jump", .15f, SynJump);
        Add(FPSSound.WaveStart, "wavestart", .6f, SynWaveStart);
        Add(FPSSound.Death, "death", 1.4f, SynDeath);
        Add(FPSSound.Blip, "blip", .08f, SynBlip);
        Add(FPSSound.Spawn, "spawn", .25f, SynSpawn);
        music.clip = Make("bed", 8f, Bed);

        Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
        AudioListener.volume = Muted ? 0f : 1f;
    }

    void Add(FPSSound s, string name, float dur, System.Func<float, float> gen) => clips[(int)s] = Make(name, dur, gen);

    /// Plays a one-shot. Pitch jitter keeps repeated sounds from sounding identical.
    public static void Play(FPSSound s, float vol = 1f, float jitter = .04f)
    {
        if (!I || I.clips == null) return;
        I.sfx.pitch = 1f + Random.Range(-jitter, jitter);
        I.sfx.PlayOneShot(I.clips[(int)s], vol);
    }

    public static void StartMusic()
    {
        if (I && !I.music.isPlaying) I.music.Play();
    }

    public static void ToggleMute()
    {
        Muted = !Muted;
        AudioListener.volume = Muted ? 0f : 1f;
        PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
        PlayerPrefs.Save();
    }

    // ---------- synthesis helpers ----------
    static AudioClip Make(string name, float dur, System.Func<float, float> gen)
    {
        int n = Mathf.RoundToInt(dur * SR);
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(gen(i / (float)SR) * .9f, -1f, 1f);
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    static float Sin(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
    static float Noise() => Random.value * 2f - 1f;
    static float Note(float t, float f, float start, float decay)
    {
        float x = t - start;
        return x < 0f ? 0f : Sin(f, x) * Mathf.Exp(-x * decay) * .3f;
    }
    static float Click(float x) => x < 0f ? 0f : Noise() * Mathf.Exp(-x * 250f) * .5f + Sin(1800f, x) * Mathf.Exp(-x * 120f) * .2f;

    // ---------- sound effects ----------
    static float SynShot(float t) => (Sin(60f, t) * .8f * Mathf.Exp(-t * 22f) + Noise() * Mathf.Exp(-t * 70f) * .9f) * .8f;
    static float SynHit(float t) => Sin(1400f, t) * Mathf.Exp(-t * 60f) * .35f;
    static float SynKill(float t) => Mathf.Sin(2f * Mathf.PI * (180f + 380f * Mathf.Exp(-t * 7f)) * t) * Mathf.Exp(-t * 6f) * .5f + Noise() * Mathf.Exp(-t * 30f) * .2f;
    static float SynHurt(float t) => (Sin(95f, t) + .5f * Sin(190f, t)) * Mathf.Exp(-t * 9f) * .45f + Noise() * Mathf.Exp(-t * 20f) * .15f;
    static float SynReload(float t) => Click(t) + Click(t - .22f);
    static float SynEmpty(float t) => Sin(3000f, t) * Mathf.Exp(-t * 120f) * .25f;
    static float SynPickup(float t) => Note(t, 523f, 0f, 9f) + Note(t, 784f, .07f, 9f) + Note(t, 1046f, .14f, 9f);
    static float SynEnemyShot(float t) => Mathf.Sin(2f * Mathf.PI * (350f + 550f * Mathf.Exp(-t * 12f)) * t) * Mathf.Exp(-t * 10f) * .3f;
    static float SynTankShot(float t) => Sin(55f, t) * .9f * Mathf.Exp(-t * 5f) + Noise() * Mathf.Exp(-t * 12f) * .45f;
    static float SynJump(float t) => Mathf.Sin(2f * Mathf.PI * (260f + 300f * t) * t) * Mathf.Exp(-t * 14f) * .25f;
    static float SynWaveStart(float t) => Note(t, 392f, 0f, 6f) + Note(t, 523f, .14f, 6f) + Note(t, 659f, .28f, 6f);
    static float SynDeath(float t) => Mathf.Sin(2f * Mathf.PI * (40f + 160f * Mathf.Exp(-t * 2.5f)) * t) * .6f * Mathf.Exp(-t * 2f) + Noise() * Mathf.Exp(-t * 2.2f) * .25f;
    static float SynBlip(float t) => Sin(880f, t) * Mathf.Exp(-t * 40f) * .3f;
    static float SynSpawn(float t) => t >= .25f ? 0f : Mathf.Sin(2f * Mathf.PI * (200f * t + 2400f * t * t)) * .25f * (1f - t / .25f);

    /// 8 s loop at 120 BPM: plucked triangle bass following a minor riff, four-on-the-floor kick, offbeat hats, slow pad.
    static float Bed(float t)
    {
        const float beat = .5f;
        int idx = Mathf.FloorToInt(t / beat);
        int b = idx % 16;
        float x = t - idx * beat;

        float ph = Bass[b] * x; ph -= Mathf.Floor(ph);
        float tri = 4f * Mathf.Abs(ph - .5f) - 1f;
        float bass = tri * Mathf.Min(1f, x * 200f) * Mathf.Exp(-x * 4f) * .35f;

        float kick = Mathf.Sin(2f * Mathf.PI * (45f + 90f * Mathf.Exp(-x * 35f)) * x) * Mathf.Exp(-x * 14f) * .6f;

        float hx = x - .25f;
        float hat = hx < 0f ? 0f : Noise() * Mathf.Exp(-hx * 90f) * .12f;

        float pad = (Sin(110f, t) + .6f * Sin(165f, t)) * (.035f + .015f * Sin(.125f, t));
        return bass + kick + hat + pad;
    }
}
