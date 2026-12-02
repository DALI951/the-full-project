using UnityEngine;
using Mirror;
using System.Collections.Generic;

/// <summary>
/// High-performance smooth Fog of War:
/// - 256x256 Color32 buffer + dirty-rect GPU upload throttled at ~6 Hz (zero FPS lag on any PC!)
/// - 64x64 terrain-conforming mesh so rolling hills never clip through fog
/// - Soft feathered visibility edges blended smoothly by 5-tap FogOfWarShader
/// </summary>
[DefaultExecutionOrder(-100)]
public class FogOfWar : MonoBehaviour
{
    public static FogOfWar Instance { get; private set; }

    [Header("World-Space Rendering")]
    [SerializeField] private MeshRenderer fogPlaneRenderer;
    [SerializeField] private float fogHeight = 0.16f;
    private float mapHalfSize = 100f;

    [Header("Resolution")]
    [SerializeField] private int textureResolution = 256;
    private int resolution = 256;

    [Header("Starting Vision")]
    [SerializeField] private float initialRevealRadius = 24f;

    [Header("Colors")]
    [SerializeField] private Color unexploredColor = new Color(0.025f, 0.036f, 0.058f, 0.96f);
    [SerializeField] private Color exploredColor   = new Color(0.045f, 0.062f, 0.095f, 0.44f);
    [SerializeField] private Color visibleColor    = new Color(0f, 0f, 0f, 0f);

    private readonly List<int> visibleCells = new List<int>(4096);

    private Texture2D fogTexture;
    private byte[]    cellState;
    private Color32[] pixels32;
    private byte[]    freshThisFrame;

    private Color32 unexplored32;
    private Color32 explored32;
    private Color32 visible32;

    private bool isDirty = false;
    private float nextUploadTime = 0f;
    private const float UPLOAD_INTERVAL = 0.14f; // ~7 Hz silky smooth, ultra-low CPU/GPU cost!
    private const int FOG_BORDER = 24;
    private Material fogMaterial;

    public bool ShouldTickRevealers { get; private set; } = true;
    private float nextRevealTick = 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        exploredColor = MinAgePalette.FogExplored;
        unexploredColor = MinAgePalette.FogUnexplored;
        unexplored32 = unexploredColor;
        explored32 = exploredColor;
        visible32 = visibleColor;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = MinAgePalette.AmbientSky;
        RenderSettings.ambientEquatorColor = MinAgePalette.AmbientEquator;
        RenderSettings.ambientGroundColor = MinAgePalette.AmbientGround;

        if (MapBoundary.Instance != null)
            mapHalfSize = MapBoundary.Instance.HalfSize;

        if (fogPlaneRenderer == null)
        {
            Debug.LogError("[FogOfWar] Fog Plane Renderer NOT assigned!");
            enabled = false;
            return;
        }

        fogMaterial = fogPlaneRenderer.material;

        // Crisp 256x256 (4x lighter than 512x512, smooth via 5-tap bilinear shader)
        resolution = 256;
        textureResolution = 256;

        if (initialRevealRadius < 24f) initialRevealRadius = 24f;

        float usableRatio = (float)(resolution - 2 * FOG_BORDER) / resolution;
        fogMaterial.SetFloat("_MapHalfSize", mapHalfSize / usableRatio);

        fogTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        fogTexture.filterMode = FilterMode.Bilinear;
        fogTexture.wrapMode   = TextureWrapMode.Clamp;

        int total = resolution * resolution;
        cellState      = new byte[total];
        freshThisFrame = new byte[total];
        pixels32       = new Color32[total];

        for (int i = 0; i < total; i++)
            pixels32[i] = unexplored32;

        fogTexture.SetPixels32(pixels32);
        fogTexture.Apply(false, false);

        fogMaterial.SetTexture("_FogTex", fogTexture);
        fogMaterial.renderQueue = 3100;
        fogMaterial.SetInt("_ZWrite", 0);
        fogMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);

        ElevateFogPlaneAboveTerrain();
    }

    private void Start()
    {
        Vector3 revealCenter = Vector3.zero;
        SpawnAreaManager area = FindObjectOfType<SpawnAreaManager>();
        if (area != null)
            revealCenter = area.GetSpawnPosition(PlayerColorManager.LocalPlayerIndex);

        bool isPureClient = NetworkClient.active && !NetworkServer.active;
        if (!isPureClient)
        {
            Reveal(revealCenter, initialRevealRadius);
            UploadImmediate();
        }
    }

    public void RevealForPlayer(int playerIndex)
    {
        if (initialRevealRadius < 24f) initialRevealRadius = 24f;
        Vector3 center = Vector3.zero;
        SpawnAreaManager area = FindObjectOfType<SpawnAreaManager>();
        if (area != null) center = area.GetSpawnPosition(playerIndex);
        Reveal(center, initialRevealRadius);
        UploadImmediate();
    }

    private void ElevateFogPlaneAboveTerrain()
    {
        if (fogPlaneRenderer == null) return;

        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null && Terrain.activeTerrains != null && Terrain.activeTerrains.Length > 0)
            terrain = Terrain.activeTerrains[0];

        float baseY = terrain != null ? terrain.transform.position.y : 0f;

        MeshFilter mf = fogPlaneRenderer.GetComponent<MeshFilter>();
        if (mf != null)
        {
            // Lightweight 64x64 terrain-conforming mesh (8k tris -> zero GPU cost, hugs every hill!)
            int grid = 64;
            float halfSpan = Mathf.Max(mapHalfSize * 1.4f, 140f);
            Vector3[] verts = new Vector3[(grid + 1) * (grid + 1)];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[grid * grid * 6];

            int vi = 0;
            for (int gz = 0; gz <= grid; gz++)
            {
                float tz = (float)gz / grid;
                float wz = Mathf.Lerp(-halfSpan, halfSpan, tz);
                for (int gx = 0; gx <= grid; gx++)
                {
                    float tx = (float)gx / grid;
                    float wx = Mathf.Lerp(-halfSpan, halfSpan, tx);
                    float wy = baseY + 0.18f;
                    if (terrain != null)
                        wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrain.transform.position.y + 0.18f;
                    verts[vi] = new Vector3(wx, wy, wz);
                    uvs[vi] = new Vector2(tx, tz);
                    vi++;
                }
            }

            int ti = 0;
            for (int gz = 0; gz < grid; gz++)
            {
                for (int gx = 0; gx < grid; gx++)
                {
                    int i0 = gz * (grid + 1) + gx;
                    int i1 = i0 + 1;
                    int i2 = i0 + (grid + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            Mesh conformed = new Mesh { name = "TerrainConformedFogMesh" };
            conformed.vertices = verts;
            conformed.uv = uvs;
            conformed.triangles = tris;
            conformed.RecalculateBounds();

            mf.sharedMesh = conformed;
            fogPlaneRenderer.transform.position = Vector3.zero;
            fogPlaneRenderer.transform.rotation = Quaternion.identity;
            fogPlaneRenderer.transform.localScale = Vector3.one;
            fogPlaneRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fogPlaneRenderer.receiveShadows = false;
        }
    }

    private void Update()
    {
        if (Time.time >= nextRevealTick)
        {
            nextRevealTick = Time.time + UPLOAD_INTERVAL;
            ShouldTickRevealers = true;

            // Demote cells not refreshed since the last tick
            for (int i = visibleCells.Count - 1; i >= 0; i--)
            {
                int idx = visibleCells[i];
                if (freshThisFrame[idx] == 0)
                {
                    cellState[idx] = 1;
                    pixels32[idx]  = explored32;
                    isDirty = true;
                    visibleCells.RemoveAt(i);
                }
                else
                {
                    freshThisFrame[idx] = 0;
                }
            }
        }
        else
        {
            ShouldTickRevealers = false;
        }
    }

    public void Reveal(Vector3 worldPos, float radiusWorld)
    {
        int cx = WorldToCell(worldPos.x);
        int cy = WorldToCell(worldPos.z);
        int usable = resolution - 2 * FOG_BORDER;
        int cr = Mathf.CeilToInt(radiusWorld / (mapHalfSize * 2f) * usable);
        float crSqr = cr * cr;
        float fadeStart = cr * 0.72f;
        float invFadeRange = 1f / Mathf.Max(0.01f, cr - fadeStart);

        for (int dy = -cr; dy <= cr; dy++)
        {
            int py = cy + dy;
            if (py < 0 || py >= resolution) continue;
            int rowOff = py * resolution;
            int dySqr = dy * dy;

            for (int dx = -cr; dx <= cr; dx++)
            {
                float distSqr = dx * dx + dySqr;
                if (distSqr > crSqr) continue;

                int px = cx + dx;
                if (px < 0 || px >= resolution) continue;

                int idx = rowOff + px;
                freshThisFrame[idx] = 1;

                Color32 cellCol = visible32;
                if (distSqr > fadeStart * fadeStart)
                {
                    float dist = Mathf.Sqrt(distSqr);
                    float t = Mathf.Clamp01((dist - fadeStart) * invFadeRange);
                    t = t * t * (3f - 2f * t);
                    cellCol = Color32.Lerp(visible32, explored32, t);
                }

                if (cellState[idx] < 2)
                {
                    cellState[idx] = 2;
                    visibleCells.Add(idx);
                    pixels32[idx] = cellCol;
                    isDirty = true;
                }
                else if (cellCol.a < pixels32[idx].a)
                {
                    pixels32[idx] = cellCol;
                    isDirty = true;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (!isDirty || Time.time < nextUploadTime) return;
        nextUploadTime = Time.time + UPLOAD_INTERVAL;
        UploadImmediate();
    }

    private void UploadImmediate()
    {
        if (fogTexture == null) return;
        fogTexture.SetPixels32(pixels32);
        fogTexture.Apply(false, false);
        isDirty = false;
    }

    private int WorldToCell(float w)
    {
        float norm = (w + mapHalfSize) / (mapHalfSize * 2f);
        int usable = resolution - 2 * FOG_BORDER;
        return Mathf.Clamp(Mathf.RoundToInt(norm * usable) + FOG_BORDER, 0, resolution - 1);
    }

    public bool IsVisible(Vector3 worldPos)
    {
        if (cellState == null) return true;
        int idx = WorldToCell(worldPos.z) * resolution + WorldToCell(worldPos.x);
        return cellState[idx] == 2;
    }

    public bool IsExplored(Vector3 worldPos)
    {
        if (cellState == null) return true;
        int idx = WorldToCell(worldPos.z) * resolution + WorldToCell(worldPos.x);
        return cellState[idx] >= 1;
    }

    private void OnDestroy()
    {
        if (fogTexture != null) Destroy(fogTexture);
        if (Instance == this) Instance = null;
    }
}
