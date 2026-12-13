using System.Collections.Generic;
using CurveLevel.Quest;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// Rescue quest: the gold cage on the finale's entry arm, round the beam, with the prize inside (a shop character, a giant
    /// coin or a giant diamond), a sky beacon that shows where it is from far away, a "HELP!" sign. The runner smashing it:
    /// the bars burst outward in slow motion, a white flash, sun rays; the friend jumps out in an arc (squash + stretch, a
    /// spin) and lands BESIDE the runner on the sky face, then runs the spiral lap with it, hopping. Coin / diamond prizes
    /// burst into a fountain instead. CurveGame drives the timing; everything here is looks.
    /// </summary>
    public class CurveCage : MonoBehaviour
    {
        CurveTrack track;
        CurveRunner runner;
        CurveQuest.Reward reward;
        Material cageMat;

        Vector3 axisPos, up, fwd, right;
        readonly List<Transform> bars = new List<Transform>();
        Vector3[] barVel, barAxis;
        float[] barSpin;
        Transform cageRoot, prize, beacon, halo, rays, flash, helpRoot;
        TextMeshPro help;
        GameObject friend;
        Transform mystery;   // a new friend hides behind a glowing "?" until the bars break
        Mesh barMesh, lockMesh;
        readonly List<Transform> burst = new List<Transform>();
        readonly List<Vector3> burstVel = new List<Vector3>();

        public bool Broken { get; private set; }
        public bool Landed { get; private set; }
        public bool IsCharacter => reward.IsCharacter;
        public GameObject Friend => friend;
        /// <summary>Where the runner's front meets the bars (track distance).</summary>
        public float HitS => track.CageS - HalfLength - 0.35f;

        const float HalfWidth = 0.98f, HalfLength = 0.98f, Bottom = -0.85f, Top = 2.05f;
        const float FriendScale = 0.95f;   // the display copy is fitted to one cube across (hats and brims included): about the runner's size
        const float JumpSeconds = 0.42f;   // out of the cage and beside the runner fast: the lap is a sprint

        float brokenReal = -10f, t;
        Vector3 jumpFrom;
        float friendS, hopPhase;
        int side = 1;

        public static CurveCage Create(CurveTrack track, CurveRunner runner, CurveQuest.Reward reward, TMP_FontAsset font)
        {
            var go = new GameObject("Cage");
            go.transform.SetParent(track.FinaleRoot != null ? track.FinaleRoot : track.transform, false);
            var c = go.AddComponent<CurveCage>();
            c.track = track;
            c.runner = runner;
            c.reward = reward;
            c.cageMat = track.cageMaterial;
            c.Build(font);
            return c;
        }

        void Build(TMP_FontAsset font)
        {
            track.Eval(track.CageS, out axisPos, out Quaternion rot);
            up = rot * Faces.Normal(track.FinaleFace);
            fwd = rot * Vector3.forward;
            right = Vector3.Cross(up, fwd);
            transform.SetPositionAndRotation(axisPos, Quaternion.LookRotation(fwd, up));

            cageRoot = new GameObject("Bars").transform;
            cageRoot.SetParent(transform, false);
            barMesh = CurveMeshes.Box(new Color(1f, 0.74f, 0.2f, 0.55f));
            lockMesh = CurveMeshes.Box(new Color(1f, 0.86f, 0.4f, 0.9f));

            float h = Top - Bottom, ym = (Top + Bottom) * 0.5f;
            // corner posts
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Bar(new Vector3(sx * HalfWidth, ym, sz * HalfLength), new Vector3(0.15f, h, 0.15f));
            // side walls (along the track): 3 bars each
            for (int sx = -1; sx <= 1; sx += 2)
                for (int i = 1; i <= 3; i++)
                    Bar(new Vector3(sx * HalfWidth, ym, -HalfLength + i * HalfLength * 0.5f), new Vector3(0.08f, h, 0.08f));
            // front + back: the beam passes through, so bars beside it and above it only
            for (int sz = -1; sz <= 1; sz += 2)
            {
                for (int sx = -1; sx <= 1; sx += 2)
                    Bar(new Vector3(sx * 0.7f, ym, sz * HalfLength), new Vector3(0.08f, h, 0.08f));
                Bar(new Vector3(0f, (Top + 0.62f) * 0.5f, sz * HalfLength), new Vector3(0.08f, Top - 0.62f, 0.08f));
                Bar(new Vector3(0f, 0.62f, sz * HalfLength), new Vector3(HalfWidth * 2f, 0.1f, 0.1f));
            }
            // frames: bottom, middle, top + a roof
            foreach (float y in new[] { Bottom, 1.0f, Top })
            {
                Bar(new Vector3(0f, y, -HalfLength), new Vector3(HalfWidth * 2f + 0.12f, 0.12f, 0.12f));
                Bar(new Vector3(0f, y, HalfLength), new Vector3(HalfWidth * 2f + 0.12f, 0.12f, 0.12f));
                Bar(new Vector3(-HalfWidth, y, 0f), new Vector3(0.12f, 0.12f, HalfLength * 2f));
                Bar(new Vector3(HalfWidth, y, 0f), new Vector3(0.12f, 0.12f, HalfLength * 2f));
            }
            Bar(new Vector3(0f, Top + 0.1f, 0f), new Vector3(HalfWidth * 2f + 0.2f, 0.1f, HalfLength * 2f + 0.2f));
            Bar(new Vector3(0f, Top + 0.32f, 0f), new Vector3(0.5f, 0.36f, 0.5f));   // the roof knob
            // the padlock, on the face the runner comes from
            Bar(new Vector3(0f, 1.05f, -HalfLength - 0.1f), new Vector3(0.46f, 0.4f, 0.14f), lockMesh);
            Bar(new Vector3(-0.14f, 1.36f, -HalfLength - 0.1f), new Vector3(0.07f, 0.26f, 0.07f), lockMesh);
            Bar(new Vector3(0.14f, 1.36f, -HalfLength - 0.1f), new Vector3(0.07f, 0.26f, 0.07f), lockMesh);
            Bar(new Vector3(0f, 1.49f, -HalfLength - 0.1f), new Vector3(0.35f, 0.07f, 0.07f), lockMesh);
            barVel = new Vector3[bars.Count];
            barAxis = new Vector3[bars.Count];
            barSpin = new float[bars.Count];

            // the prize
            prize = new GameObject("Prize").transform;
            prize.SetParent(transform, false);
            prize.localPosition = new Vector3(0f, track.halfWidth, 0.05f);
            if (reward.kind == CurveQuest.Kind.Character)
            {
                friend = CurveQuestHost.SpawnCharacter != null ? CurveQuestHost.SpawnCharacter(reward.skinId) : null;
                if (friend == null) friend = FallbackFriend();
                friend.transform.SetParent(prize, false);
                friend.transform.localPosition = Vector3.zero;
                friend.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // faces the runner coming
                friend.transform.localScale = Vector3.one * FriendScale;
                friend.AddComponent<ShadeUpPin>();   // shades by its own up (the cage may stand on a side face)
                if (reward.IsCharacter)
                {
                    friend.SetActive(false);
                    mystery = new GameObject("Mystery", typeof(RectTransform)).transform;
                    mystery.SetParent(prize, false);
                    mystery.localPosition = new Vector3(0f, 0.75f, 0f);
                    var mark = mystery.gameObject.AddComponent<TextMeshPro>();
                    if (font != null) mark.font = font;
                    mark.text = "?";
                    mark.fontSize = 26f;
                    mark.alignment = TextAlignmentOptions.Center;
                    mark.color = new Color(1f, 0.92f, 1f, 1f);
                    if (mark.gameObject.activeInHierarchy) mark.outlineWidth = 0.3f;
                    mark.outlineColor = new Color32(90, 30, 150, 255);
                    mark.textWrappingMode = TextWrappingModes.NoWrap;
                    ((RectTransform)mystery).sizeDelta = new Vector2(3f, 3f);
                    var orb = track.GlowQuad(mystery, "mystery_glow", 0, new Color(0.85f, 0.5f, 1f, 0.8f), 3.2f, 0.5f);
                    orb.localPosition = new Vector3(0f, 0f, 0.05f);
                }
            }
            else
            {
                var big = new GameObject(reward.kind == CurveQuest.Kind.Coins ? "BigCoin" : "BigGem");
                big.transform.SetParent(prize, false);
                big.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                var mf = big.AddComponent<MeshFilter>();
                var mr = big.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (reward.kind == CurveQuest.Kind.Coins && track.coinMesh != null)
                {
                    mf.sharedMesh = track.coinMesh;
                    mr.sharedMaterials = track.coinMaterials;
                    Vector3 sz = track.coinMesh.bounds.size;
                    big.transform.localScale = Vector3.one * (1.25f / Mathf.Max(0.0001f, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z))));
                }
                else
                {
                    mf.sharedMesh = track.GemMesh;
                    mr.sharedMaterial = track.gemMaterial;
                    big.transform.localScale = Vector3.one * 1.3f;
                }
            }

            // looks: the beacon (seen from far), a soft halo, rays + flash for the break
            beacon = track.GlowQuad(transform, "beacon", 2, new Color(1f, 0.72f, 0.4f, 0.55f), 1f, 0.6f);
            beacon.localScale = new Vector3(3.2f, 60f, 1f);
            beacon.localPosition = new Vector3(0f, 30f + Bottom, 0f);
            halo = track.GlowQuad(transform, "cage_halo", 0, new Color(1f, 0.6f, 0.35f, 0.7f), 7.5f, 0.5f);
            halo.localPosition = new Vector3(0f, 0.6f, 0f);
            rays = track.GlowQuad(transform, "rays", 3, new Color(1f, 0.85f, 0.5f, 0.9f), 1f, 0.5f);
            rays.gameObject.SetActive(false);
            flash = track.GlowQuad(transform, "flash", 0, new Color(1.6f, 1.4f, 1.3f, 1f), 1f, 0.35f);
            flash.gameObject.SetActive(false);

            // the sign
            helpRoot = new GameObject("Help", typeof(RectTransform)).transform;
            helpRoot.SetParent(transform, false);
            helpRoot.localPosition = new Vector3(0f, Top + 1.25f, 0f);
            help = helpRoot.gameObject.AddComponent<TextMeshPro>();
            if (font != null) help.font = font;
            help.text = reward.kind == CurveQuest.Kind.Character ? "HELP!" : "OPEN ME!";
            help.fontSize = 11f;
            help.alignment = TextAlignmentOptions.Center;
            help.color = new Color(1f, 0.9f, 0.55f, 1f);
            help.outlineWidth = 0.25f;
            help.outlineColor = new Color32(70, 8, 40, 255);
            help.textWrappingMode = TextWrappingModes.NoWrap;
            ((RectTransform)helpRoot).sizeDelta = new Vector2(8f, 2f);
        }

        GameObject FallbackFriend()
        {
            var go = new GameObject("Friend");
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            body.AddComponent<MeshFilter>().sharedMesh = CurveMeshes.Box(new Color(0.4f, 1f, 0.55f, 0.2f));
            body.AddComponent<MeshRenderer>().sharedMaterial = cageMat;
            return go;
        }

        void Bar(Vector3 localPos, Vector3 size, Mesh mesh = null)
        {
            var go = new GameObject("Bar");
            go.transform.SetParent(cageRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : barMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = cageMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            bars.Add(go.transform);
        }

        void OnDestroy()
        {
            if (barMesh != null) Destroy(barMesh);
            if (lockMesh != null) Destroy(lockMesh);
        }

        // ------------------------------------------------------------------ the break

        public void Break(float runnerSpeed)
        {
            if (Broken) return;
            Broken = true;
            brokenReal = Time.unscaledTime;
            Vector3 centre = transform.position + up * 0.6f;
            for (int i = 0; i < bars.Count; i++)
            {
                Vector3 out_ = bars[i].position - centre;
                out_ -= Vector3.Project(out_, fwd) * 0.6f;
                barVel[i] = out_.normalized * Random.Range(12f, 20f) + up * Random.Range(6f, 12f) + fwd * runnerSpeed * Random.Range(0.3f, 0.7f);
                barAxis[i] = Random.onUnitSphere;
                barSpin[i] = Random.Range(600f, 1400f);
            }
            flash.gameObject.SetActive(true);
            rays.gameObject.SetActive(true);
            helpRoot.gameObject.SetActive(false);
            if (mystery != null)
            {
                mystery.gameObject.SetActive(false);
                if (friend != null) friend.SetActive(true);
                MysteryPop();
            }
            if (friend != null)
            {
                friend.transform.SetParent(transform.parent, true);
                jumpFrom = friend.transform.position;
                friendS = runner.S;
            }
            else BurstPrize();
        }

        // the "?" bursts into glittering gems as the friend appears
        void MysteryPop()
        {
            Vector3 at = mystery.position;
            for (int i = 0; i < 18; i++)
            {
                var go = new GameObject("Glitter");
                go.transform.SetParent(transform, true);
                go.transform.position = at;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * 0.32f;
                go.AddComponent<MeshFilter>().sharedMesh = track.GemMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = track.gemMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                burst.Add(go.transform);
                burstVel.Add(Random.onUnitSphere * Random.Range(3f, 7f) + up * Random.Range(8f, 13f));
            }
        }

        void BurstPrize()
        {
            Transform big = prize.childCount > 0 ? prize.GetChild(0) : null;
            Mesh mesh = big != null ? big.GetComponent<MeshFilter>().sharedMesh : null;
            Material[] mats = big != null ? big.GetComponent<MeshRenderer>().sharedMaterials : null;
            Vector3 at = big != null ? big.position : transform.position + up;
            float scale = big != null ? big.lossyScale.x * 0.35f : 0.3f;
            if (big != null) big.gameObject.SetActive(false);
            for (int i = 0; i < 26 && mesh != null; i++)
            {
                var go = new GameObject("Burst");
                go.transform.SetParent(transform, true);
                go.transform.position = at;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                burst.Add(go.transform);
                burstVel.Add(Random.onUnitSphere * Random.Range(3f, 7f) + up * Random.Range(9f, 15f));
            }
        }

        // ------------------------------------------------------------------ per frame

        void LateUpdate()
        {
            float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
            t += dt;
            Camera cam = Camera.main;
            Quaternion bill = cam != null ? cam.transform.rotation : Quaternion.identity;

            // the beacon turns round the sky axis to face the camera; halo / sign / rays face it
            if (cam != null)
            {
                Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, up);
                if (f.sqrMagnitude > 1e-4f) beacon.rotation = Quaternion.LookRotation(f, up);
            }
            halo.rotation = bill;
            helpRoot.rotation = bill;
            rays.rotation = bill;
            flash.rotation = bill;

            if (!Broken)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
                halo.localScale = Vector3.one * (7f + 0.8f * pulse);
                helpRoot.localPosition = new Vector3(0f, Top + 1.25f + 0.18f * Mathf.Sin(Time.unscaledTime * 4f), 0f);
                helpRoot.localScale = Vector3.one * (1f + 0.08f * pulse);
                // the prisoner rattles the bars every so often
                float cyc = Mathf.Repeat(Time.unscaledTime, 1.7f);
                float shake = cyc < 0.3f ? Mathf.Sin(cyc * 70f) * 0.05f * (1f - cyc / 0.3f) : 0f;
                cageRoot.localPosition = new Vector3(shake, 0f, 0f);
                if (mystery != null)
                {
                    mystery.rotation = bill;
                    float k = 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 3.4f) + (cyc < 0.3f ? 0.15f * Mathf.Sin(cyc * Mathf.PI / 0.3f) : 0f);
                    mystery.localScale = Vector3.one * k;
                    mystery.localPosition = new Vector3(0f, 0.75f + 0.08f * Mathf.Sin(Time.unscaledTime * 2.2f), 0f);
                }
                else if (friend != null)
                {
                    float hop = cyc < 0.3f ? Mathf.Abs(Mathf.Sin(cyc * Mathf.PI / 0.3f)) * 0.22f : 0f;
                    friend.transform.localPosition = new Vector3(0f, hop, 0f);
                    friend.transform.localScale = Vector3.one * FriendScale * (cyc < 0.3f ? 1f : 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 5f));
                }
                else if (prize.childCount > 0) prize.GetChild(0).localRotation = Quaternion.AngleAxis(Time.unscaledTime * 120f, Vector3.up) * (reward.kind == CurveQuest.Kind.Coins ? track.CoinTurn : Quaternion.identity);
                return;
            }

            // bars: thrown out, tumbling, falling (game time: slow motion shows them floating)
            float age = Time.unscaledTime - brokenReal;
            for (int i = 0; i < bars.Count; i++)
            {
                barVel[i] += Vector3.down * 16f * dt;
                bars[i].position += barVel[i] * dt;
                bars[i].rotation = Quaternion.AngleAxis(barSpin[i] * dt, barAxis[i]) * bars[i].rotation;
                if (age > 1.1f) bars[i].localScale *= Mathf.Max(0f, 1f - udt * 4f);
            }
            for (int i = 0; i < burst.Count; i++)
            {
                burstVel[i] += Vector3.down * 14f * dt;
                burst[i].position += burstVel[i] * dt;
                burst[i].rotation = Quaternion.AngleAxis(600f * dt, Vector3.up) * burst[i].rotation;
                if (age > 1.6f) burst[i].localScale *= Mathf.Max(0f, 1f - udt * 3f);
            }
            // flash: a quick white bloom
            float fa = Mathf.Clamp01(age / 0.28f);
            flash.localScale = Vector3.one * Mathf.Lerp(3f, 24f, 1f - (1f - fa) * (1f - fa));
            flash.gameObject.SetActive(fa < 1f);
            // rays: grow, turn, then fade as the lap starts
            float ra = Mathf.Clamp01(age / 0.18f) * (1f - Mathf.Clamp01((age - 0.7f) / 0.5f));
            rays.localScale = Vector3.one * (16f * ra);
            if (rays.gameObject.activeSelf && ra <= 0f && age > 1f) rays.gameObject.SetActive(false);
            halo.localScale = Vector3.one * Mathf.Max(0f, 7.5f * (1f - age / 0.6f));
            beacon.localScale = new Vector3(3.2f * Mathf.Max(0f, 1f - age / 1.2f), 60f, 1f);

            if (friend != null) TickFriend(age, dt);
            if (friend == null && age > 0.4f) Landed = true;
        }

        void TickFriend(float age, float dt)
        {
            Transform f = friend.transform;
            float k = Mathf.Clamp01(age / JumpSeconds);
            // where it lands: beside the runner, on the sky face, a little to the side
            friendS = Mathf.Max(friendS, runner.S);
            Vector3 land = FriendPose(runner.S + 0.1f, 0f, out Quaternion landRot);
            if (k < 1f)
            {
                float e = 1f - (1f - k) * (1f - k);
                Vector3 p = Vector3.Lerp(jumpFrom, land, e) + up * (Mathf.Sin(k * Mathf.PI) * 2.4f);
                f.position = p;
                f.rotation = Quaternion.AngleAxis(360f * Mathf.SmoothStep(0f, 1f, k), up) * landRot;
                // stretch going up, round at the top, squash coming down
                float st = k < 0.15f ? Mathf.Lerp(0.7f, 1.35f, k / 0.15f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((k - 0.15f) / 0.5f));
                f.localScale = new Vector3(FriendScale / Mathf.Sqrt(st), FriendScale * st, FriendScale / Mathf.Sqrt(st));
                return;
            }
            if (!Landed) { Landed = true; hopPhase = 0f; }
            // run beside: little hops in time with the speed, a squash on each landing
            float since = age - JumpSeconds;
            hopPhase += dt * Mathf.Max(4f, runner.Speed * 0.55f);
            float hop = Mathf.Abs(Mathf.Sin(hopPhase));
            float landSquash = since < 0.25f ? Mathf.Sin(since / 0.25f * Mathf.PI) * 0.35f : 0f;
            Vector3 pos = FriendPose(runner.S + 0.1f, hop * 0.28f, out Quaternion rot);
            f.SetPositionAndRotation(pos, rot);
            float sq = 1f - landSquash - (1f - hop) * 0.08f;
            f.localScale = new Vector3(FriendScale / Mathf.Sqrt(sq), FriendScale * sq, FriendScale / Mathf.Sqrt(sq));
        }

        Vector3 FriendPose(float s, float lift, out Quaternion rot)
        {
            track.Eval(Mathf.Min(s, track.TrackEndS - 0.2f), out Vector3 p, out Quaternion q);
            Vector3 u = q * Faces.Normal(track.FinaleFace);
            Vector3 fw = q * Vector3.forward;
            Vector3 r = Vector3.Cross(u, fw);
            rot = Quaternion.LookRotation(fw, u);
            return p + u * (track.halfWidth + lift) + r * (0.72f * side);
        }
    }
}
