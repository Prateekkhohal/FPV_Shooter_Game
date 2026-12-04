using UnityEngine;

/// The game's palette. Dark steel and cold light for the world; one hot accent (orange) means "threat".
public static class FPSPal
{
    public static readonly Color Void = G.Hex("0a0d13");
    public static readonly Color Horizon = G.Hex("202c42");   // fog and sky horizon: deep blue-grey
    public static readonly Color Zenith = G.Hex("05070b");    // sky top, near black
    public static readonly Color Floor = G.Hex("161c26");
    public static readonly Color Grid = G.Hex("232c3a");
    public static readonly Color Steel = G.Hex("2b3445");
    public static readonly Color SteelLight = G.Hex("4a5569");
    public static readonly Color Crate = G.Hex("3a4456");
    public static readonly Color Gun = G.Hex("6a7689");       // blaster body: brushed steel, orange accent on top
    public static readonly Color Accent = G.Hex("ff5a1f");
    public static readonly Color Hot = G.Hex("ffd7a8");
    public static readonly Color Ice = G.Hex("e4eefa");
}

/// Pooled, allocation-free effects: debris shards, expanding rings and fading tracers.
/// Every effect reuses a fixed set of objects, so bursts during a big wave never create GameObjects.
public class FPSFx : MonoBehaviour
{
    public enum Tint { Steel, Accent, Hot }

    static FPSFx I;

    class Shard { public Transform t; public Renderer r; public Vector3 v, spin, scale; public float life, max; public bool on; }
    class Halo { public Transform t; public SpriteRenderer sr; public Color c; public float size, life, max; public bool on; }
    class Trail { public LineRenderer lr; public Color c; public float w, life, max; public bool on; }

    Shard[] shards;
    Halo[] rings;
    Trail[] trails;
    int nextShard, nextRing, nextTrail;
    Material[] mats;

    public static Material WhiteMat { get; private set; }

    public static FPSFx Create() => new GameObject("FPSFx").AddComponent<FPSFx>();

    void Awake()
    {
        I = this;
        WhiteMat = G.Mat(new Color(1f, .97f, .93f));
        mats = new[] { G.Mat(FPSPal.SteelLight), G.Mat(FPSPal.Accent), G.Mat(FPSPal.Hot) };

        shards = new Shard[96];
        for (int i = 0; i < shards.Length; i++)
        {
            var go = G.Prim(PrimitiveType.Cube, Vector3.zero, Vector3.one, FPSPal.SteelLight, transform, false);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            shards[i] = new Shard { t = go.transform, r = r };
        }

        rings = new Halo[8];
        for (int i = 0; i < rings.Length; i++)
        {
            var sr = G.SpriteObj("Ring", G.Circle(), Vector2.zero, Vector2.one, FPSPal.Accent, transform, 5);
            sr.gameObject.SetActive(false);
            rings[i] = new Halo { t = sr.transform, sr = sr };
        }

        trails = new Trail[18];
        for (int i = 0; i < trails.Length; i++)
        {
            var lr = G.Line(transform, Color.white, .02f, 2);
            lr.enabled = false;
            trails[i] = new Trail { lr = lr };
        }
    }

    // ---------- public API (static, safe to call before the object exists) ----------
    public static void Burst(Vector3 p, Tint tint, int n, float speed, float size, float life)
    {
        if (I) I.DoBurst(p, tint, n, speed, size, life);
    }

    public static void Ring(Vector3 p, Color c, float size, float life)
    {
        if (I) I.DoRing(p, c, size, life);
    }

    public static void Tracer(Vector3 a, Vector3 b, Color c, float width, float life)
    {
        if (I) I.DoTracer(a, b, c, width, life);
    }

    void DoBurst(Vector3 p, Tint tint, int n, float speed, float size, float life)
    {
        for (int i = 0; i < n; i++)
        {
            var s = shards[nextShard];
            nextShard = (nextShard + 1) % shards.Length;
            s.on = true;
            s.t.gameObject.SetActive(true);
            s.r.sharedMaterial = mats[(int)tint];
            s.t.position = p + Random.insideUnitSphere * .08f;
            s.t.rotation = Random.rotation;
            s.scale = Vector3.one * (size * Random.Range(.6f, 1.3f));
            s.t.localScale = s.scale;
            Vector3 d = Random.onUnitSphere;
            s.v = d * (speed * Random.Range(.4f, 1f));
            s.v.y = Mathf.Abs(d.y) * speed * .8f + speed * .25f;
            s.spin = Random.insideUnitSphere * 720f;
            s.max = s.life = life * Random.Range(.7f, 1.2f);
        }
    }

    void DoRing(Vector3 p, Color c, float size, float life)
    {
        var r = rings[nextRing];
        nextRing = (nextRing + 1) % rings.Length;
        r.on = true; r.c = c; r.size = size; r.max = r.life = life;
        r.t.position = p;
        r.sr.gameObject.SetActive(true);
    }

    void DoTracer(Vector3 a, Vector3 b, Color c, float width, float life)
    {
        var tr = trails[nextTrail];
        nextTrail = (nextTrail + 1) % trails.Length;
        tr.on = true; tr.c = c; tr.w = width; tr.max = tr.life = life;
        tr.lr.enabled = true;
        tr.lr.SetPosition(0, a);
        tr.lr.SetPosition(1, b);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        for (int i = 0; i < shards.Length; i++)
        {
            var s = shards[i];
            if (!s.on) continue;
            s.life -= dt;
            if (s.life <= 0f) { s.on = false; s.t.gameObject.SetActive(false); continue; }
            s.v.y -= 16f * dt;
            var p = s.t.position + s.v * dt;
            if (p.y < .03f) { p.y = .03f; s.v.y = -s.v.y * .35f; s.v.x *= .6f; s.v.z *= .6f; }
            s.t.position = p;
            s.t.Rotate(s.spin * dt, Space.World);
            s.t.localScale = s.scale * (.3f + .7f * Mathf.Clamp01(s.life / s.max));
        }

        Vector3 eye = FPSGame.I ? FPSGame.I.Eye : Vector3.up * 1.6f;
        for (int i = 0; i < rings.Length; i++)
        {
            var r = rings[i];
            if (!r.on) continue;
            r.life -= dt;
            if (r.life <= 0f) { r.on = false; r.sr.gameObject.SetActive(false); continue; }
            float k = 1f - r.life / r.max;
            float grow = 1f - (1f - k) * (1f - k);
            r.t.localScale = Vector3.one * Mathf.Lerp(.3f, r.size, grow);
            r.sr.color = new Color(r.c.r, r.c.g, r.c.b, r.c.a * (1f - k) * .9f);
            Vector3 toEye = r.t.position - eye;
            if (toEye.sqrMagnitude > .0001f) r.t.rotation = Quaternion.LookRotation(toEye);
        }

        for (int i = 0; i < trails.Length; i++)
        {
            var tr = trails[i];
            if (!tr.on) continue;
            tr.life -= dt;
            if (tr.life <= 0f) { tr.on = false; tr.lr.enabled = false; continue; }
            float a = tr.life / tr.max;
            var col = new Color(tr.c.r, tr.c.g, tr.c.b, a);
            tr.lr.startColor = tr.lr.endColor = col;
            tr.lr.startWidth = tr.lr.endWidth = tr.w * (.4f + .6f * a);
        }
    }
}
