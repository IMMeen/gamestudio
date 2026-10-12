// Removes the screenshot folder through the AssetDatabase, so Unity drops the files and their .meta together.
UnityEditor.AssetDatabase.Refresh();
bool had = UnityEditor.AssetDatabase.IsValidFolder("Assets/Temp");
if (had) UnityEditor.AssetDatabase.DeleteAsset("Assets/Temp");
return had ? "deleted" : "none";
