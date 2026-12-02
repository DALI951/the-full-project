using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// AoERtsJuice — Age of Empires tactile RTS feedback & milestone polish:
/// - Reusable AoEEase unscaled tween helpers (OutCubic, OutBack)
/// - Crisp animated emerald/gold ground ripple ring on every right-click move order
/// - Grand Age Advancement cinema celebration (golden shimmer flash + animated royal banner + fanfare)
/// - Subtle floating resource & feedback sparks
/// </summary>
public class AoERtsJuice : MonoBehaviour
{
    public static AoERtsJuice Instance { get; private set; }

    private Material ringMat;
    private Mesh ringMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject host = new GameObject("[AoE_RTS_Juice]");
        Instance = host.AddComponent<AoERtsJuice>();
        DontDestroyOnLoad(host);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildRingResources();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ── Easing Helpers (unscaled by default so pause/UI never freeze) ──────
    public static float OutCubic(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

    public static float OutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = Mathf.Clamp01(t) - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
    {
        float dur = Mathf.Max(0.01f, duration);
        for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / dur)
        {
            apply(ease(t));
            yield return null;
        }
        apply(1f);
    }

    // ── 1. Animated Ground Move/Attack Command Ripple Ring ─────────────────
    public void SpawnOrderRipple(Vector3 worldPos, Color color, float maxScale = 1.75f, float duration = 0.55f)
    {
        if (ringMesh == null || ringMat == null) BuildRingResources();
        if (Terrain.activeTerrain != null)
            worldPos.y = Terrain.activeTerrain.SampleHeight(worldPos) + Terrain.activeTerrain.transform.position.y + 0.08f;
        else
            worldPos.y += 0.08f;

        GameObject go = new GameObject("OrderRippleRing");
        go.transform.position = worldPos;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = ringMesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Material inst = new Material(ringMat);
        inst.color = color;
        mr.sharedMaterial = inst;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        StartCoroutine(AnimateRipple(go, inst, color, maxScale, duration));
    }

    private IEnumerator AnimateRipple(GameObject go, Material mat, Color baseColor, float maxScale, float duration)
    {
        yield return Tween(duration, v =>
        {
            if (go == null) return;
            float s = Mathf.Lerp(0.35f, maxScale, v);
            go.transform.localScale = new Vector3(s, 1f, s);
            Color c = baseColor;
            c.a = (1f - v) * 0.92f;
            mat.color = c;
        }, OutCubic, unscaled: false);

        if (go != null) Destroy(go);
        if (mat != null) Destroy(mat);
    }

    // ── 2. Grand Age Advancement Cinema Milestone (Flash -> Fanfare -> Banner -> Hold) ──
    public void TriggerAgeUpMilestone(string ageDisplayTitle)
    {
        AudioManager.Instance?.PlayAgeUpFanfare();
        StartCoroutine(AgeUpCelebrationRoutine(ageDisplayTitle));
    }

    private IEnumerator AgeUpCelebrationRoutine(string ageTitle)
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) yield break;

        // 0 ms: Warm golden screen edge shimmer flash (unscaled, non-blocking raycasts!)
        GameObject flashObj = new GameObject("AgeUpGoldenFlash", typeof(RectTransform), typeof(Image));
        flashObj.transform.SetParent(canvas.transform, false);
        RectTransform frt = flashObj.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
        Image flashImg = flashObj.GetComponent<Image>();
        flashImg.raycastTarget = false;
        flashImg.color = new Color(MinAgePalette.BrightGold.r, MinAgePalette.BrightGold.g, MinAgePalette.BrightGold.b, 0.38f);

        StartCoroutine(Tween(0.28f, v =>
        {
            if (flashImg != null)
            {
                Color c = flashImg.color;
                c.a = Mathf.Lerp(0.38f, 0f, v);
                flashImg.color = c;
            }
        }, OutCubic, unscaled: true));

        // 50 ms: Majestic Royal Gold Age Banner scaling in with OutBack overshoot
        yield return new WaitForSecondsRealtime(0.05f);

        GameObject banner = new GameObject("AgeUpRoyalBanner", typeof(RectTransform), typeof(Image), typeof(Outline));
        banner.transform.SetParent(canvas.transform, false);
        RectTransform brt = banner.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 0.72f);
        brt.anchorMax = new Vector2(0.5f, 0.72f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(540f, 88f);
        brt.localScale = Vector3.zero;

        Image bImg = banner.GetComponent<Image>();
        bImg.raycastTarget = false;
        bImg.color = MinAgePalette.SlateNavyPanel;

        Outline bOut = banner.GetComponent<Outline>();
        bOut.effectColor = MinAgePalette.BrightGold;
        bOut.effectDistance = new Vector2(2.5f, -2.5f);

        GameObject txtObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(banner.transform, false);
        RectTransform trt = txtObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(12f, 6f); trt.offsetMax = new Vector2(-12f, -6f);

        TMP_Text tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.raycastTarget = false;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 26f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = MinAgePalette.BrightGold;
        tmp.text = $"AGE ADVANCED\n<size=72%><color=#F2ECE0>{ageTitle}</color></size>";

        yield return Tween(0.38f, v => { if (brt != null) brt.localScale = Vector3.one * v; }, OutBack, unscaled: true);
        yield return new WaitForSecondsRealtime(1.85f);
        yield return Tween(0.24f, v => { if (brt != null) brt.localScale = Vector3.one * (1f - v); }, OutCubic, unscaled: true);

        if (banner != null) Destroy(banner);
        if (flashObj != null) Destroy(flashObj);
    }

    private void BuildRingResources()
    {
        Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        ringMat = new Material(sh) { name = "AoE_OrderRingMat" };

        const int segs = 36;
        float innerR = 0.72f;
        float outerR = 1.0f;
        Vector3[] verts = new Vector3[segs * 2];
        int[] tris = new int[segs * 6];

        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            float c = Mathf.Cos(a);
            float s = Mathf.Sin(a);
            verts[i * 2]     = new Vector3(c * innerR, 0f, s * innerR);
            verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);

            int next = (i + 1) % segs;
            int t = i * 6;
            tris[t]     = i * 2;
            tris[t + 1] = next * 2 + 1;
            tris[t + 2] = i * 2 + 1;
            tris[t + 3] = i * 2;
            tris[t + 4] = next * 2;
            tris[t + 5] = next * 2 + 1;
        }

        ringMesh = new Mesh { name = "OrderRippleRingMesh" };
        ringMesh.vertices = verts;
        ringMesh.triangles = tris;
        ringMesh.RecalculateNormals();
        ringMesh.RecalculateBounds();
    }
}
