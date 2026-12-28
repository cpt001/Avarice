using System;
using System.Collections;
using UnityEngine;
using WaveHarmonic.Crest;
// Foam tint removed: Crest 5 has no foam colour. Per-biome foam textures are a far-roadmap item.

[DefaultExecutionOrder(-50)]
public class BiomeColorFollower : MonoBehaviour
{
    private static readonly int AbsColorId = Shader.PropertyToID("_Crest_AbsorptionColor");
    private static readonly int AbsId = Shader.PropertyToID("_Crest_Absorption");
    private static readonly int ScatId = Shader.PropertyToID("_Crest_Scattering"); // check the Reference in the graph

    [SerializeField] private Transform target;            // player or camera
    [SerializeField] private float influenceRange = 1500f;
    [SerializeField] private float blendRate = 0.5f;

    public Color FogTint { get; private set; } = Color.white;
    public float FogDensityMul { get; private set; } = 1f;

    private Material water;
    private Color oceanAbsorption, oceanScattering;
    private Color curAbs, curScat, curFog = Color.white;
    private float curDensity = 1f;

    [SerializeField] private float coastRadius = 500f;

    private IEnumerator Start()
    {
        if (target == null) target = transform;

        yield return new WaitUntil(() =>
            WaterRenderer.Instance != null &&
            WaterRenderer.Instance.Surface != null &&
            WaterRenderer.Instance.Surface.Material != null);

        var surface = WaterRenderer.Instance.Surface;
        water = new Material(surface.Material);
        surface.Material = water;

        oceanAbsorption = water.GetColor(AbsColorId);
        oceanScattering = water.GetColor(ScatId);
        curAbs = oceanAbsorption;
        curScat = oceanScattering;
    }

    /*[Header("Debug (read-only)")]
    [SerializeField] private float debugTotalWeight;
    [SerializeField] private Color debugAbs, debugScat;
    */
    private void LateUpdate()
    {
        if (target == null || water == null) return;

        Mix island = default, sea = default;
        float nearestIM = float.MaxValue;

        foreach (var bm in BiomeMaster.Active)
        {
            if (!bm.resolved || bm.biome == null) continue;
            Vector3 d = bm.transform.position - target.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > influenceRange) continue;

            float w = 1f / Mathf.Max(dist * dist, 1f);
            if (bm is IslandMaster)
            {
                Add(ref island, bm.biome, w);
                nearestIM = Mathf.Min(nearestIM, dist);
            }
            else Add(ref sea, bm.biome, w);
        }

        Color tAbs, tScat, tFog;
        float tDen;

        if (island.weight <= 0f && sea.weight <= 0f)
        {
            // Nothing nearby: open-ocean defaults.
            tAbs = oceanAbsorption; tScat = oceanScattering; tFog = Color.white; tDen = 1f;
        }
        else
        {
            island = Average(island);
            sea = Average(sea);

            float t;
            if (island.weight <= 0f) t = 1f;            // only sea masters in range
            else if (sea.weight <= 0f) t = 0f;          // only islands in range
            else t = Mathf.InverseLerp(coastRadius, coastRadius * 2f, nearestIM);

            Mix result = Lerp(island, sea, t);
            tAbs = result.abs; tScat = result.scat; tFog = result.fog; tDen = result.dens;
        }

        float k = 1f - Mathf.Exp(-blendRate * Time.deltaTime);
        curAbs = Color.Lerp(curAbs, tAbs, k);
        curScat = Color.Lerp(curScat, tScat, k);
        curFog = Color.Lerp(curFog, tFog, k);
        curDensity = Mathf.Lerp(curDensity, tDen, k);

        ApplyWater(curAbs, curScat);
        FogTint = curFog;
        FogDensityMul = curDensity;

        //debugTotalWeight = total; debugAbs = curAbs; debugScat = curScat;

    }

    private struct Mix
    {
        public Color abs, scat, fog;
        public float dens, weight;
    }

    private static void Add(ref Mix m, BiomeScriptObjs b, float w)
    {
        m.abs += b.waterAbsorption * w;
        m.scat += b.waterScattering * w;
        m.fog += b.fogTint * w;
        m.dens += b.fogDensityMultiplier * w;
        m.weight += w;
    }

    private static Mix Average(Mix m)
    {
        if (m.weight <= 0f) return m;
        m.abs /= m.weight; m.scat /= m.weight; m.fog /= m.weight; m.dens /= m.weight;
        return m;
    }

    private static Mix Lerp(Mix a, Mix b, float t) => new Mix
    {
        abs = Color.Lerp(a.abs, b.abs, t),
        scat = Color.Lerp(a.scat, b.scat, t),
        fog = Color.Lerp(a.fog, b.fog, t),
        dens = Mathf.Lerp(a.dens, b.dens, t),
        weight = 1f
    };


    private void ApplyWater(Color abs, Color scatter)
    {
        water.SetColor(AbsColorId, abs);
        water.SetVector(AbsId, WaterRenderer.CalculateAbsorptionValueFromColor(abs));
        water.SetColor(ScatId, scatter);
    }

    private void OnDestroy()
    {
        if (water != null) Destroy(water);
    }
}