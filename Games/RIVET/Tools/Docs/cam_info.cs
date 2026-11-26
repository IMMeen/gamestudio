// Prints the game camera's position and FOV and the named object's position (Temp/caminfo.txt holds the name).
var n = System.IO.File.ReadAllText("Temp/caminfo.txt").Trim();
var cam = UnityEngine.Camera.main;
var go = UnityEngine.GameObject.Find(n);
return $"cam {cam.transform.position} rot {cam.transform.eulerAngles} fov {cam.fieldOfView} aspect {cam.aspect} | {n} {(go ? go.transform.position.ToString() : "none")}";
