using System.Collections;
using UnityEngine;

/// <summary>
/// CombatAndBuildingAnimFX — Dynamic Age of Empires animations for everything:
/// - Unit melee attack lunge + weapon swing impulse + metallic spark burst + victim hit-flash
/// - Building damage shudder + progressive smoke/fire damage stages (<60% smoke, <30% flames!)
/// - Dramatic building destruction collapse (tilting/sinking ruins, flying rubble debris chunks, fire & dust cloud)
/// - Tree timber-fall animation when chopped down (tips 84° to the ground with falling leaves!)
/// Ultra-lightweight pooled/short-lived VFX designed for 60 FPS on any PC.
/// </summary>
public class CombatAndBuildingAnimFX : MonoBehaviour
{
    public static CombatAndBuildingAnimFX Instance { get; private set; }

    private static Material s_RubbleMat;
    private static Material s_SparkMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject host = new GameObject("[AoE_CombatAndBuildingFX]");
        Instance = host.AddComponent<CombatAndBuildingAnimFX>();
        DontDestroyOnLoad(host);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        InitMaterials();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void InitMaterials()
    {
        if (s_RubbleMat == null)
        {
            Shader sh = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            s_RubbleMat = new Material(sh) { name = "AoE_RubbleMat", color = new Color(0.45f, 0.41f, 0.36f, 1f) };
        }
        if (s_SparkMat == null)
        {
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            s_SparkMat = new Material(sh) { name = "AoE_SparkMat" };
        }
    }

    // ── 1. UNIT MELEE ATTACK LUNGE + SPARKS + HIT-FLASH ───────────────────
    public void PlayUnitAttackSwing(Transform attacker, Vector3 targetPos)
    {
        if (attacker == null) return;
        StartCoroutine(AttackLungeRoutine(attacker, targetPos));
        SpawnSparkBurst(targetPos + Vector3.up * 0.9f, new Color(1f, 0.84f, 0.35f), 7);
    }

    public void PlayUnitHitFlash(Transform victim)
    {
        if (victim == null) return;
        StartCoroutine(HitRecoilRoutine(victim));
    }

    private IEnumerator AttackLungeRoutine(Transform t, Vector3 targetPos)
    {
        if (t == null) yield break;
        Vector3 dir = targetPos - t.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) dir = t.forward;
        dir.Normalize();

        Transform visual = t.childCount > 0 ? t.GetChild(t.childCount - 1) : t;
        if (visual == t) yield break;

        Vector3 baseLocalPos = visual.localPosition;
        Quaternion baseLocalRot = visual.localRotation;

        // Snappy 0.10s forward strike lunge + lean, 0.16s smooth recovery
        float elapsed = 0f;
        while (elapsed < 0.10f)
        {
            if (visual == null) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / 0.10f);
            visual.localPosition = baseLocalPos + Vector3.forward * (0.30f * p);
            visual.localRotation = baseLocalRot * Quaternion.Euler(14f * p, -12f * p, 0f);
            yield return null;
        }
        elapsed = 0f;
        while (elapsed < 0.16f)
        {
            if (visual == null) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / 0.16f);
            visual.localPosition = Vector3.Lerp(baseLocalPos + Vector3.forward * 0.30f, baseLocalPos, p);
            visual.localRotation = Quaternion.Slerp(baseLocalRot * Quaternion.Euler(14f, -12f, 0f), baseLocalRot, p);
            yield return null;
        }
        if (visual != null)
        {
            visual.localPosition = baseLocalPos;
            visual.localRotation = baseLocalRot;
        }
    }

    private IEnumerator HitRecoilRoutine(Transform t)
    {
        if (t == null) yield break;
        Vector3 origScale = t.localScale;
        t.localScale = new Vector3(origScale.x * 1.12f, origScale.y * 0.90f, origScale.z * 1.12f);
        yield return new WaitForSeconds(0.08f);
        if (t != null) t.localScale = origScale;
    }

    // ── 2. BUILDING HIT SHUDDER & PROGRESSIVE DAMAGE FIRE/SMOKE ───────────
    public void PlayBuildingHitFX(Building b)
    {
        if (b == null) return;
        StartCoroutine(BuildingShudderRoutine(b.transform));
        SpawnSparkBurst(b.transform.position + Vector3.up * 1.6f, new Color(0.75f, 0.68f, 0.56f), 8);
        UpdateBuildingDamageFire(b);
    }

    public void UpdateBuildingDamageFire(Building b)
    {
        if (b == null || b.maxBuildingHealth <= 0) return;
        float ratio = (float)b.currentBuildingHealth / b.maxBuildingHealth;
        Transform existing = b.transform.Find("AoE_DamageFireFX");
        if (ratio < 0.65f && existing == null)
        {
            GameObject fx = new GameObject("AoE_DamageFireFX");
            fx.transform.SetParent(b.transform, false);
            fx.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            ParticleSystem ps = fx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = ratio < 0.35f ? new Color(1f, 0.45f, 0.08f, 0.85f) : new Color(0.28f, 0.26f, 0.24f, 0.52f);
            main.maxParticles = 18;
            var em = ps.emission;
            em.rateOverTime = ratio < 0.35f ? 10f : 5f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.8f;
            MedievalPropAtmosphere.ApplySoftParticleMaterial(ps.GetComponent<ParticleSystemRenderer>(), additive: ratio < 0.35f);
        }
    }

    private IEnumerator BuildingShudderRoutine(Transform t)
    {
        if (t == null) yield break;
        Vector3 origPos = t.position;
        for (int i = 0; i < 4; i++)
        {
            if (t == null) yield break;
            t.position = origPos + new Vector3(Random.Range(-0.08f, 0.08f), 0f, Random.Range(-0.08f, 0.08f));
            yield return new WaitForSeconds(0.03f);
        }
        if (t != null) t.position = origPos;
    }

    // ── 3. DRAMATIC BUILDING COLLAPSE DESTRUCTION ANIMATION ───────────────
    public void PlayBuildingCollapse(Building b)
    {
        if (b == null) return;
        Vector3 pos = b.transform.position;

        // Create lightweight collapsing visual proxy from the building's meshes so it collapses even after Destroy(b)
        GameObject ruin = new GameObject("CollapsingBuildingFX");
        ruin.transform.position = pos;
        ruin.transform.rotation = b.transform.rotation;

        MeshFilter[] mfs = b.GetComponentsInChildren<MeshFilter>();
        int copied = 0;
        foreach (var mf in mfs)
        {
            if (mf == null || mf.sharedMesh == null || copied >= 8) continue;
            MeshRenderer srcMr = mf.GetComponent<MeshRenderer>();
            if (srcMr == null || !srcMr.enabled) continue;

            GameObject piece = new GameObject("RuinPart");
            piece.transform.SetParent(ruin.transform, true);
            piece.transform.position = mf.transform.position;
            piece.transform.rotation = mf.transform.rotation;
            piece.transform.localScale = mf.transform.lossyScale;

            piece.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            MeshRenderer mr = piece.AddComponent<MeshRenderer>();
            mr.sharedMaterials = srcMr.sharedMaterials;
            copied++;
        }

        AudioManager.Instance?.PlayBuildingDestroyed();
        ScreenShake.Instance?.HeavyShake();
        SpawnCollapseDustAndRubble(pos);
        StartCoroutine(CollapseSinkRoutine(ruin));
    }

    private IEnumerator CollapseSinkRoutine(GameObject ruin)
    {
        if (ruin == null) yield break;
        Vector3 startPos = ruin.transform.position;
        Quaternion startRot = ruin.transform.rotation;
        Quaternion tiltRot = startRot * Quaternion.Euler(Random.Range(-18f, 18f), 0f, Random.Range(-18f, 18f));
        float dur = 1.35f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            if (ruin == null) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / dur);
            float ease = p * p;
            Vector3 jitter = new Vector3(Random.Range(-0.12f, 0.12f), 0f, Random.Range(-0.12f, 0.12f)) * (1f - p);
            ruin.transform.position = startPos + Vector3.down * (3.8f * ease) + jitter;
            ruin.transform.rotation = Quaternion.Slerp(startRot, tiltRot, ease);
            ruin.transform.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.12f, 0.25f, 1.12f), ease);
            yield return null;
        }
        if (ruin != null) Destroy(ruin);
    }

    private void SpawnCollapseDustAndRubble(Vector3 pos)
    {
        // Billowing dust + fiery debris cloud
        GameObject cloud = new GameObject("CollapseCloud");
        cloud.transform.position = pos + Vector3.up * 0.9f;
        ParticleSystem ps = cloud.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 2.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.48f, 0.38f, 0.85f), new Color(1f, 0.55f, 0.15f, 0.80f));
        main.maxParticles = 28;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 1.6f;
        MedievalPropAtmosphere.ApplySoftParticleMaterial(ps.GetComponent<ParticleSystemRenderer>(), additive: false);
        ps.Play();
        Destroy(cloud, 2.5f);

        // 8 flying stone/timber rubble chunks
        for (int i = 0; i < 8; i++)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(chunk.GetComponent<Collider>());
            chunk.transform.position = pos + new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(0.4f, 1.8f), Random.Range(-1.1f, 1.1f));
            chunk.transform.localScale = Vector3.one * Random.Range(0.18f, 0.42f);
            chunk.GetComponent<Renderer>().sharedMaterial = s_RubbleMat;
            StartCoroutine(RubbleArcRoutine(chunk));
        }
    }

    private IEnumerator RubbleArcRoutine(GameObject chunk)
    {
        Vector3 vel = new Vector3(Random.Range(-3.5f, 3.5f), Random.Range(3.2f, 6.2f), Random.Range(-3.5f, 3.5f));
        Vector3 spin = Random.insideUnitSphere * 320f;
        float t = 0f;
        while (t < 1.1f && chunk != null)
        {
            t += Time.deltaTime;
            vel.y -= 13.5f * Time.deltaTime;
            chunk.transform.position += vel * Time.deltaTime;
            chunk.transform.Rotate(spin * Time.deltaTime);
            yield return null;
        }
        if (chunk != null) Destroy(chunk);
    }

    // ── 4. ICONIC AGE OF EMPIRES TREE TIMBER-FALL ANIMATION ───────────────
    public void PlayTreeTimberFall(ResourceNode treeNode)
    {
        if (treeNode == null || treeNode.visualRoot == null) return;
        GameObject clone = Instantiate(treeNode.visualRoot, treeNode.visualRoot.transform.position, treeNode.visualRoot.transform.rotation);
        clone.transform.localScale = treeNode.visualRoot.transform.lossyScale;
        foreach (var c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
        SpawnSparkBurst(treeNode.transform.position + Vector3.up * 1.8f, new Color(0.28f, 0.56f, 0.16f), 10);
        StartCoroutine(TreeFallRoutine(clone));
    }

    private IEnumerator TreeFallRoutine(GameObject tree)
    {
        if (tree == null) yield break;
        Quaternion startRot = tree.transform.rotation;
        float yaw = Random.Range(0f, 360f);
        Quaternion fallRot = Quaternion.AngleAxis(84f, Quaternion.Euler(0f, yaw, 0f) * Vector3.right) * startRot;
        float elapsed = 0f;
        while (elapsed < 0.95f && tree != null)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / 0.95f);
            tree.transform.rotation = Quaternion.Slerp(startRot, fallRot, p * p);
            yield return null;
        }
        yield return new WaitForSeconds(0.45f);
        if (tree != null) Destroy(tree);
    }

    // ── SHARED SPARK / WOODCHIP / GOLD BURST ──────────────────────────────
    public void SpawnSparkBurst(Vector3 pos, Color col, int count = 8)
    {
        GameObject go = new GameObject("ImpactSparks");
        go.transform.position = pos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.35f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        main.startColor = col;
        main.gravityModifier = 0.85f;
        main.maxParticles = count + 4;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.25f;
        MedievalPropAtmosphere.ApplySoftParticleMaterial(ps.GetComponent<ParticleSystemRenderer>(), additive: true);
        ps.Play();
        Destroy(go, 0.85f);
    }
}
