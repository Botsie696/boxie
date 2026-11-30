#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;

/// <summary>
/// DEV ONLY (editor + development builds; compiled out of release). Scene 3.11 meta / skill test menu.
/// Open: F3, or tap the top-RIGHT corner 3 times quickly. Actions:
///   clock +1 hour / +1 day / +1 week, clock back 1 day (anti-cheat test), clear the offset
///   complete a mission, show the daily card, show / trigger the soft prompt, open the Hub
///   reset the meta save, reset the skill profile, force a tier (-2..+2) and a mercy step (0..2)
///   fire a test notification (10 s; leave the app), log the notification plan
/// </summary>
public class DevMenu311 : MonoBehaviour
{
    bool open;
    int taps;
    float tapAt;
    Rect win = new Rect(20, 120, 560, 980);
    float forceTier;
    int forceMercy;
    string status = "";

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F3)) open = !open;
        if (Input.GetMouseButtonDown(0) && Input.mousePosition.x > Screen.width * 0.88f && Input.mousePosition.y > Screen.height * 0.88f)
        {
            taps = Time.unscaledTime - tapAt < 0.5f ? taps + 1 : 1;
            tapAt = Time.unscaledTime;
            if (taps >= 3) { open = !open; taps = 0; }
        }
    }

    void OnGUI()
    {
        if (!open) return;
        float s = Mathf.Max(1f, Screen.height / 1100f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        win = GUI.Window(311, win, Draw, "3.11 DEV");
    }

    void Draw(int id)
    {
        var skill = SkillProfile311.Instance;
        if (skill != null)
        {
            GUILayout.Space(8);
            GUILayout.Label("skill: rating " + skill.Model.S.rating.ToString("0") + "  tier " + skill.Model.Tier.ToString("0.00") +
                            "  applied CP" + skill.AppliedCheckpoint + " " + skill.AppliedTier.ToString("0.00") + " mercy " + skill.AppliedMercy);
            GUILayout.Label("force tier " + forceTier.ToString("+0.0;-0.0") + "  mercy " + forceMercy);
            forceTier = Mathf.Round(GUILayout.HorizontalSlider(forceTier, -2f, 2f) * 2f) / 2f;
            GUILayout.BeginHorizontal();
            for (int m = 0; m <= 2; m++) if (GUILayout.Button("mercy " + m)) forceMercy = m;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("apply tier/mercy")) { skill.ForceTier(forceTier, forceMercy); status = "applied: the next run / level uses it"; }
            if (GUILayout.Button("reset skill profile")) { skill.ResetProfile(); status = "skill reset"; }
            GUILayout.EndHorizontal();
        }
        GUILayout.Label(status);
        if (GUILayout.Button("close")) open = false;
        GUI.DragWindow();
    }
}
#endif
