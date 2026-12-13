using System.IO;
using System.Text;
using UnityEngine;

#if UNITY_EDITOR   // test helper only: never in a player build
namespace CurveLevel
{
    /// <summary>
    /// Editor test helper (Tools > Curve Level > Camera Trace): a quest run with the bot, god mode and many extra side
    /// switches (roll there and back), at normal time, logging the camera and the runner every frame to
    /// Temp/CurveCamTrace_[scene].csv so camera shake can be measured. Never in a scene file.
    /// </summary>
    [DefaultExecutionOrder(500)]   // after both cameras
    public class CurveCamTrace : MonoBehaviour
    {
        public float seconds = 40f;
        public float extraRollEvery = 0.9f;
        CurveGame game;
        CurveRegularCamera reg;
        Camera cam;
        readonly StringBuilder sb = new StringBuilder(1 << 20);
        float t0 = -1f, nextRoll;
        bool done;
        int rolls;

        void Start()
        {
            game = FindFirstObjectByType<CurveGame>();
            if (Camera.main != null) Camera.main.aspect = 720f / 1560f;
            game.ProbeStart(true);
            game.runner.godMode = true;
            reg = game.cameraRig != null ? game.cameraRig.GetComponent<CurveRegularCamera>() : null;
            cam = game.cameraRig != null ? game.cameraRig.cam : Camera.main;
            sb.AppendLine("t,dt,camx,camy,camz,yaw,ortho,runx,runy,runz,vpx,vpy,face,logical,s,speed,weight,net,turning,roll");
        }

        void Update()
        {
            if (done || game == null || !game.runner.Alive) return;
            if (t0 < 0f) { t0 = Time.time; nextRoll = t0 + 1.5f; }
            if (Time.time >= nextRoll)
            {
                // a quick side switch and (half the time) back again, as a player dodging / grabbing
                int dir = Random.value < 0.5f ? 1 : -1;
                game.runner.QueueRaw(dir);
                if (Random.value < 0.5f) game.runner.QueueRaw(-dir);
                rolls++;
                nextRoll = Time.time + extraRollEvery * Random.Range(0.6f, 1.4f);
            }
        }

        void LateUpdate()
        {
            if (done || game == null || cam == null || t0 < 0f) return;
            Transform ct = cam.transform;
            Vector3 r = game.runner.transform.position;
            Vector3 vp = cam.WorldToViewportPoint(r);
            int rolled = game.runner.LogicalFace != game.runner.Face ? 1 : 0;
            sb.Append((Time.time - t0).ToString("F4")).Append(',').Append(Time.deltaTime.ToString("F4")).Append(',')
              .Append(ct.position.x.ToString("F4")).Append(',').Append(ct.position.y.ToString("F4")).Append(',').Append(ct.position.z.ToString("F4")).Append(',')
              .Append(ct.eulerAngles.y.ToString("F3")).Append(',').Append(cam.orthographicSize.ToString("F4")).Append(',')
              .Append(r.x.ToString("F4")).Append(',').Append(r.y.ToString("F4")).Append(',').Append(r.z.ToString("F4")).Append(',')
              .Append(vp.x.ToString("F5")).Append(',').Append(vp.y.ToString("F5")).Append(',')
              .Append(game.runner.Face).Append(',').Append(game.runner.LogicalFace).Append(',')
              .Append(game.runner.S.ToString("F3")).Append(',').Append(game.runner.Speed.ToString("F3")).Append(',')
              .Append(reg != null ? reg.Weight.ToString("F3") : "-1").Append(',')
              .Append(reg != null && reg.NetActive ? 1 : 0).Append(',').Append(reg != null && reg.Turning ? 1 : 0).Append(',')
              .Append(rolled).AppendLine();
            if (Time.time - t0 >= seconds || game.QuestFinale)
            {
                done = true;
                string path = "Temp/CurveCamTrace_" + gameObject.scene.name + ".csv";
                File.WriteAllText(path, sb.ToString());
                Debug.Log($"[CurveCamTrace] done {path} ({rolls} extra roll bursts, regular camera {(reg != null && CurveRegularCamera.Use)})");
            }
        }
    }
}
#endif
