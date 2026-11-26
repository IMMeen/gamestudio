// Dumps the first Flinger model's bone rotations (debug).
var t = UnityEngine.GameObject.Find("Flinger").transform.Find("Model");
var sb = new System.Text.StringBuilder();
sb.Append($"model local euler {t.localEulerAngles} scale {t.localScale}; root euler {t.parent.localEulerAngles} scale {t.parent.localScale}\n");
foreach (var tr in t.GetComponentsInChildren<UnityEngine.Transform>())
    if (tr.name is "Root" or "Chassis" or "Turret" or "Head" or "SlingUpper" or "Wheel.L0")
        sb.Append($"{tr.name}: local euler {tr.localEulerAngles} pos {tr.localPosition} world euler {tr.eulerAngles}\n");
return sb.ToString();
