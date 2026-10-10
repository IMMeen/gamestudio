using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // The Blender prop kit (Assets/Art/Models/Props.fbx, built by Tools/Blender/build_props.py):
    // one child per prop, spawned by name. Missing props return null so callers can fall back to primitives.
    public class PropKit
    {
        readonly Dictionary<string, GameObject> parts = new();

        public PropKit(GameObject model)
        {
            if (!model) return;
            foreach (Transform t in model.transform) parts[t.name] = t.gameObject;
        }

        public bool Has(string name) => parts.ContainsKey(name);
        public GameObject Get(string name) => parts.TryGetValue(name, out var go) ? go : null;

        public GameObject Spawn(string name, Transform parent, Vector3 localPos, Vector3? scale = null, Quaternion? rot = null)
        {
            var src = Get(name);
            if (!src) return null;
            var go = Object.Instantiate(src, parent, false);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            return go;
        }

        // Swap one named material on a renderer for a per-instance copy, so it can be tinted on its own.
        public static Material InstanceMaterial(GameObject go, string materialName)
        {
            if (!go) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && mats[i].name.StartsWith(materialName))
                    {
                        mats[i] = new Material(mats[i]);
                        r.sharedMaterials = mats;
                        return mats[i];
                    }
            }
            return null;
        }
    }
}
