using UnityEngine;

/// <summary>Spins a bone (Peeka's propeller) about the character's forward axis, faster with the runner's speed. Visual only.</summary>
[DisallowMultipleComponent]
public class LivelySpin : MonoBehaviour
{
    public Transform target;
    public float idleDegPerSec = 360f, runDegPerSec = 1500f, fastSpeed = 28f;

    Quaternion rest; Vector3 axis; float angle; CubeRailRunner runner; RunStandIn standIn; bool ready;

    void Awake()
    {
        if (target == null) return;
        rest = target.localRotation;
        Transform p = target.parent != null ? target.parent : transform;
        axis = p.InverseTransformDirection(transform.forward).normalized;
        ready = true;
    }

    void Start() { runner = GetComponentInParent<CubeRailRunner>(); if (runner == null) standIn = GetComponentInParent<RunStandIn>(); }

    void LateUpdate()
    {
        if (!ready) return;
        float s01 = RunFeel.Speed01(runner, standIn, fastSpeed, 0f, 0f);
        if ((runner != null && runner.IsGameOver) || (standIn != null && standIn.IsGameOver)) s01 = -1f;
        float speed = s01 < 0f ? 0f : Mathf.Lerp(idleDegPerSec, runDegPerSec, s01);
        angle = (angle + speed * Time.deltaTime) % 360f;
        target.localRotation = Quaternion.AngleAxis(angle, axis) * rest;
    }
}
