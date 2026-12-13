using CurveLevel.Quest;
using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Rescue quest fast start (2026-12-12, user: "start the game with the speed it has at 50% of the quest, start it fast,
    /// and make sure the first leg is big"). Every side quest's run now opens at the speed it used to reach halfway, then
    /// climbs to the same top speed on its last leg as before (the climb is squeezed, the end is not faster). The first
    /// straight lasts questFirstLegSeconds at that start speed, so there is a long, calm run-in before the first bend.
    /// New fields (their defaults apply to the saved quest scenes without a rebuild); called right after QuestAwake.
    /// </summary>
    public partial class CurveGame
    {
        [Header("Rescue quest fast start (12-12)")]
        [Tooltip("The run starts at the speed the quest's climb had this far through it (0.5 = its halfway speed); the last leg keeps the old top speed. 0 = the old slow start.")]
        [Range(0f, 0.9f)] public float questStartAtShare = 0.5f;
        [Tooltip("The first leg's straight lasts this many seconds at the start speed (only ever lengthens the track's own questFirstSeconds).")]
        public float questFirstLegSeconds = 4.5f;

        void QuestFastStart()
        {
            Difficulty.runLegs = CurveQuest.RunLegs;
            Difficulty.startShare = Mathf.Clamp(questStartAtShare, 0f, 0.9f);
            track.questFirstSeconds = Mathf.Max(track.questFirstSeconds, questFirstLegSeconds);
        }
    }
}
