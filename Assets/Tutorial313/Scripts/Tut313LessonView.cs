using UnityEngine;

/// <summary>
/// Scene 3.13 tutorial: the lessons are watched from the camera's OTHER standard diagonal (heading - isoYawOffset
/// instead of + isoYawOffset; one of the rig's own four candidate yaws, so nothing new). From there the faces the
/// first lessons need (the right side of the beam - the tutorial's first turn is to the right) face the camera,
/// instead of being the hidden back of the beam. Sits on the Tut313Buddy object in the scene; runs its Start after
/// TutorialManager.Awake (which pins the tutorial yaw) and before the generator's Start (-100) lays the track and the
/// camera makes its first plan (a component added at run time would start too late). Removes itself.
/// </summary>
[DefaultExecutionOrder(-500)]
public class Tut313LessonView : MonoBehaviour
{
    void Start()
    {
        var gen = FindFirstObjectByType<DynamicPathGenerator>();
        var rig = FindFirstObjectByType<CameraParentRotator>();
        var guide = GetComponent<Tut313Buddy>();
        bool on = guide == null || guide.lessonViewFromRight;
        if (on && TutorialManager.Running && gen != null && gen.tutorialViewYaw >= 0f && gen.firstCube != null)
        {
            // TutorialManager's own heading maths, the offset the other way round
            Vector3 h = gen.firstCube.forward;
            h.y = 0f;
            if (h.sqrMagnitude < 0.01f) h = Vector3.forward;
            float headingYaw = Mathf.Round(Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg / 90f) * 90f;
            float offset = rig != null ? rig.isoYawOffset : 45f;
            float before = gen.tutorialViewYaw;
            gen.tutorialViewYaw = Mathf.Repeat(headingYaw - offset, 360f);
            Debug.Log("[Tut313] lesson camera yaw " + before.ToString("F0") + " -> " + gen.tutorialViewYaw.ToString("F0"));
        }
        Destroy(this);
    }
}
