using CurveLevel.Quest;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Curve Level > Quest: tickets / rescues for testing the rescue quest.</summary>
static class CurveQuestMenuTools
{
    [MenuItem("Tools/Curve Level/Quest/Refill Tickets")]
    static void Refill() { CurveQuest.DebugRefill(); Debug.Log("[CurveQuest] tickets " + CurveQuest.TicketsLeft); }

    [MenuItem("Tools/Curve Level/Quest/Use All Tickets")]
    static void Empty() { while (CurveQuest.UseTicket()) { } Debug.Log("[CurveQuest] tickets " + CurveQuest.TicketsLeft); }

    [MenuItem("Tools/Curve Level/Quest/Next Reward = Character")]
    static void NextChar()
    {
        int n = CurveQuest.Rescues;
        while (n % 2 != 0) n++;
        CurveQuest.DebugSetRescues(n);
        Debug.Log("[CurveQuest] next reward: " + CurveQuest.RewardTitle(CurveQuest.NextReward));
    }

    [MenuItem("Tools/Curve Level/Quest/Reset Quest")]
    static void ResetAll() { CurveQuest.DebugResetAll(); Debug.Log("[CurveQuest] reset"); }

    [MenuItem("Tools/Curve Level/Quest/Open Curve Scene (play mode)")]
    static void OpenIt()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[CurveQuest] enter play mode in the menu first"); return; }
        CurveQuestMapNode.Open();
    }
}
