// Sets Time.timeScale from Temp/fl_ts.txt (0 freezes a still).
UnityEngine.Time.timeScale = float.Parse(System.IO.File.ReadAllText("Temp/fl_ts.txt").Trim());
return UnityEngine.Time.timeScale;
