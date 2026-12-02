using System.Collections.Generic;
using UnityEngine;

/// FPS Shooter: wave-based arena shooter. CharacterController movement, Physics.Raycast hitscan weapon
/// with magazine and reload, hovering drone enemies that chase, strafe and shoot back when they have line of sight.
public class FPSGame : MonoBehaviour
{
    public static FPSGame I;
    /// Headless browsers can't grant pointer lock; '?autotest' in the page URL lets automated tests play.
    static readonly bool AutoTest = Application.absoluteURL.Contains("autotest");

    CharacterController cc;
    Transform head, gun, muzzle;
    Light muzzleLight;
    GameObject flash;
    Camera cam;
    float yaw, pitch, vy, hp = 100, fireCd, reloading, recoil, dmgFlash, hitMarker, bobT;
    int mag = Mag, wave, kills;
    bool dead, started;
    const int Mag = 12;
    readonly TouchUI ui = new TouchUI { joystick = true, look = true }
        .Button("fire", "FIRE", .86f, .70f, .12f).Button("jump", "JUMP", .70f, .86f, .07f).Button("reload", "RELOAD", .93f, .42f, .065f);
    readonly List<Drone> drones = new List<Drone>();

    void Start()
    {
        I = this;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = G.Hex("1b2233"); RenderSettings.fogStartDistance = 25; RenderSettings.fogEndDistance = 70;
        Meshes.Sun(new Vector3(55, 30, 0), 1.0f);

        G.Prim(PrimitiveType.Plane, Vector3.zero, Vector3.one * 8, G.Hex("4a5160")).name = "Floor";
        var wallC = G.Hex("5a6478"); var crateC = G.Hex("8a6a3b");
        void Box(float x, float z, float w, float h, float d, Color c) =>
            G.Prim(PrimitiveType.Cube, new Vector3(x, h / 2, z), new Vector3(w, h, d), c).name = "Cover";
        Box(0, -40, 80, 6, 1, wallC); Box(0, 40, 80, 6, 1, wallC); Box(-40, 0, 1, 6, 80, wallC); Box(40, 0, 1, 6, 80, wallC);
        Box(-12, 0, 1, 3, 14, wallC); Box(12, 0, 1, 3, 14, wallC); Box(0, 14, 14, 3, 1, wallC); Box(0, -14, 14, 3, 1, wallC);
        for (int i = 0; i < 26; i++)
        {
            float x = Random.Range(-34f, 34f), z = Random.Range(-34f, 34f);
            if (new Vector2(x, z).magnitude < 6) continue;
            float s = Random.Range(1.5f, 3f);
            Box(x, z, s, Random.Range(1.2f, 3.5f), s, crateC);
        }

        var p = new GameObject("Player");
        cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = .35f; cc.center = new Vector3(0, .9f, 0); cc.stepOffset = .4f;
        head = new GameObject("Head").transform; head.SetParent(p.transform, false); head.localPosition = new Vector3(0, 1.6f, 0);
        cam = head.gameObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = G.Hex("1b2233");
        cam.fieldOfView = 75; cam.nearClipPlane = .03f;

        // view-model gun (no colliders so it never blocks the ray)
        gun = new GameObject("Gun").transform; gun.SetParent(head, false);
        var metal = G.Hex("222831");
        G.Prim(PrimitiveType.Cube, Vector3.zero, new Vector3(.07f, .09f, .4f), metal, gun, false);
        G.Prim(PrimitiveType.Cylinder, new Vector3(0, .02f, .3f), new Vector3(.03f, .13f, .03f), metal, gun, false).transform.localRotation = Quaternion.Euler(90, 0, 0);
        G.Prim(PrimitiveType.Cube, new Vector3(0, -.09f, -.1f), new Vector3(.05f, .13f, .06f), metal, gun, false).transform.localRotation = Quaternion.Euler(-20, 0, 0);
        muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(gun, false); muzzle.localPosition = new Vector3(0, .02f, .45f);
        flash = G.Prim(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .08f, G.Hex("ffcc55"), muzzle, false);
        flash.SetActive(false);
        muzzleLight = muzzle.gameObject.AddComponent<Light>(); muzzleLight.type = LightType.Point; muzzleLight.range = 6; muzzleLight.color = G.Hex("ffaa44"); muzzleLight.intensity = 0;
        foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gun.localPosition = new Vector3(.22f, -.2f, .45f);

        Restart();
    }

    void Restart()
    {
        foreach (var d in drones) if (d) Destroy(d.gameObject);
        drones.Clear();
        cc.enabled = false; cc.transform.position = Vector3.zero; cc.enabled = true;
        yaw = pitch = 0; vy = 0; hp = 100; mag = Mag; reloading = 0; wave = 0; kills = 0; dead = false;
        NextWave();
    }

    void NextWave()
    {
        wave++;
        for (int i = 0; i < 3 + wave * 2; i++)
        {
            Vector3 pos; int guard = 0;
            do pos = new Vector3(Random.Range(-36f, 36f), 1.4f, Random.Range(-36f, 36f));
            while ((Vector3.Distance(pos, cc.transform.position) < 18 || Physics.CheckSphere(pos, 1f)) && ++guard < 50);
            drones.Add(Drone.Create(pos));
        }
    }

    public Vector3 Eye => head.position;
    public int Wave => wave;
    public bool Live => (started || AutoTest) && !dead && (Cursor.lockState == CursorLockMode.Locked || AutoTest || TouchUI.Enabled);
    public Collider PlayerCollider => cc;

    public void Damage(float d)
    {
        if (dead) return;
        hp -= d; dmgFlash = .25f;
        if (hp <= 0) { dead = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    public void DroneKilled(Drone d)
    {
        kills++; drones.Remove(d);
        if (drones.Count == 0) Invoke(nameof(NextWave), 1.5f);
    }

    public static void Tracer(Vector3 a, Vector3 b, Color c)
    {
        var lr = G.Line(null, c, .025f, 2);
        lr.SetPosition(0, a); lr.SetPosition(1, b);
        Destroy(lr.gameObject, .06f);
    }

    void Reload() { if (reloading > 0 || mag == Mag) return; reloading = 1.1f; }

    void Shoot()
    {
        if (reloading > 0 || fireCd > 0) return;
        if (mag <= 0) { Reload(); return; }
        mag--; fireCd = .14f; recoil = 1;
        flash.SetActive(true); muzzleLight.intensity = 3; Invoke(nameof(HideFlash), .05f);
        var dir = Quaternion.Euler(Random.Range(-.3f, .3f), Random.Range(-.3f, .3f), 0) * head.forward;
        Vector3 end = head.position + dir * 80;
        if (Physics.Raycast(head.position, dir, out var hit, 80, ~0, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            var d = hit.collider.GetComponentInParent<Drone>();
            if (d) { d.Hit(); hitMarker = .1f; }
        }
        Tracer(muzzle.position, end, G.Hex("ffdd88"));
        if (mag == 0) Reload();
    }

    void HideFlash() { flash.SetActive(false); muzzleLight.intensity = 0; }

    void Update()
    {
        float dt = Time.deltaTime;
        dmgFlash -= dt; hitMarker -= dt;
        ui.Update();
        bool touch = TouchUI.Enabled;
        bool locked = Cursor.lockState == CursorLockMode.Locked || AutoTest || (touch && started);
        if ((!locked || dead) && (Input.GetMouseButtonDown(0) || ui.AnyTap || ui.Down("fire")))
        {
            if (dead) Restart();
            if (!touch) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            started = true;
            fireCd = .2f;
            return;
        }
        if (!locked || dead) return;

        yaw += Input.GetAxisRaw("Mouse X") * 2.2f + ui.Look.x;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.2f - ui.Look.y, -85, 85);
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        recoil = Mathf.Max(0, recoil - dt * 8);
        head.localRotation = Quaternion.Euler(pitch - recoil * 1.5f, 0, 0);

        var wish = new Vector3(Input.GetAxisRaw("Horizontal") + ui.Move.x, 0, Input.GetAxisRaw("Vertical") + ui.Move.y);
        bool moving = wish.sqrMagnitude > 0;
        float speed = Input.GetKey(KeyCode.LeftShift) ? 9 : 5.5f;
        wish = cc.transform.TransformDirection(Vector3.ClampMagnitude(wish, 1)) * speed;
        if (cc.isGrounded) { vy = -1; if (Input.GetKeyDown(KeyCode.Space) || ui.Down("jump")) vy = 6.5f; }
        vy -= 18 * dt;
        cc.Move((wish + Vector3.up * vy) * dt);

        bobT += moving && cc.isGrounded ? dt * (speed > 6 ? 14 : 10) : 0;
        float bob = moving && cc.isGrounded ? Mathf.Sin(bobT) * .04f : 0;
        head.localPosition = new Vector3(0, 1.6f + bob, 0);
        gun.localPosition = new Vector3(.22f, -.2f + bob * .5f, .45f - recoil * .06f);

        fireCd -= dt;
        if (Input.GetMouseButton(0) || ui.Held("fire")) Shoot();
        if (Input.GetKeyDown(KeyCode.R) || ui.Down("reload")) Reload();
        if (reloading > 0)
        {
            reloading -= dt;
            gun.localRotation = Quaternion.Euler(-Mathf.Sin(Mathf.Max(0, reloading) / 1.1f * Mathf.PI) * 35, 0, 0);
            if (reloading <= 0) { mag = Mag; gun.localRotation = Quaternion.identity; }
        }
    }

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        G.Text(new Rect(0, 10, w, 40), $"WAVE {wave} · KILLS {kills} · ENEMIES {drones.Count}", .032f, TextAnchor.UpperCenter);
        G.Text(new Rect(18, h - h * .08f, 300, 50), "HP " + Mathf.Max(0, Mathf.CeilToInt(hp)), .04f);
        G.Text(new Rect(w - 260, h - h * .09f, 240, 60), reloading > 0 ? "RELOADING" : $"{mag} / {Mag}", .05f, TextAnchor.UpperRight);
        var old = GUI.color;
        if (dmgFlash > 0) { GUI.color = new Color(1, 0, 0, dmgFlash); GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture); }
        GUI.color = hitMarker > 0 ? new Color(1, .3f, .3f) : Color.white;
        float s = hitMarker > 0 ? 14 : 10;
        GUI.DrawTexture(new Rect(w / 2 - 1, h / 2 - s, 2, s * 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(w / 2 - s, h / 2 - 1, s * 2, 2), Texture2D.whiteTexture);
        GUI.color = old;

        if (Live) ui.Draw();
        if (!Live)
        {
            G.Dim(.65f);
            G.Text(new Rect(0, h * .28f, w, h * .1f), dead ? $"YOU DIED · WAVE {wave} · {kills} KILLS" : "FPS SHOOTER", .07f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .42f, w, 40), TouchUI.Enabled ? "Left stick move · drag right side to aim · hold FIRE to shoot · JUMP · RELOAD" : "WASD move · Shift sprint · Space jump · mouse aim · click / hold to shoot · R reload", .028f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .48f, w, 40), "Survive the waves of drones.", .028f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .58f, w, 50), (TouchUI.Enabled ? "Tap" : "Click") + (dead ? " to restart" : " to play"), .04f, TextAnchor.MiddleCenter);
        }
    }
}

/// Hovering drone: closes distance, strafes around the player at mid range, fires hitscan shots when it has line of sight.
public class Drone : MonoBehaviour
{
    int hp = 3;
    float cd, phase, flash;
    int strafe;
    Renderer body;
    Material mat;
    SphereCollider col;
    static readonly Color RED = G.Hex("b33939");

    public static Drone Create(Vector3 pos)
    {
        var go = new GameObject("Drone");
        go.transform.position = pos;
        var d = go.AddComponent<Drone>();
        var b = G.Prim(PrimitiveType.Sphere, Vector3.zero, Vector3.one * 1.1f, RED, go.transform, false);
        d.body = b.GetComponent<Renderer>();
        d.mat = new Material(d.body.sharedMaterial); d.body.sharedMaterial = d.mat;
        G.Prim(PrimitiveType.Sphere, new Vector3(0, 0, .48f), Vector3.one * .32f, G.Hex("ffee55"), go.transform, false);
        G.Prim(PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.6f, .03f, 1.6f), G.Hex("222831"), go.transform, false);
        d.col = go.AddComponent<SphereCollider>(); d.col.radius = .6f;
        d.cd = Random.Range(1f, 3f); d.phase = Random.value * 6; d.strafe = Random.value < .5f ? 1 : -1;
        return d;
    }

    public void Hit()
    {
        hp--; flash = .1f;
        if (hp <= 0) { FPSGame.I.DroneKilled(this); Destroy(gameObject); }
    }

    void Update()
    {
        var game = FPSGame.I;
        flash -= Time.deltaTime;
        mat.color = flash > 0 ? Color.white : RED;
        if (!game.Live) return;
        float dt = Time.deltaTime;
        var p = transform.position; var eye = game.Eye;
        var to = new Vector3(eye.x - p.x, 0, eye.z - p.z); float dist = to.magnitude; to /= Mathf.Max(dist, .001f);
        var side = new Vector3(-to.z, 0, to.x) * strafe;
        var desired = dist > 10 ? to * 3.2f : side * 2.5f + to * (dist < 6 ? -1.5f : .3f);
        foreach (var axis in new[] { Vector3.right, Vector3.forward })
        {
            var next = p + Vector3.Scale(desired * dt, axis);
            if (Blocked(next)) { if (Random.value < .02f) strafe *= -1; }
            else p = next;
        }
        phase += dt * 3; p.y = 1.4f + Mathf.Sin(phase) * .25f;
        transform.position = p;
        transform.LookAt(eye);

        cd -= dt;
        if (cd <= 0 && dist < 30)
        {
            bool los = !Physics.Linecast(p + transform.forward * .7f, eye, out var hit) || hit.collider == game.PlayerCollider;
            if (!los) return;
            cd = Mathf.Max(.8f, 2.2f - game.Wave * .12f) + Random.value;
            bool miss = Random.value < Mathf.Min(.65f, dist / 40 + .3f);
            var end = eye + (miss ? new Vector3(Random.Range(-1f, 1f), Random.Range(-.5f, .5f), Random.Range(-1f, 1f)) : Vector3.down * .2f);
            FPSGame.Tracer(p, end, G.Hex("ff4444"));
            if (!miss) game.Damage(6);
        }
    }

    bool Blocked(Vector3 at)
    {
        foreach (var c in Physics.OverlapSphere(new Vector3(at.x, 1.2f, at.z), .8f, ~0, QueryTriggerInteraction.Ignore))
            if (c != col && c.name != "Floor" && !(c is CharacterController)) return true;
        return false;
    }
}
