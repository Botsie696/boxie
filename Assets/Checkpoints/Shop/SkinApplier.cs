using UnityEngine;

/// <summary>
/// MainScene prop camera 3.6 (on the "CheckpointRun" object): dresses the runner in the equipped CubeSkin. Classic changes
/// nothing (the checkpoint look keeps driving the runner exactly as before skins). Other skins swap the runner cube's mesh /
/// material, add their following particles, squash a little on each landing, burst on a
/// death, and colour the trail when they override it. Purely cosmetic: speed, collider and controls are never touched.
/// Nothing is allocated per frame (the burst is one pooled instance).
/// </summary>
[DefaultExecutionOrder(2000)]   // after LookTransitionDirector swapped its material copies in
public class SkinApplier : MonoBehaviour
{
    public SkinCatalog catalog;

    CubeRailRunner runner;
    CubeSkin skin;
    MeshRenderer[] cubes;
    Vector3[] baseScales;
    RunnerTrailFX trailFx;
    ParticleSystem burst;
    bool wasOver;
    float squash;
    // what this applier put on the runner, so SwitchTo can take it off again (2026-12-07, the death screen's gift EQUIP)
    GameObject spawnedCharacter, spawnedParticles;
    Mesh[] baseMeshes;
    Material[] baseMaterials;
    bool trailBaseKept;
    Color tHead, tMid, tTail, tfHead, tfMid, tfTail;

    public CubeSkin Skin => skin;

    void Start()
    {
        if (catalog == null) catalog = SkinCatalog.Load();
        runner = FindFirstObjectByType<CubeRailRunner>();
        if (catalog == null || runner == null) { enabled = false; return; }
        // DEBUG 3.12: MainPlayer's debug character wins (the runner spawned it). When that prefab is one the shop sells, its
        // skin still brings the trail colours, the following particles and the death burst, so the test shows the whole skin.
        bool debugCharacter = runner.DebugCharacterActive;
        if (debugCharacter)
        {
            foreach (CubeSkin s in catalog.skins)
                if (s != null && !s.sceneCharacter && s.characterPrefab == runner.debugCharacter) { skin = s; break; }
        }
        else skin = catalog.Equipped;
        if (skin == null) { enabled = false; return; }

        var list = new System.Collections.Generic.List<MeshRenderer>();
        if (debugCharacter) { }
        else if (skin.characterPrefab == null || skin.sceneCharacter)
            foreach (MeshRenderer r in runner.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Cube") list.Add(r);
            }
        else SpawnCharacter();
        cubes = list.ToArray();
        baseScales = new Vector3[cubes.Length];
        baseMeshes = new Mesh[cubes.Length];
        baseMaterials = new Material[cubes.Length];
        for (int i = 0; i < cubes.Length; i++)
        {
            baseScales[i] = cubes[i].transform.localScale;
            var mf = cubes[i].GetComponent<MeshFilter>();
            baseMeshes[i] = mf.sharedMesh;
            baseMaterials[i] = cubes[i].sharedMaterial;
            if (skin.mesh != null) mf.sharedMesh = skin.mesh;
            if (skin.material != null && !skin.keepSceneLook) cubes[i].sharedMaterial = skin.material;
        }
        trailFx = runner.GetComponent<RunnerTrailFX>();
        if (trailFx != null)
        {
            trailBaseKept = true;
            tHead = trailFx.headColor; tMid = trailFx.midColor; tTail = trailFx.tailColor;
            tfHead = trailFx.fastHeadColor; tfMid = trailFx.fastMidColor; tfTail = trailFx.fastTailColor;
        }
        if (skin.trailMaterial != null)
        {
            var face = runner.GetComponent<FaceHuggingTrail>();
            if (face != null) face.UseMaterial(skin.trailMaterial);
        }
        if (skin.attachedParticles != null) spawnedParticles = Instantiate(skin.attachedParticles, runner.transform, false);
        if (skin.deathBurstPrefab != null)
        {
            burst = Instantiate(skin.deathBurstPrefab).GetComponent<ParticleSystem>();
            if (burst != null) burst.gameObject.SetActive(false);
        }
        if (skin.landingSquash > 0f) runner.Landed += OnLanded;
    }

    // A soul character rides on the runner's CubeMesh (so it rolls, hops and squashes with it); it hides the plain cube itself.
    void SpawnCharacter()
    {
        Transform cubeMesh = FindDeep(runner.transform, "CubeMesh");
        Transform parent = cubeMesh != null ? cubeMesh : runner.transform;
        GameObject ch = Instantiate(skin.characterPrefab, parent, false);
        spawnedCharacter = ch;
        ch.name = skin.characterPrefab.name;
        foreach (Transform t in ch.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = parent.gameObject.layer;
        // Heroes and souls hide the plain cube themselves; any other character (Boxy types) gets CubeCover, so the cube, the
        // totem and the white rim never draw over it and it hides / shows with the cube.
        if (ch.GetComponent<HeroCharacter>() == null && ch.GetComponent<SoulCharacter>() == null && ch.GetComponent<CubeCover>() == null)
            ch.AddComponent<CubeCover>();
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
        return null;
    }

    void OnDestroy()
    {
        if (runner == null) return;
        runner.Landed -= OnLanded;
    }

    void OnLanded() => squash = 1f;

    /// <summary>
    /// Dress the runner in another character NOW, without a scene load (2026-12-07: EQUIP on the death screen's character
    /// gift, so the very next run wears it). Takes off what this applier put on (character, aura, cube mesh / material,
    /// trail colours / ribbon, death burst, landing squash) and puts the new skin's on. Only CHARACTER skins swap live; a
    /// plain cube skin, or the 3.12 debug character standing in, returns false - the save already holds the choice and the
    /// next scene load applies it. The caller equips in the save (SaveSystem.Equip) itself.
    /// </summary>
    public bool SwitchTo(CubeSkin next)
    {
        if (!enabled || next == null || runner == null || skin == null) return false;
        if (next == skin) return true;
        if (runner.DebugCharacterActive || next.characterPrefab == null || next.sceneCharacter) return false;

        // take the old skin off
        if (spawnedCharacter != null) Destroy(spawnedCharacter);
        if (spawnedParticles != null) Destroy(spawnedParticles);
        spawnedCharacter = spawnedParticles = null;
        for (int i = 0; i < cubes.Length; i++)
        {
            if (cubes[i] == null) continue;
            cubes[i].transform.localScale = baseScales[i];
            if (baseMeshes != null && baseMeshes[i] != null) cubes[i].GetComponent<MeshFilter>().sharedMesh = baseMeshes[i];
            if (baseMaterials != null && baseMaterials[i] != null) cubes[i].sharedMaterial = baseMaterials[i];
        }
        cubes = new MeshRenderer[0];
        baseScales = new Vector3[0];
        baseMeshes = new Mesh[0];
        baseMaterials = new Material[0];
        squash = 0f;
        if (burst != null) Destroy(burst.gameObject);
        burst = null;
        runner.Landed -= OnLanded;
        if (skin.overrideTrail && !next.overrideTrail && trailFx != null && trailBaseKept)
        {
            trailFx.headColor = tHead; trailFx.midColor = tMid; trailFx.tailColor = tTail;
            trailFx.fastHeadColor = tfHead; trailFx.fastMidColor = tfMid; trailFx.fastTailColor = tfTail;
        }
        if (skin.trailMaterial != null || next.trailMaterial != null)
        {
            var face = runner.GetComponent<FaceHuggingTrail>();
            if (face != null) face.UseMaterial(next.trailMaterial);   // null = the scene's own ribbon again
        }

        // and the new one on
        skin = next;
        SpawnCharacter();
        if (skin.attachedParticles != null) spawnedParticles = Instantiate(skin.attachedParticles, runner.transform, false);
        if (skin.deathBurstPrefab != null)
        {
            burst = Instantiate(skin.deathBurstPrefab).GetComponent<ParticleSystem>();
            if (burst != null) burst.gameObject.SetActive(false);
        }
        if (skin.landingSquash > 0f) runner.Landed += OnLanded;
        wasOver = runner.IsGameOver;   // no death burst for the death already on screen
        return true;
    }

    void Update()
    {
        bool over = runner.IsGameOver;
        if (over && !wasOver && burst != null)
        {
            burst.transform.position = runner.transform.position;
            burst.gameObject.SetActive(true);
            burst.Clear(true);
            burst.Play(true);
        }
        wasOver = over;

        if (squash > 0f)
        {
            squash = Mathf.Max(0f, squash - Time.deltaTime / 0.18f);
            float s = skin.landingSquash * Mathf.Sin(squash * Mathf.PI) * squash;
            for (int i = 0; i < cubes.Length; i++)
                if (cubes[i] != null) cubes[i].transform.localScale = Vector3.Scale(baseScales[i], new Vector3(1f + s, 1f - s, 1f + s));
        }
    }

    void LateUpdate()
    {
        if (!skin.overrideTrail || trailFx == null) return;
        // After the look director's accents: the skin's trail wins.
        trailFx.headColor = skin.trailHead;
        trailFx.midColor = skin.trailMid;
        trailFx.tailColor = skin.trailTail;
        trailFx.fastHeadColor = skin.trailHead;
        trailFx.fastMidColor = skin.trailMid;
        trailFx.fastTailColor = skin.trailTail;
    }
}
