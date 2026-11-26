// Saves (Temp/tut_prefs.txt missing) or restores (present) the player's seen power tutorial cards around a capture run.
var path = "Temp/tut_prefs.txt";
const string key = "rivet-tutorials-v1";
if (!System.IO.File.Exists(path))
{
    System.IO.File.WriteAllText(path, UnityEngine.PlayerPrefs.HasKey(key) ? "=" + UnityEngine.PlayerPrefs.GetString(key) : "none");
    return "saved " + System.IO.File.ReadAllText(path);
}
var v = System.IO.File.ReadAllText(path);
if (v == "none") UnityEngine.PlayerPrefs.DeleteKey(key); else UnityEngine.PlayerPrefs.SetString(key, v.Substring(1));
UnityEngine.PlayerPrefs.Save();
System.IO.File.Delete(path);
return "restored " + v;
