using System.Collections.Generic;
using UnityEngine;

/// FPS Shooter: a wave-based arena shooter. CharacterController movement, a hitscan rifle with spread, magazine and
/// reload, three enemy types (chaser, ranged, tank), breaks between waves, health drops and a best score in PlayerPrefs.
/// Everything is built in code; the HUD and menus use the shared G helpers.
public class FPSGame : MonoBehaviour
{
    public static FPSGame I;
    /// Headless browsers can't grant pointer lock; '?autotest' in the page URL lets automated tests play.
    static bool AutoTest;

    const int Mag = 12;
    const float MaxHp = 100f, ReloadTime = 1.1f, BaseSpread = .35f;
    const string BestKey = "fps_best";

    class Pick { public Transform t; public Vector3 home; public float age; }

    CharacterController cc;
    Transform head, gun, muzzle;
    Light muzzleLight;
    GameObject flash;
    Camera cam;
    Texture2D vignetteTex;
    readonly TouchUI ui = new TouchUI { joystick = true, look = true }
        .Button("fire", "FIRE", .86f, .70f, .12f).Button("jump", "JUMP", .70f, .86f, .07f)
        .Button("reload", "RELOAD", .93f, .42f, .065f).Button("pause", "II", .95f, .06f, .04f)
        .Button("mute", "SND", .84f, .06f, .035f);
    readonly List<FPSEnemy> enemies = new List<FPSEnemy>();
    readonly List<Pick> pickups = new List<Pick>();
    readonly List<FPSKind> spawnQ = new List<FPSKind>();

    Vector3 hvel;
    Vector2 sway;
    float yaw, pitch, vy, hp, fireCd, reloading, recoil, shotSpread, aimSpread, shake;
    float hurtT, hitT, killT, flashT, bobT, playTime, breakT, spawnGap, bannerT, pickupT;
    float menuFade, menuCd, resumeGrace, hitStop;
    int spawnIdx, mag, wave, kills, score, best;
    string bannerText = "";
    bool started, dead, paused, newBest;

    public Vector3 Eye => head.position;
    public int Wave => wave;
    public bool Live => started && !dead && !paused;
    public Collider PlayerCollider => cc;
    /// Enemy speed multiplier: +3% per wave, capped at wave 10.
    public float Diff => 1f + Mathf.Min(wave, 10) * .03f;

    void Start()
    {
        I = this;
        AutoTest = Application.absoluteURL.Contains("autotest");
        FPSAudio.Create();
        FPSFx.Create();
        best = PlayerPrefs.GetInt(BestKey, 0);
        BuildArena();
        BuildPlayer();
        vignetteTex = MakeVignette();
        Restart();
        if (AutoTest) started = true;
    }

    void BuildArena()
    {
        Random.InitState(7);   // same layout on every load
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = FPSPal.Horizon; RenderSettings.fogStartDistance = 18f; RenderSettings.fogEndDistance = 64f;
        Meshes.Sun(new Vector3(55f, 30f, 0f), .9f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.5f, .55f, .68f);
        RenderSettings.ambientEquatorColor = new Color(.3f, .32f, .38f);
        RenderSettings.ambientGroundColor = new Color(.14f, .14f, .17f);
        BuildSky();

        G.Prim(PrimitiveType.Plane, Vector3.zero, Vector3.one * 8f, FPSPal.Floor).name = "Floor";
        for (int i = -5; i <= 5; i++)
        {
            float g = i * 8f;
            G.Prim(PrimitiveType.Cube, new Vector3(g, .03f, 0f), new Vector3(.06f, .02f, 80f), FPSPal.Grid, null, false);
            G.Prim(PrimitiveType.Cube, new Vector3(0f, .03f, g), new Vector3(80f, .02f, .06f), FPSPal.Grid, null, false);
        }

        // Steel walls with a thin accent cap: the arena's only bright lines.
        void Wall(float x, float z, float w, float h, float d)
        {
            G.Prim(PrimitiveType.Cube, new Vector3(x, h / 2f, z), new Vector3(w, h, d), FPSPal.Steel).name = "Cover";
            G.Prim(PrimitiveType.Cube, new Vector3(x, h + .05f, z), new Vector3(w, .1f, d + .02f), FPSPal.Accent, null, false);
        }
        Wall(0f, -40f, 80f, 6f, 1f); Wall(0f, 40f, 80f, 6f, 1f); Wall(-40f, 0f, 1f, 6f, 80f); Wall(40f, 0f, 1f, 6f, 80f);
        Wall(-12f, 0f, 1f, 3f, 14f); Wall(12f, 0f, 1f, 3f, 14f); Wall(0f, 14f, 14f, 3f, 1f); Wall(0f, -14f, 14f, 3f, 1f);

        // Emissive orange light strips on the inner faces of the perimeter walls (glow without a light component).
        var glow = EmissiveMat(FPSPal.Accent, 2.6f);
        void Strip(Vector3 p, Vector3 s) => G.Prim(PrimitiveType.Cube, p, s, FPSPal.Accent, null, false).GetComponent<Renderer>().sharedMaterial = glow;
        Strip(new Vector3(0f, 2.6f, -39.47f), new Vector3(79f, .12f, .06f));
        Strip(new Vector3(0f, 2.6f, 39.47f), new Vector3(79f, .12f, .06f));
        Strip(new Vector3(-39.47f, 2.6f, 0f), new Vector3(.06f, .12f, 79f));
        Strip(new Vector3(39.47f, 2.6f, 0f), new Vector3(.06f, .12f, 79f));

        for (int i = 0; i < 26; i++)
        {
            float x = Random.Range(-34f, 34f), z = Random.Range(-34f, 34f);
            if (new Vector2(x, z).magnitude < 6f) continue;
            float s = Random.Range(1.5f, 3f), h = Random.Range(1.2f, 3.5f);
            // The cube stays as the collider; a sci-fi crate model is fitted into the same box and the cube's mesh is hidden.
            var box = G.Prim(PrimitiveType.Cube, new Vector3(x, h / 2f, z), new Vector3(s, h, s), FPSPal.Crate);
            box.name = "Cover";
            if (FPSModels.Spawn("sci_crate", null, new Vector3(x, h / 2f, z), new Vector3(s, h, s), false,
                                Quaternion.Euler(0f, i % 4 * 90f, 0f), FPSPal.Crate, null) != null)
                box.GetComponent<MeshRenderer>().enabled = false;
        }
    }

    /// Standard material with emission on, so it glows in the scene without a light component.
    static Material EmissiveMat(Color c, float k)
    {
        var m = new Material(Resources.Load<Material>("Lit")) { color = c };
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * k);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    /// Gradient sky dome: vertex colours from Horizon (at and below the horizon) to Zenith at the top. It uses the
    /// vertex-colour line material (unlit, no fog), so the gradient is not washed out by distance fog.
    void BuildSky()
    {
        const float R = 200f;
        const int seg = 24, ring = 12;
        var verts = new Vector3[(ring + 1) * (seg + 1)];
        var cols = new Color[verts.Length];
        var tris = new int[ring * seg * 6];
        for (int i = 0; i <= ring; i++)
            for (int j = 0; j <= seg; j++)
            {
                float th = Mathf.PI * i / ring, ph = Mathf.PI * 2f * j / seg;
                float y = Mathf.Cos(th);
                int k = i * (seg + 1) + j;
                verts[k] = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), y, Mathf.Sin(th) * Mathf.Sin(ph)) * R;
                cols[k] = y <= 0f ? FPSPal.Horizon : Color.Lerp(FPSPal.Horizon, FPSPal.Zenith, Mathf.Pow(y, .6f));
            }
        int t = 0;
        for (int i = 0; i < ring; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = i * (seg + 1) + j, b = a + seg + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }
        var mesh = new Mesh { name = "Sky", vertices = verts, colors = cols, triangles = tris };
        mesh.RecalculateBounds();
        var sky = new GameObject("Sky");
        sky.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = sky.AddComponent<MeshRenderer>();
        mr.sharedMaterial = G.LineMat();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void BuildPlayer()
    {
        var p = new GameObject("Player");
        cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = .35f; cc.center = new Vector3(0f, .9f, 0f); cc.stepOffset = .4f;
        head = new GameObject("Head").transform;
        head.SetParent(p.transform, false);
        head.localPosition = new Vector3(0f, 1.6f, 0f);
        cam = head.gameObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = FPSPal.Zenith;
        cam.fieldOfView = 74f; cam.nearClipPlane = .03f; cam.farClipPlane = 300f;

        // View-model blaster. No colliders, so it never blocks the shot. Model first, primitive rifle as the fallback.
        // The model's long axis is vertical in Unity, so it is turned 90 degrees on X: barrel to +Z, grip down.
        gun = new GameObject("Gun").transform;
        gun.SetParent(head, false);
        bool model = FPSModels.Spawn("blaster", gun, new Vector3(0f, 0f, .1f), Vector3.one * .46f, true,
                                     Quaternion.Euler(90f, 0f, 0f), FPSPal.Gun, null) != null;
        if (!model)
        {
            G.Prim(PrimitiveType.Cube, Vector3.zero, new Vector3(.075f, .1f, .46f), FPSPal.Gun, gun, false);
            G.Prim(PrimitiveType.Cube, new Vector3(0f, .07f, .04f), new Vector3(.03f, .03f, .32f), FPSPal.SteelLight, gun, false);
            G.Prim(PrimitiveType.Cylinder, new Vector3(0f, .012f, .33f), new Vector3(.035f, .15f, .035f), FPSPal.SteelLight, gun, false)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            G.Prim(PrimitiveType.Cube, new Vector3(0f, -.005f, -.12f), new Vector3(.08f, .025f, .12f), FPSPal.Accent, gun, false);
            G.Prim(PrimitiveType.Cube, new Vector3(0f, -.12f, -.1f), new Vector3(.05f, .13f, .06f), FPSPal.Gun, gun, false)
                .transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            G.Prim(PrimitiveType.Cube, new Vector3(0f, -.1f, .03f), new Vector3(.055f, .12f, .08f), FPSPal.Steel, gun, false);
        }

        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(gun, false);
        muzzle.localPosition = new Vector3(0f, .012f, model ? .34f : .46f);
        flash = G.Prim(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .1f, FPSPal.Hot, muzzle, false);
        flash.SetActive(false);
        muzzleLight = muzzle.gameObject.AddComponent<Light>();
        muzzleLight.type = LightType.Point; muzzleLight.range = 5f;
        muzzleLight.color = G.Hex("ffb070"); muzzleLight.intensity = 0f;
        foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flash.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gun.localPosition = new Vector3(.2f, -.18f, .45f);
    }

    static Texture2D MakeVignette()
    {
        const int n = 64;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float nx = x / (n - 1f) * 2f - 1f, ny = y / (n - 1f) * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) / 1.414f);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(.3f, 1f, d));
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    void Restart()
    {
        foreach (var e in enemies) if (e) Destroy(e.gameObject);
        enemies.Clear();
        spawnQ.Clear(); spawnIdx = 0; spawnGap = 0f;
        foreach (var p in pickups) if (p.t) Destroy(p.t.gameObject);
        pickups.Clear();

        Time.timeScale = 1f; hitStop = 0f;
        cc.enabled = false; cc.transform.position = Vector3.zero; cc.enabled = true;
        yaw = pitch = 0f; vy = 0f; hvel = Vector3.zero; sway = Vector2.zero;
        hp = MaxHp; mag = Mag; reloading = 0f; wave = 0; kills = 0; score = 0;
        dead = false; paused = false; newBest = false;
        recoil = 0f; shotSpread = 0f; aimSpread = BaseSpread; shake = 0f;
        hurtT = hitT = killT = flashT = pickupT = 0f; fireCd = 0f;
        playTime = 0f; breakT = 3f; bannerT = 0f; bannerText = "";
        flash.SetActive(false); muzzleLight.intensity = 0f;
    }

    // ---------- state changes ----------
    void Pause()
    {
        if (!started || dead || paused) return;
        paused = true;
        hitStop = 0f; Time.timeScale = 1f;
        if (!TouchUI.Enabled) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        FPSAudio.Play(FPSSound.Blip, .5f, 0f);
    }

    void Resume()
    {
        paused = false;
        fireCd = .2f;
        resumeGrace = .5f;   // give the browser time to grant pointer lock before we auto-pause again
        if (!TouchUI.Enabled) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        FPSAudio.StartMusic();
        FPSAudio.Play(FPSSound.Blip, .5f, 0f);
    }

    void Die()
    {
        dead = true;
        menuCd = .8f;
        newBest = score > best && score > 0;
        if (score > best) { best = score; PlayerPrefs.SetInt(BestKey, best); PlayerPrefs.Save(); }
        HitStop(.45f, .15f);
        shake = 1f;
        FPSAudio.Play(FPSSound.Death, .9f, 0f);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    void HitStop(float realSeconds, float scale)
    {
        Time.timeScale = scale;
        hitStop = Mathf.Max(hitStop, realSeconds);
    }

    /// Called by enemies when a hit kills them (before they destroy themselves).
    public void OnKilled(FPSEnemy e)
    {
        kills++;
        score += e.Points;
        enemies.Remove(e);
        killT = .25f;
        if (e.Kind == FPSKind.Tank || Random.value < (e.Kind == FPSKind.Chaser ? .12f : .18f)) SpawnPickup(e.transform.position);
        HitStop(.06f, e.Kind == FPSKind.Tank ? .05f : .12f);
        shake = Mathf.Max(shake, e.Kind == FPSKind.Tank ? .8f : .35f);
        FPSAudio.Play(FPSSound.Kill, .8f);
    }

    /// Incoming damage from enemies.
    public void Damage(float d)
    {
        if (!Live) return;
        hp -= d;
        hurtT = .35f;
        shake = Mathf.Max(shake, .5f);
        FPSAudio.Play(FPSSound.Hurt, .7f);
        if (hp <= 0f) { hp = 0f; Die(); }
    }

    // ---------- waves ----------
    void UpdateWaves(float dt)
    {
        if (breakT > 0f)
        {
            breakT -= dt;
            if (breakT <= 0f) StartWave();
            return;
        }
        if (spawnIdx < spawnQ.Count)
        {
            spawnGap -= dt;
            if (spawnGap <= 0f) { SpawnEnemy(spawnQ[spawnIdx++]); spawnGap = .45f; }
        }
        else if (enemies.Count == 0) WaveCleared();
    }

    void StartWave()
    {
        wave++;
        spawnQ.Clear(); spawnIdx = 0; spawnGap = .6f;
        int chasers = 2 + wave;
        int ranged = wave >= 2 ? Mathf.Min(wave - 1, 6) : 0;
        int tanks = wave >= 3 ? Mathf.Min(1 + (wave - 3) / 2, 3) : 0;
        int n = Mathf.Max(chasers, Mathf.Max(ranged, tanks));
        for (int k = 0; k < n; k++)
        {
            if (k < chasers) spawnQ.Add(FPSKind.Chaser);
            if (k < ranged) spawnQ.Add(FPSKind.Ranged);
            if (k < tanks) spawnQ.Add(FPSKind.Tank);
        }
        bannerText = "WAVE " + wave; bannerT = 2.2f;
        FPSAudio.Play(FPSSound.WaveStart, .7f, 0f);
    }

    void WaveCleared()
    {
        score += 50 * wave;
        hp = Mathf.Min(MaxHp, hp + 15f);
        breakT = 4.5f;
        bannerText = "WAVE " + wave + " CLEARED"; bannerT = 2.4f;
        SpawnPickup(new Vector3(Random.Range(-28f, 28f), 0f, Random.Range(-28f, 28f)));
    }

    void SpawnEnemy(FPSKind kind)
    {
        var me = cc.transform.position;
        Vector3 pos = Vector3.zero;
        int guard = 0;
        do
        {
            pos = new Vector3(Random.Range(-34f, 34f), 0f, Random.Range(-34f, 34f));
        }
        while ((Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(me.x, me.z)) < 16f ||
                Physics.CheckSphere(pos + Vector3.up * 1.4f, .9f, ~0, QueryTriggerInteraction.Ignore)) && ++guard < 50);
        enemies.Add(FPSEnemy.Create(kind, pos, Diff));
        FPSFx.Ring(new Vector3(pos.x, .05f, pos.z), FPSPal.Accent, 2.4f, .5f);
        FPSAudio.Play(FPSSound.Spawn, .35f, .05f);
    }

    // ---------- health pickups ----------
    void SpawnPickup(Vector3 near)
    {
        if (pickups.Count >= 3)
        {
            var old = pickups[0];
            if (old.t) Destroy(old.t.gameObject);
            pickups.RemoveAt(0);
        }
        var root = new GameObject("Pickup").transform;
        var home = new Vector3(Mathf.Clamp(near.x, -32f, 32f), .8f, Mathf.Clamp(near.z, -32f, 32f));
        root.position = home;
        G.Prim(PrimitiveType.Cube, Vector3.zero, new Vector3(.55f, .13f, .13f), FPSPal.Ice, root, false);
        G.Prim(PrimitiveType.Cube, Vector3.zero, new Vector3(.13f, .13f, .55f), FPSPal.Ice, root, false);
        G.Prim(PrimitiveType.Cube, Vector3.zero, new Vector3(.13f, .55f, .13f), FPSPal.Accent, root, false);
        pickups.Add(new Pick { t = root, home = home });
    }

    void UpdatePickups(float dt)
    {
        var c = cc.transform.position + Vector3.up * .9f;
        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            var p = pickups[i];
            if (!p.t) { pickups.RemoveAt(i); continue; }
            p.age += dt;
            p.t.position = p.home + Vector3.up * (Mathf.Sin(p.age * 3f) * .12f);
            p.t.Rotate(0f, 120f * dt, 0f, Space.World);
            if (hp < MaxHp && (p.t.position - c).sqrMagnitude < 1.8f)
            {
                hp = Mathf.Min(MaxHp, hp + 30f);
                pickupT = 1.2f;
                FPSAudio.Play(FPSSound.Pickup, .8f);
                Destroy(p.t.gameObject);
                pickups.RemoveAt(i);
            }
        }
    }

    // ---------- weapon ----------
    void Reload()
    {
        if (reloading > 0f || mag == Mag) return;
        reloading = ReloadTime;
        FPSAudio.Play(FPSSound.Reload, .6f, 0f);
    }

    void Shoot()
    {
        if (reloading > 0f || fireCd > 0f) return;
        if (mag <= 0) { FPSAudio.Play(FPSSound.Empty, .5f, 0f); fireCd = .3f; Reload(); return; }
        mag--;
        fireCd = .13f; recoil = 1f;
        shotSpread = Mathf.Min(shotSpread + .8f, 4f);
        shake = Mathf.Max(shake, .15f);
        flash.SetActive(true);
        flash.transform.localScale = Vector3.one * (Random.Range(.8f, 1.3f) * .1f);
        muzzleLight.intensity = 2.5f; flashT = .05f;
        FPSAudio.Play(FPSSound.Shot, .6f, .06f);
        if (playTime < 20f) playTime = 20f;   // first shot retires the control hints

        float s = aimSpread;
        var dir = Quaternion.Euler(Random.Range(-s, s), Random.Range(-s, s), 0f) * head.forward;
        Vector3 end = head.position + dir * 90f;
        if (Physics.Raycast(head.position, dir, out var hit, 90f, ~0, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            var e = hit.collider.GetComponentInParent<FPSEnemy>();
            if (e)
            {
                if (e.TakeHit(hit.point)) killT = .25f;
                hitT = .14f;
            }
            else FPSFx.Burst(hit.point, FPSFx.Tint.Hot, 4, 3f, .05f, .22f);
        }
        FPSFx.Tracer(muzzle.position, end, FPSPal.Hot, .022f, .06f);
        if (mag == 0) Reload();
    }

    void HideFlash()
    {
        flash.SetActive(false);
        muzzleLight.intensity = 0f;
    }

    // ---------- frame ----------
    void Update()
    {
        float dt = Time.deltaTime, rdt = Time.unscaledDeltaTime;
        if (hitStop > 0f)
        {
            hitStop -= rdt;
            if (hitStop <= 0f) Time.timeScale = 1f;
        }
        menuCd -= rdt; resumeGrace -= rdt;
        menuFade = Mathf.MoveTowards(menuFade, !started || dead || paused ? 1f : 0f, rdt * 4f);
        ui.Update();

        bool touch = TouchUI.Enabled;
        bool pressed = Input.GetMouseButtonDown(0) || ui.AnyTap || ui.Down("fire");
        if (ui.Down("mute") || Input.GetKeyDown(KeyCode.M)) FPSAudio.ToggleMute();

        if (started && !dead)
        {
            if (ui.Down("pause") || Input.GetKeyDown(KeyCode.P)) { if (paused) Resume(); else Pause(); }
            else if (Input.GetKeyDown(KeyCode.Escape)) Pause();
            else if (!paused && !touch && !AutoTest && resumeGrace <= 0f && Cursor.lockState != CursorLockMode.Locked) Pause();   // browser released pointer lock
        }

        if (!started || dead || paused)
        {
            if (pressed && (!dead || menuCd <= 0f))
            {
                if (!started || dead)
                {
                    if (dead) Restart();
                    started = true;
                }
                Resume();
            }
            return;
        }

        // Look
        yaw += Input.GetAxisRaw("Mouse X") * 2.2f + ui.Look.x;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.2f - ui.Look.y, -85f, 85f);
        cc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var md = new Vector2(Input.GetAxisRaw("Mouse X") + ui.Look.x * .4f, Input.GetAxisRaw("Mouse Y") + ui.Look.y * .4f);
        sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(-md * .012f, .06f), 1f - Mathf.Exp(-12f * dt));
        recoil = Mathf.Max(0f, recoil - dt * 9f);
        shotSpread = Mathf.MoveTowards(shotSpread, 0f, dt * 4f);
        shake = Mathf.MoveTowards(shake, 0f, dt * 2.2f);
        float sx = shake * Random.Range(-1f, 1f) * 1.5f, sy = shake * Random.Range(-1f, 1f) * 1.5f;
        head.localRotation = Quaternion.Euler(pitch - recoil * 2.2f + sx, sy, 0f);

        // Move: velocity eases toward the input (quick on ground, slow in air)
        var wish = new Vector3(Input.GetAxisRaw("Horizontal") + ui.Move.x, 0f, Input.GetAxisRaw("Vertical") + ui.Move.y);
        bool moving = wish.sqrMagnitude > .01f;
        bool sprint = Input.GetKey(KeyCode.LeftShift);
        bool grounded = cc.isGrounded;
        var target = cc.transform.TransformDirection(Vector3.ClampMagnitude(wish, 1f)) * (sprint ? 8.5f : 5.5f);
        hvel = Vector3.Lerp(hvel, target, 1f - Mathf.Exp(-(grounded ? 12f : 3f) * dt));
        if (grounded)
        {
            if (vy < 0f) vy = -2f;
            if (Input.GetKeyDown(KeyCode.Space) || ui.Down("jump")) { vy = 7f; FPSAudio.Play(FPSSound.Jump, .45f); }
        }
        vy -= 20f * dt;
        cc.Move((hvel + Vector3.up * vy) * dt);

        // Head bob and crosshair spread (movement widens it, shots bloom it, it settles smoothly)
        if (moving && grounded) bobT += dt * (sprint ? 13f : 9.5f);
        float bobAmt = moving && grounded ? (sprint ? .05f : .03f) : 0f;
        float bob = Mathf.Sin(bobT) * bobAmt;
        head.localPosition = new Vector3(Mathf.Cos(bobT * .5f) * bobAmt * .5f, 1.6f + bob, 0f);
        float moveSpread = !grounded ? 1.2f : moving ? (sprint ? 1.5f : .8f) : 0f;
        aimSpread = Mathf.Lerp(aimSpread, BaseSpread + moveSpread + shotSpread, 1f - Mathf.Exp(-10f * dt));

        fireCd -= dt; flashT -= dt; hitT -= dt; killT -= dt; hurtT -= dt; pickupT -= dt; bannerT -= dt;
        playTime += dt;
        if (flashT <= 0f && flash.activeSelf) HideFlash();
        if (reloading > 0f)
        {
            reloading -= dt;
            if (reloading <= 0f) { reloading = 0f; mag = Mag; }
        }
        float rel = reloading > 0f ? Mathf.Sin((1f - reloading / ReloadTime) * Mathf.PI) : 0f;
        gun.localPosition = new Vector3(.2f + sway.x, -.18f + bob * .5f + sway.y - rel * .14f, .45f - recoil * .07f);
        gun.localRotation = Quaternion.Euler(-recoil * 9f - rel * 45f + sway.y * 30f, sway.x * -30f, 0f);

        if (Input.GetMouseButton(0) || ui.Held("fire")) Shoot();
        if (Input.GetKeyDown(KeyCode.R) || ui.Down("reload")) Reload();

        UpdateWaves(dt);
        UpdatePickups(dt);
    }

    // ---------- drawing ----------
    static void Quad(Rect r, Color c, float a)
    {
        GUI.color = new Color(c.r, c.g, c.b, c.a * a);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
    }

    /// One crosshair tick: rotates around the centre, offset outward by gap.
    static void Tick(float cx, float cy, float ang, float gap, float len, float th)
    {
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(ang, new Vector2(cx, cy));
        GUI.DrawTexture(new Rect(cx - th * .5f, cy - gap - len, th, len), Texture2D.whiteTexture);
        GUI.matrix = m;
    }

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        var old = GUI.color;
        bool playing = started && !dead;
        float hud = 1f - menuFade;

        // Damage flash and low-health pulse: a radial vignette in the accent colour.
        float vig = hurtT > 0f ? hurtT / .35f : 0f;
        if (playing && hp < 30f) vig = Mathf.Max(vig, .22f + .12f * Mathf.Sin(Time.realtimeSinceStartup * 6f));
        if (playing && vig > .01f)
        {
            var a = FPSPal.Accent;
            GUI.color = new Color(a.r, a.g, a.b, Mathf.Clamp01(vig) * .8f * hud);
            GUI.DrawTexture(new Rect(0, 0, w, h), vignetteTex);
        }

        if (playing && hud > .01f) DrawHud(w, h, hud);

        if (playing && !paused)
        {
            float cx = w * .5f, cy = h * .5f, s = h / 900f;
            float gap = (6f + aimSpread * 5f) * s, len = 8f * s, th = Mathf.Max(2f, 2.4f * s);
            GUI.color = Color.white;
            for (int a = 0; a < 360; a += 90) Tick(cx, cy, a, gap, len, th);
            Quad(new Rect(cx - 1f, cy - 1f, 2f, 2f), Color.white, 1f);
            if (hitT > 0f)
            {
                GUI.color = killT > 0f ? FPSPal.Accent : Color.white;
                for (int a = 45; a < 360; a += 90) Tick(cx, cy, a, s * 5f, s * 9f, th * 1.2f);
            }
        }

        if (menuFade > .01f)
        {
            G.Dim(.7f * menuFade);
            GUI.color = new Color(1f, 1f, 1f, menuFade);
            if (!started) DrawTitle(w, h, menuFade);
            else if (dead) DrawDeath(w, h);
            else DrawPause(w, h);
        }

        if (playing) ui.Draw();
        GUI.color = old;
    }

    void DrawHud(float w, float h, float a)
    {
        var ice = FPSPal.Ice; var acc = FPSPal.Accent;
        var dim = new Color(1f, 1f, 1f, .7f);
        GUI.color = new Color(1f, 1f, 1f, a);

        G.Text(new Rect(w * .03f, h * .03f, w * .4f, h * .05f), "SCORE " + score, .032f, TextAnchor.UpperLeft, ice);
        G.Text(new Rect(w * .03f, h * .085f, w * .4f, h * .04f), "KILLS " + kills + "   BEST " + best, .024f, TextAnchor.UpperLeft, dim);
        if (FPSAudio.Muted) G.Text(new Rect(w * .03f, h * .125f, w * .4f, h * .04f), "MUTED", .022f, TextAnchor.UpperLeft, dim);

        G.Text(new Rect(0, h * .03f, w, h * .05f), wave == 0 ? "READY" : "WAVE " + wave, .036f, TextAnchor.UpperCenter);
        int left = enemies.Count + (spawnQ.Count - spawnIdx);
        G.Text(new Rect(0, h * .085f, w, h * .04f), "ENEMIES " + left, .024f, TextAnchor.UpperCenter, dim);

        // Health bar (bottom left)
        float bx = w * .03f, by = h * .92f, bw = w * .22f, bh = Mathf.Max(6f, h * .014f);
        bool low = hp < 30f;
        var hpCol = low && Mathf.Sin(Time.realtimeSinceStartup * 8f) > 0f ? acc : ice;
        G.Text(new Rect(bx, by - h * .05f, bw, h * .045f), "HP " + Mathf.CeilToInt(hp), .034f, TextAnchor.UpperLeft, hpCol);
        Quad(new Rect(bx, by, bw, bh), Color.white, .14f * a);
        Quad(new Rect(bx, by, bw * Mathf.Clamp01(hp / MaxHp), bh), hpCol, a);

        // Magazine pips and reload state (bottom right)
        float pw = w * .011f, ph = h * .028f, gap = w * .0045f;
        float x0 = w * .97f - Mag * (pw + gap) + gap;
        for (int i = 0; i < Mag; i++)
            Quad(new Rect(x0 + i * (pw + gap), by, pw, ph), i < mag ? ice : Color.white, i < mag ? a : .14f * a);
        bool reloadingNow = reloading > 0f;
        G.Text(new Rect(w * .5f, by - h * .06f, w * .47f, h * .05f), reloadingNow ? "RELOADING" : mag + " / " + Mag, .034f, TextAnchor.UpperRight, reloadingNow ? acc : ice);

        if (breakT > 0f)
            G.Text(new Rect(0, h * .22f, w, h * .05f), "WAVE " + (wave + 1) + " IN " + Mathf.CeilToInt(breakT), .032f, TextAnchor.MiddleCenter, acc);
        if (bannerT > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(bannerT) * a);
            G.Text(new Rect(0, h * .28f, w, h * .1f), bannerText, .08f, TextAnchor.MiddleCenter);
            GUI.color = new Color(1f, 1f, 1f, a);
        }
        if (pickupT > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(pickupT) * a);
            G.Text(new Rect(0, h * .6f, w, h * .05f), "+30 HEALTH", .032f, TextAnchor.MiddleCenter, ice);
            GUI.color = new Color(1f, 1f, 1f, a);
        }

        // Control hints fade out after the first 20 s, or sooner after the first shot.
        float hint = Mathf.Clamp01((24f - playTime) / 4f) * a;
        if (hint > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, hint);
            string tip = TouchUI.Enabled
                ? "Left stick move · drag right side to aim · FIRE to shoot · RELOAD when empty"
                : "WASD move · SHIFT sprint · SPACE jump · CLICK to shoot · R reload · P pause";
            G.Text(new Rect(0, h * .86f, w, h * .04f), tip, .024f, TextAnchor.MiddleCenter, dim);
        }
        GUI.color = new Color(1f, 1f, 1f, a);
    }

    void DrawTitle(float w, float h, float a)
    {
        var acc = FPSPal.Accent;
        G.Text(new Rect(0, h * .17f, w, h * .12f), "FPS SHOOTER", .085f, TextAnchor.MiddleCenter);
        Quad(new Rect(w * .41f, h * .3f, w * .18f, Mathf.Max(3f, h * .006f)), acc, a);
        G.Text(new Rect(0, h * .32f, w, h * .05f), "SURVIVE THE WAVES", .03f, TextAnchor.MiddleCenter, FPSPal.Hot);
        G.Text(new Rect(0, h * .42f, w, h * .04f), "CHASER   rushes you and rams. fast, fragile", .026f, TextAnchor.MiddleCenter, acc);
        G.Text(new Rect(0, h * .46f, w, h * .04f), "DRONE   strafes and fires hitscan shots", .026f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .50f, w, h * .04f), "TANK   slow and armoured. telegraphs a heavy shot", .026f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .6f, w, h * .04f),
            TouchUI.Enabled ? "Left stick move · drag right side to aim · FIRE · JUMP · RELOAD"
                            : "WASD move · SHIFT sprint · SPACE jump · mouse aim · click to fire · R reload",
            .024f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .64f, w, h * .04f), "P or ESC pause · M mute", .024f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, .6f));
        float pulse = .6f + .4f * Mathf.Sin(Time.realtimeSinceStartup * 3f);
        G.Text(new Rect(0, h * .74f, w, h * .06f), (TouchUI.Enabled ? "TAP" : "CLICK") + " TO START", .044f, TextAnchor.MiddleCenter,
            new Color(acc.r, acc.g, acc.b, pulse));
        if (best > 0) G.Text(new Rect(0, h * .83f, w, h * .04f), "BEST " + best, .028f, TextAnchor.MiddleCenter, FPSPal.Ice);
        G.Text(new Rect(0, h * .93f, w, h * .035f), "Models: Noddity, f3nix, checkersai, Tom.McCahey, samirdevuz via Sketchfab (CC BY)",
            .02f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, .45f));
    }

    void DrawPause(float w, float h)
    {
        G.Text(new Rect(0, h * .3f, w, h * .1f), "PAUSED", .07f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .42f, w, h * .04f), (TouchUI.Enabled ? "TAP" : "CLICK or P") + " to resume", .03f, TextAnchor.MiddleCenter, FPSPal.Accent);
        G.Text(new Rect(0, h * .5f, w, h * .04f), "WAVE " + wave + "   ·   SCORE " + score, .028f, TextAnchor.MiddleCenter);
    }

    void DrawDeath(float w, float h)
    {
        var acc = FPSPal.Accent;
        G.Text(new Rect(0, h * .22f, w, h * .1f), "YOU DIED", .085f, TextAnchor.MiddleCenter, acc);
        G.Text(new Rect(0, h * .34f, w, h * .05f), "WAVE " + wave + "   ·   KILLS " + kills, .032f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .41f, w, h * .06f), "SCORE " + score, .046f, TextAnchor.MiddleCenter, FPSPal.Ice);
        G.Text(new Rect(0, h * .49f, w, h * .05f), newBest ? "NEW BEST!" : "BEST " + best, .032f, TextAnchor.MiddleCenter, newBest ? acc : Color.white);
        if (menuCd <= 0f)
        {
            float pulse = .6f + .4f * Mathf.Sin(Time.realtimeSinceStartup * 3f);
            G.Text(new Rect(0, h * .66f, w, h * .05f), (TouchUI.Enabled ? "TAP" : "CLICK") + " TO RETRY", .038f, TextAnchor.MiddleCenter,
                new Color(1f, 1f, 1f, pulse));
        }
    }
}
