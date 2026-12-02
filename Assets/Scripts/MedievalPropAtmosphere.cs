using UnityEngine;

/// <summary>
/// Adds living medieval Age of Empires atmosphere to props and the world:
/// - Flickering warm torchlight & fire embers on TorchBraziers and Campfires
/// - Rising woodsmoke plumes on Town Centers & Campfires
/// - Radiant golden sparkle aura on Relic Shrines
/// - Gentle sunlit dust motes & soaring birds high above the valley
/// </summary>
public class MedievalPropAtmosphere : MonoBehaviour
{
    public enum PropEffectKind { TorchBrazier, Campfire, RelicShrine, AmbientValley }

    public PropEffectKind kind = PropEffectKind.TorchBrazier;

    private Light flickerLight;
    private float baseIntensity = 2.4f;
    private float noiseOffset;

    private void Start()
    {
        noiseOffset = Random.Range(0f, 100f);

        // Zero real-time Point Lights on decorative props to eliminate Forward-Add terrain re-render lag on any PC!
        switch (kind)
        {
            case PropEffectKind.TorchBrazier:
                SpawnFireParticles(new Vector3(0f, 1.72f, 0f), 0.20f, 7f, 0.75f, withSmoke: false);
                break;
            case PropEffectKind.Campfire:
                SpawnFireParticles(new Vector3(0f, 0.30f, 0f), 0.25f, 9f, 0.85f, withSmoke: true);
                break;
            case PropEffectKind.RelicShrine:
                SpawnRelicAura(new Vector3(0f, 1.35f, 0f));
                break;
            case PropEffectKind.AmbientValley:
                SpawnValleyMotes();
                break;
        }
    }

    private void Update()
    {
        if (flickerLight != null)
        {
            float n = Mathf.PerlinNoise(Time.time * 5.2f + noiseOffset, noiseOffset);
            float pulse = (kind == PropEffectKind.RelicShrine)
                ? 0.85f + 0.30f * Mathf.Sin(Time.time * 2.1f + noiseOffset)
                : 0.78f + 0.44f * n;
            flickerLight.intensity = baseIntensity * pulse;
        }
    }

    private void SetupFireLight(Vector3 localPos, Color color, float intensity, float range)
    {
        GameObject lObj = new GameObject("WarmLight");
        lObj.transform.SetParent(transform, false);
        lObj.transform.localPosition = localPos;
        flickerLight = lObj.AddComponent<Light>();
        flickerLight.type = LightType.Point;
        flickerLight.color = color;
        flickerLight.intensity = intensity;
        flickerLight.range = range;
        flickerLight.shadows = LightShadows.None;
        baseIntensity = intensity;
    }

    private void SpawnFireParticles(Vector3 localPos, float radius, float rate, float speed, bool withSmoke)
    {
        // Warm flame & embers
        GameObject psObj = new GameObject("FlameFX");
        psObj.transform.SetParent(transform, false);
        psObj.transform.localPosition = localPos;
        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed * 1.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.22f, 0.92f), new Color(1f, 0.34f, 0.06f, 0.85f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 32;

        var em = ps.emission;
        em.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(0.95f, 0.28f, 0.04f), 0.7f), new GradientColorKey(new Color(0.25f, 0.12f, 0.08f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = g;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

        ApplySoftParticleMaterial(ps.GetComponent<ParticleSystemRenderer>(), additive: true);

        if (withSmoke)
        {
            GameObject smObj = new GameObject("SmokeFX");
            smObj.transform.SetParent(transform, false);
            smObj.transform.localPosition = localPos + Vector3.up * 0.35f;
            ParticleSystem sm = smObj.AddComponent<ParticleSystem>();
            var smMain = sm.main;
            smMain.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.4f);
            smMain.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            smMain.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            smMain.startColor = new Color(0.72f, 0.70f, 0.66f, 0.24f);
            smMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smMain.maxParticles = 24;

            var smEm = sm.emission;
            smEm.rateOverTime = 4.5f;

            var smShape = sm.shape;
            smShape.shapeType = ParticleSystemShapeType.Cone;
            smShape.angle = 14f;
            smShape.radius = radius * 0.7f;

            var smVel = sm.velocityOverLifetime;
            smVel.enabled = true;
            smVel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            smVel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            smVel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var smCol = sm.colorOverLifetime;
            smCol.enabled = true;
            Gradient sg = new Gradient();
            sg.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.68f, 0.66f, 0.62f), 0f), new GradientColorKey(new Color(0.82f, 0.80f, 0.76f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.22f, 0.25f), new GradientAlphaKey(0f, 1f) }
            );
            smCol.color = sg;

            ApplySoftParticleMaterial(sm.GetComponent<ParticleSystemRenderer>(), additive: false);
        }
    }

    private void SpawnRelicAura(Vector3 localPos)
    {
        GameObject psObj = new GameObject("RelicSparkles");
        psObj.transform.SetParent(transform, false);
        psObj.transform.localPosition = localPos;
        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = MinAgePalette.BrightGold;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 28;

        var em = ps.emission;
        em.rateOverTime = 8f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.65f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(MinAgePalette.BrightGold, 0f), new GradientColorKey(new Color(1f, 0.96f, 0.75f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.3f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = g;

        ApplySoftParticleMaterial(ps.GetComponent<ParticleSystemRenderer>(), additive: true);
    }

    private void SpawnValleyMotes()
    {
        GameObject psObj = new GameObject("GoldenSunMotes");
        psObj.transform.SetParent(transform, false);
        psObj.transform.localPosition = new Vector3(0f, 6f, 0f);
        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new Color(1f, 0.93f, 0.68f, 0.42f);
        main.maxParticles = 140;
        main.prewarm = true;

        var em = ps.emission;
        em.rateOverTime = 16f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(95f, 10f, 95f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0.30f, 0.55f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

        ApplySoftParticleMaterial(ps.GetComponent<ParticleSystemRenderer>(), additive: true);
    }

    private static Material s_AdditiveMat;
    private static Material s_AlphaMat;
    private static Texture2D s_SoftDot;

    public static Texture2D GetSoftCircleTexture()
    {
        if (s_SoftDot == null)
        {
            const int sz = 32;
            s_SoftDot = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - (sz - 1) * 0.5f) / (sz * 0.5f);
                    float dy = (y - (sz - 1) * 0.5f) / (sz * 0.5f);
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    float a = d * d;
                    s_SoftDot.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            s_SoftDot.Apply();
        }
        return s_SoftDot;
    }

    public static void ApplySoftParticleMaterial(ParticleSystemRenderer r, bool additive)
    {
        if (r == null) return;
        Texture2D dot = GetSoftCircleTexture();

        if (additive)
        {
            if (s_AdditiveMat == null)
            {
                Shader sh = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                s_AdditiveMat = new Material(sh) { name = "AoE_SoftAdditiveParticle", mainTexture = dot };
            }
            r.sharedMaterial = s_AdditiveMat;
        }
        else
        {
            if (s_AlphaMat == null)
            {
                Shader sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                s_AlphaMat = new Material(sh) { name = "AoE_SoftAlphaParticle", mainTexture = dot };
            }
            r.sharedMaterial = s_AlphaMat;
        }
    }
}
