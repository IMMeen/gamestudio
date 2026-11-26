var kit = new Rivet.Game.PropKit(UnityEngine.Resources.Load<UnityEngine.GameObject>("RivetCity/CityKit2"));
var sb = new System.Text.StringBuilder();
System.Collections.Generic.List<UnityEngine.Vector2> Rdp(System.Collections.Generic.List<UnityEngine.Vector2> p, float tol)
{
    if (p.Count < 3) return new System.Collections.Generic.List<UnityEngine.Vector2>(p);
    int idx = -1; float md = 0; var a = p[0]; var b = p[p.Count - 1]; var ab = b - a;
    for (int i = 1; i < p.Count - 1; i++) { float d = UnityEngine.Mathf.Abs(ab.x * (p[i].y - a.y) - ab.y * (p[i].x - a.x)) / ab.magnitude; if (d > md) { md = d; idx = i; } }
    if (md <= tol) return new System.Collections.Generic.List<UnityEngine.Vector2> { a, b };
    var l = Rdp(p.GetRange(0, idx + 1), tol); var r = Rdp(p.GetRange(idx, p.Count - idx), tol);
    l.RemoveAt(l.Count - 1); l.AddRange(r); return l;
}
foreach (var kv in new[] { ("car", "Veh_Sedan"), ("van", "Veh_Van"), ("bus", "Veh_CityBus") })
{
    var holder = new UnityEngine.GameObject("h");
    var go = kit.Spawn(kv.Item2, holder.transform, UnityEngine.Vector3.zero);
    var r = Rivet.Game.VehicleSilhouette.Measure(go);
    var top = new System.Collections.Generic.List<UnityEngine.Vector2>(); var bot = new System.Collections.Generic.List<UnityEngine.Vector2>();
    for (int i = 0; i < r.hi.Length; i++)
    {
        if (float.IsNaN(r.hi[i])) continue;
        float x = r.x0 + (i + 0.5f) * Rivet.Game.VehicleSilhouette.Bin;
        top.Add(new UnityEngine.Vector2(x, r.hi[i])); bot.Add(new UnityEngine.Vector2(x, r.lo[i]));
    }
    var t = Rdp(top, 2.5f); var b = Rdp(bot, 2.5f); b.Reverse();
    // extend the ends to the model's true extent, close the outline: top left->right, then bottom right->left
    var pts = new System.Collections.Generic.List<UnityEngine.Vector2>(); pts.AddRange(t); pts.AddRange(b);
    sb.Append($"            \"{kv.Item1}\" => new Vector2[] {{ ");
    sb.Append(string.Join(", ", pts.ConvertAll(p => $"new({UnityEngine.Mathf.Round(p.x)}f, {UnityEngine.Mathf.Round(p.y)}f)")));
    sb.AppendLine(" },");
    UnityEngine.Object.DestroyImmediate(holder);
}
System.IO.File.WriteAllText("Temp/profiles.txt", sb.ToString());
return "ok";
