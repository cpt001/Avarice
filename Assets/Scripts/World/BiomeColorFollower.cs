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

        Color abs = default, scat = default, fog = default;
        float density = 0f, total = 0f;

        foreach (var im in IslandMaster.Active)
        {
            if (!im.resolved || im.biome == null) continue;
            Vector3 d = im.transform.position - target.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > influenceRange) continue;

            float w = 1f / Mathf.Max(dist * dist, 1f);
            var b = im.biome;
            abs += b.waterAbsorption * w;
            scat += b.waterScattering * w;
            fog += b.fogTint * w;
            density += b.fogDensityMultiplier * w;
            total += w;
        }

        // Nothing nearby: open-ocean defaults.
        Color tAbs = total > 0f ? abs / total : oceanAbsorption;
        Color tScat = total > 0f ? scat / total : oceanScattering;
        Color tFog = total > 0f ? fog / total : Color.white;
        float tDen = total > 0f ? density / total : 1f;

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