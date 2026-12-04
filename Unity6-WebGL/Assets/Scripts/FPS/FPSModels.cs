using System.Collections.Generic;
using UnityEngine;

/// Sketchfab models in Resources/Models (imported by glTFast). Spawn returns null when a model is missing, so every
/// caller keeps its procedural mesh and a bad import can never break the game.
public static class FPSModels
{
    static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

    static GameObject Load(string name)
    {
        if (!prefabs.TryGetValue(name, out var p))
        {
            p = Resources.Load<GameObject>("Models/" + name);
            prefabs[name] = p;
        }
        return p;
    }

    /// Instantiates a model under parent at pos. Its bounds are centred on the returned root and fitted into fit
    /// (uniform scale when keepAspect, otherwise stretched to the box). orient turns the model so its front is +Z.
    /// Every renderer is given one solid tint material and added to renders. Colliders from the import are removed.
    public static Transform Spawn(string name, Transform parent, Vector3 pos, Vector3 fit, bool keepAspect,
                                  Quaternion orient, Color tint, List<Renderer> renders)
    {
        var prefab = Load(name);
        if (prefab == null) return null;

        // Measure at the world origin, so the bounds are in model space.
        var inst = Object.Instantiate(prefab);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = orient;
        inst.transform.localScale = Vector3.one;
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        var rs = inst.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Object.Destroy(inst); return null; }

        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        var ext = new Vector3(Mathf.Max(b.size.x, 1e-4f), Mathf.Max(b.size.y, 1e-4f), Mathf.Max(b.size.z, 1e-4f));
        Vector3 scale = keepAspect
            ? Vector3.one * Mathf.Min(fit.x / ext.x, fit.y / ext.y, fit.z / ext.z)
            : new Vector3(fit.x / ext.x, fit.y / ext.y, fit.z / ext.z);

        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.identity;
        root.localScale = scale;

        inst.transform.SetParent(root, false);
        inst.transform.localPosition = -b.center;
        inst.transform.localRotation = orient;
        inst.transform.localScale = Vector3.one;

        var mat = G.Mat(tint);
        foreach (var r in rs)
        {
            var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < arr.Length; i++) arr[i] = mat;
            r.sharedMaterials = arr;
            renders?.Add(r);
        }
        return root;
    }
}
