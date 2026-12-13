using UnityEngine;

/// <summary>
/// Root of a character's following particles (Aura_&lt;skin id&gt;, built by CharacterAuraBuilder). It arrives as the skin's
/// attachedParticles - under the runner in a run, under the shop's holder in the showroom - and its child systems play by
/// themselves. In a run it stops emitting while the runner is dead (the character is hidden then), and starts again on restart.
/// </summary>
public class CharacterAura : MonoBehaviour
{
    ParticleSystem[] systems;
    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests): emits like a run
    bool emitting = true;

    [Tooltip("Emission-over-time multiplier when not on a runner (the shop): standing still, nothing is laid by distance.")]
    public float showroomBoost = 2.2f;

    void Awake()
    {
        systems = GetComponentsInChildren<ParticleSystem>(true);
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner != null) return;
        standIn = GetComponentInParent<RunStandIn>();
        if (standIn != null) return;
        foreach (ParticleSystem ps in systems)
        {
            var em = ps.emission;
            em.rateOverTimeMultiplier *= showroomBoost;
        }
    }

    void Update()
    {
        if (runner == null && standIn == null) return;
        bool want = runner != null ? !runner.IsGameOver : !standIn.IsGameOver;
        if (want == emitting) return;
        emitting = want;
        foreach (ParticleSystem ps in systems)
        {
            if (ps == null) continue;
            var em = ps.emission;
            em.enabled = want;
        }
    }
}
