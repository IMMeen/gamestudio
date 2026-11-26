// Close-up of the GameObject named in Temp/closeup.txt ("name yawDeg dist fov [heightOffset]"), nearest to the view's
// centre, through a temporary camera (the game camera is switched off; run with "off" to remove it and switch it back).
var parts = System.IO.File.ReadAllText("Temp/closeup.txt").Trim().Split(' ');
var main = UnityEngine.GameObject.FindWithTag("MainCamera");
var old = UnityEngine.GameObject.Find("Closeup Cam");
if (parts[0] == "off") { if (old) UnityEngine.Object.DestroyImmediate(old); foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Camera>()) if (c.gameObject.CompareTag("MainCamera")) c.enabled = true; return "off"; }
var mainCam = main.GetComponent<UnityEngine.Camera>();
UnityEngine.Transform best = null; float bd = 1e9f;
var ctr = mainCam.transform.position;
foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.Transform>(UnityEngine.FindObjectsSortMode.None))
    if (t.name == parts[0]) { float d = UnityEngine.Mathf.Abs(t.position.x - ctr.x); if (d < bd) { bd = d; best = t; } }
if (!best) return "not found";
float yaw = float.Parse(parts[1]), dist = float.Parse(parts[2]), fov = float.Parse(parts[3]), up = parts.Length > 4 ? float.Parse(parts[4]) : 0.25f;
var cam = old ? old.GetComponent<UnityEngine.Camera>() : new UnityEngine.GameObject("Closeup Cam").AddComponent<UnityEngine.Camera>();
if (!old) { cam.CopyFrom(mainCam); var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true; }
var target = best.position + new UnityEngine.Vector3(0, up, 0);
cam.transform.position = target + UnityEngine.Quaternion.Euler(8, yaw, 0) * new UnityEngine.Vector3(0, 0, -dist);
cam.transform.LookAt(target);
cam.fieldOfView = fov; cam.aspect = 16f / 9f;
mainCam.enabled = false;
return $"{best.name} at {best.position}";
