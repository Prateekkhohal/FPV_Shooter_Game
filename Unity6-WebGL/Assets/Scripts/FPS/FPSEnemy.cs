using System.Collections.Generic;
using UnityEngine;

public enum FPSKind { Chaser, Ranged, Tank }

/// Three archetypes, each with its own silhouette and threat:
/// Chaser (orange spike) rushes the player and rams for contact damage.
/// Ranged (steel drone) strafes at mid range and fires hitscan shots after a short charge.
/// Tank (armoured block) walks slowly and fires a heavy shot after a long, visible charge-up.
public class FPSEnemy : MonoBehaviour
{
    public FPSKind Kind { get; private set; }
    public int Points => Kind == FPSKind.Chaser ? 10 : Kind == FPSKind.Ranged ? 20 : 40;

    const float SpawnTime = .7f;
    static readonly Collider[] buf = new Collider[32];

    int hp, strafe;
    float speed, hover, radius, cd, charge, phase, flashT, punch, spawnT, diff;
    float ChargeTime => Kind == FPSKind.Tank ? 1f : .4f;
    Renderer[] bodyR;
    Material[][] bodyM, flashM;
    int steerSide;
    Transform core;
    Renderer coreR;
    Material coreM;
    Vector3 coreScale;
    SphereCollider col;

    public static FPSEnemy Create(FPSKind kind, Vector3 pos, float diff)
    {
        var e = new GameObject(kind.ToString()).AddComponent<FPSEnemy>();
        e.Build(kind, pos, diff);
        return e;
    }

    void Build(FPSKind kind, Vector3 pos, float d)
    {
        Kind = kind; diff = d;
        var root = transform;
        var bodies = new List<Renderer>();
        switch (kind)
        {
            // Each kind uses a Sketchfab model (FPSModels) tinted to the palette; the primitive build is the fallback.
            case FPSKind.Chaser:
                hp = 2; speed = 4.6f; hover = .9f; radius = .55f;
                if (FPSModels.Spawn("chaser_robot", root, Vector3.zero, Vector3.one * 1.2f, true, Quaternion.identity, FPSPal.Accent, bodies) == null)
                {
                    var pivot = new GameObject("Pivot").transform;
                    pivot.SetParent(root, false);
                    pivot.localRotation = Quaternion.Euler(90f, 0f, 0f);   // apex points forward (+Z)
                    bodies.Add(Meshes.ConeObj(new Vector3(0f, -.6f, 0f), .45f, 1.2f, FPSPal.Accent, pivot).GetComponent<Renderer>());
                }
                core = G.Prim(PrimitiveType.Sphere, Vector3.zero, Vector3.one * .26f, FPSPal.Hot, root, false).transform;
                break;
            case FPSKind.Ranged:
                hp = 3; speed = 3.1f; hover = 1.45f; radius = .6f;
                if (FPSModels.Spawn("drone_flyer", root, Vector3.zero, Vector3.one * 1.3f, true, Quaternion.identity, FPSPal.SteelLight, bodies) == null)
                {
                    bodies.Add(G.Prim(PrimitiveType.Sphere, Vector3.zero, Vector3.one * 1.05f, FPSPal.SteelLight, root, false).GetComponent<Renderer>());
                    bodies.Add(G.Prim(PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.7f, .05f, 1.7f), FPSPal.Steel, root, false).GetComponent<Renderer>());
                }
                core = G.Prim(PrimitiveType.Sphere, new Vector3(0f, 0f, .5f), Vector3.one * .34f, FPSPal.Accent, root, false).transform;
                break;
            case FPSKind.Tank:
                hp = 8; speed = 1.9f; hover = .95f; radius = 1f;
                if (FPSModels.Spawn("tank_mech", root, Vector3.zero, Vector3.one * 1.9f, true, Quaternion.identity, FPSPal.Crate, bodies) == null)
                {
                    bodies.Add(G.Prim(PrimitiveType.Cube, Vector3.zero, new Vector3(1.6f, 1.25f, 1.6f), FPSPal.Crate, root, false).GetComponent<Renderer>());
                    bodies.Add(G.Prim(PrimitiveType.Cylinder, new Vector3(0f, .68f, 0f), new Vector3(.8f, .2f, .8f), FPSPal.Steel, root, false).GetComponent<Renderer>());
                    bodies.Add(G.Prim(PrimitiveType.Cube, new Vector3(0f, .68f, .72f), new Vector3(.24f, .24f, .9f), FPSPal.Gun, root, false).GetComponent<Renderer>());
                }
                core = G.Prim(PrimitiveType.Sphere, new Vector3(0f, -.05f, .82f), Vector3.one * .36f, FPSPal.Accent, root, false).transform;
                break;
        }

        coreR = core.GetComponent<Renderer>();
        coreM = coreR.sharedMaterial;
        coreScale = core.localScale;
        bodyR = bodies.ToArray();
        bodyM = new Material[bodyR.Length][];
        flashM = new Material[bodyR.Length][];
        for (int i = 0; i < bodyR.Length; i++)
        {
            bodyM[i] = bodyR[i].sharedMaterials;
            flashM[i] = new Material[bodyM[i].Length];
            for (int j = 0; j < flashM[i].Length; j++) flashM[i][j] = FPSFx.WhiteMat;
        }

        col = gameObject.AddComponent<SphereCollider>();
        col.radius = radius;
        col.enabled = false;                      // enabled once the spawn-in finishes
        speed *= diff;
        cd = Random.Range(.8f, 2f);
        phase = Random.value * 6f;
        strafe = Random.value < .5f ? 1 : -1;
        steerSide = strafe;
        spawnT = SpawnTime;
        transform.position = new Vector3(pos.x, hover, pos.z);
        transform.localScale = Vector3.zero;
    }

    /// Returns true when this hit killed the enemy.
    public bool TakeHit(Vector3 point)
    {
        hp--;
        flashT = .07f; punch = .5f;
        SetFlash(true);
        FPSFx.Burst(point, FPSFx.Tint.Hot, 4, 3f, .06f, .22f);
        if (hp > 0)
        {
            FPSAudio.Play(FPSSound.Hit, .5f, .08f);
            return false;
        }
        Die();
        return true;
    }

    void Die()
    {
        enabled = false;
        var p = transform.position;
        FPSGame.I.OnKilled(this);
        FPSFx.Burst(p, FPSFx.Tint.Accent, Kind == FPSKind.Tank ? 34 : 16, 8f, .15f, .7f);
        FPSFx.Burst(p, FPSFx.Tint.Hot, 8, 5f, .08f, .4f);
        FPSFx.Ring(p, FPSPal.Hot, Kind == FPSKind.Tank ? 4.5f : 2.6f, .35f);
        Destroy(gameObject);
    }

    void Update()
    {
        var game = FPSGame.I;
        float dt = Time.deltaTime;

        if (spawnT > 0f)
        {
            spawnT -= dt;
            float k = 1f - Mathf.Clamp01(spawnT / SpawnTime);
            transform.localScale = Vector3.one * Mathf.Max(.01f, EaseOutBack(k));
            if (spawnT <= 0f) { transform.localScale = Vector3.one; col.enabled = true; }
            return;
        }

        if (flashT > 0f)
        {
            flashT -= dt;
            if (flashT <= 0f) SetFlash(false);
        }
        punch = Mathf.MoveTowards(punch, 0f, dt * 5f);
        transform.localScale = Vector3.one * (1f + punch * .2f);
        cd -= dt;

        if (!game.Live)
        {
            return;
        }

        var p = transform.position;
        var eye = game.Eye;
        var to = new Vector3(eye.x - p.x, 0f, eye.z - p.z);
        float dist = to.magnitude;
        if (dist > .01f)
        {
            to /= dist;
            transform.rotation = Quaternion.LookRotation(to, Vector3.up);
        }
        else to = Vector3.forward;

        var side = new Vector3(-to.z, 0f, to.x) * strafe;
        phase += dt * 3f;

        Vector3 desired;
        switch (Kind)
        {
            case FPSKind.Chaser:
                desired = (to + side * (.45f * Mathf.Sin(phase))).normalized * speed;
                if (dist < 1.3f)
                {
                    desired = Vector3.zero;
                    if (cd <= 0f) { cd = .9f; game.Damage(12f); punch = 1f; }
                }
                break;
            case FPSKind.Ranged:
                desired = dist > 10f ? to * speed : side * speed * .8f + to * (dist < 6f ? -speed * .5f : speed * .1f);
                break;
            default:
                desired = dist > 11f ? to * speed : side * .35f;
                break;
        }

        Slide(ref p, desired * dt);
        p.y = Kind == FPSKind.Tank ? hover : hover + Mathf.Sin(phase) * .2f;
        transform.position = p;

        if (Kind != FPSKind.Chaser)
        {
            if (cd <= 0f && dist < 32f)
            {
                // Line of sight from just in front of the body so our own collider never blocks the check.
                var start = p + to * (radius + .1f);
                bool los = !Physics.Linecast(start, eye, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider == game.PlayerCollider;
                if (los)
                {
                    charge += dt;
                    if (charge >= ChargeTime) { charge = 0f; Fire(eye, game, dist); }
                }
                else charge = 0f;
            }
            else charge = 0f;
        }

        // Telegraph: the core swells and flickers white while charging.
        if (charge > 0f)
        {
            core.localScale = coreScale * (1f + charge / ChargeTime * .8f);
            coreR.sharedMaterial = Mathf.Sin(charge * 36f) > 0f ? FPSFx.WhiteMat : coreM;
        }
        else
        {
            core.localScale = coreScale;
            if (coreR.sharedMaterial != coreM) coreR.sharedMaterial = coreM;
        }
    }

    void Fire(Vector3 eye, FPSGame game, float dist)
    {
        var from = core.position;
        if (Kind == FPSKind.Tank)
        {
            bool miss = Random.value < Mathf.Min(.5f, dist / 50f + .15f);
            var end = miss ? eye + Random.insideUnitSphere * 1.6f : eye + Vector3.down * .2f;
            FPSFx.Tracer(from, end, FPSPal.Accent, .09f, .16f);
            FPSFx.Burst(from, FPSFx.Tint.Hot, 6, 3f, .1f, .3f);
            FPSAudio.Play(FPSSound.TankShot, .9f, .03f);
            punch = 1f;
            cd = Mathf.Max(2.2f, 3.4f - game.Wave * .08f) / diff;
            if (!miss) game.Damage(15f);
        }
        else
        {
            bool miss = Random.value < Mathf.Min(.6f, dist / 40f + .25f);
            var end = miss ? eye + Random.insideUnitSphere * 1.2f : eye + Vector3.down * .2f;
            FPSFx.Tracer(from, end, FPSPal.Accent, .03f, .09f);
            FPSAudio.Play(FPSSound.EnemyShot, .45f, .05f);
            cd = Mathf.Max(.8f, 2.1f - game.Wave * .1f) / diff + Random.value * .6f;
            if (!miss) game.Damage(6f);
        }
    }

    /// Moves toward the desired step and steers around anything in the way. If the straight step is blocked it tries
    /// 45 and then 90 degrees to either side, so enemies round cover corners instead of pushing into them.
    void Slide(ref Vector3 p, Vector3 move)
    {
        var flat = new Vector3(move.x, 0f, move.z);
        float len = flat.magnitude;
        if (len < 1e-5f) return;
        var dir = flat / len;
        if (TryStep(ref p, dir * len)) return;
        for (int k = 0; k < 4; k++)
        {
            float side = (k & 1) == 0 ? steerSide : -steerSide;
            float ang = (k < 2 ? 45f : 90f) * side;
            if (TryStep(ref p, Quaternion.Euler(0f, ang, 0f) * dir * len)) return;
        }
        // Boxed in: try the other side first next time, and sometimes flip the strafe.
        steerSide = -steerSide;
        if (Random.value < .3f) strafe = -strafe;
    }

    bool TryStep(ref Vector3 p, Vector3 d)
    {
        var next = new Vector3(p.x + d.x, p.y, p.z + d.z);
        if (Blocked(next)) return false;
        p = next;
        return true;
    }

    bool Blocked(Vector3 at)
    {
        int n = Physics.OverlapSphereNonAlloc(new Vector3(at.x, 1.2f, at.z), .8f, buf, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = buf[i];
            if (c == col || c is CharacterController || c.GetComponent<FPSEnemy>() != null) continue;
            return true;
        }
        return false;
    }

    void SetFlash(bool on)
    {
        for (int i = 0; i < bodyR.Length; i++) bodyR[i].sharedMaterials = on ? flashM[i] : bodyM[i];
    }

    static float EaseOutBack(float k)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float m = k - 1f;
        return 1f + c3 * m * m * m + c1 * m * m;
    }
}
