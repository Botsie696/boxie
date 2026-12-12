#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Editor-only checks for EndlessGapProbe (2026-12-11, user: "in endless mode around 60 there is a small gap, the player
/// always dies, usually the first endless run"). Reads the laid track; changes nothing.
///   - JOIN: a leg's first cube must sit one cube along the previous leg's heading + one along its own from the previous
///     leg's last cube (the diagonal riser AppendSegment lays). Anything else is a gap / step in the track.
///   - PLACE: the cubes of the runner's leg and the next two must stand where they were laid (an animation or a pool that
///     left one elsewhere would read as a gap), be active and keep an enabled collider.
/// </summary>
public partial class DynamicPathGenerator
{
    public string DebugLegInfo(int idx)
    {
        if (idx < 0 || idx >= allSegments.Count) return "leg #" + idx + " (none)";
        Segment s = allSegments[idx];
        var sb = new StringBuilder();
        sb.Append("leg #").Append(idx).Append(" serial ").Append(s.serial).Append(" len ").Append(s.cubes.Count)
          .Append(" dir ").Append(s.direction.ToString("F0"));
        if (s.boost) sb.Append(" boost").Append(s.boostLeg);
        if (s.portalRole != 0) sb.Append(" portalRole").Append(s.portalRole);
        if (s.slowMo) sb.Append(s.slowMoExit ? " slowMoExit" : " slowMo").Append(s.slowMoLeg);
        if (s.oneSide) sb.Append(" oneSide");
        if (s.rotate312) sb.Append(" twist");
        if (s.obstacleChain312) sb.Append(" chain2");
        if (s.forkLeg) sb.Append(" fork");
        if (s.forkAlt != null) sb.Append(" (has alt)");
        if (s.decoyCubes != null) sb.Append(" decoy");
        if (s.archObjects != null) sb.Append(" bridge");
        return sb.ToString();
    }

    /// <summary>Checks every join from two legs behind the runner to the end of the laid track, and the cubes of the
    /// runner's leg and the next two. New problems (keyed so each is told once) are appended to sb.</summary>
    public int DebugCheckTrack(StringBuilder sb, HashSet<string> seen)
    {
        int bad = 0;
        float cs = cubeSize;
        int from = Mathf.Max(1, currentPlayerSegmentIdx - 2);
        for (int i = from; i < allSegments.Count; i++)
        {
            Segment a = allSegments[i - 1], b = allSegments[i];
            if (a.cubes.Count == 0 || b.cubes.Count == 0) { Tell("empty", i, "a leg with no cubes"); continue; }
            Vector3 aLast = a.startPosition + a.direction * cs * (a.cubes.Count - 1);
            Vector3 expect = aLast + a.direction * cs + b.direction * cs;
            float off = (b.startPosition - expect).magnitude / cs;
            if (off > 0.05f) Tell("join", i, "JOIN off by " + off.ToString("F2") + " cubes: laid at " + b.startPosition.ToString("F2") + ", the riser says " + expect.ToString("F2"));
            if (b.serial != a.serial + 1) Tell("serial", i, "serial jump " + a.serial + " -> " + b.serial);
            if (Vector3.Dot(a.direction, b.direction) > 0.5f) Tell("straight", i, "same heading as the leg before (no turn)");
            if (Vector3.Dot(a.direction, b.direction) < -0.5f) Tell("reverse", i, "REVERSED: runs back over the leg before (its first cube is that leg's last)");
        }
        for (int i = Mathf.Max(0, currentPlayerSegmentIdx); i <= Mathf.Min(allSegments.Count - 1, currentPlayerSegmentIdx + 2); i++)
        {
            Segment s = allSegments[i];
            for (int c = 0; c < s.cubes.Count; c++)
            {
                GameObject g = s.cubes[c];
                if (g == null) { Tell("null" + c, i, "cube " + c + " DESTROYED"); continue; }
                if (!g.activeInHierarchy) Tell("off" + c, i, "cube " + c + " INACTIVE");
                var col = g.GetComponent<Collider>();
                if (col == null || !col.enabled) Tell("col" + c, i, "cube " + c + " collider " + (col == null ? "MISSING" : "OFF"));
                Vector3 want = s.startPosition + s.direction * cs * c;
                float d = (g.transform.position - want).magnitude / cs;
                if (d > 0.1f && i <= currentPlayerSegmentIdx + 1) Tell("pos" + c, i, "cube " + c + " MOVED " + d.ToString("F2") + " cubes (at " + g.transform.position.ToString("F2") + ", laid " + want.ToString("F2") + ")");
            }
        }
        return bad;

        void Tell(string what, int idx, string msg)
        {
            string key = allSegments[idx].serial + ":" + what;
            if (!seen.Add(key)) return;
            bad++;
            sb.Append("[GapProbe] ").Append(msg).Append(" | ").Append(DebugLegInfo(idx)).Append(" | before: ").Append(DebugLegInfo(idx - 1))
              .Append(" | runner on #").Append(currentPlayerSegmentIdx).Append('\n');
        }
    }
}
#endif
