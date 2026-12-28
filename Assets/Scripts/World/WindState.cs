using System.Collections;
using UnityEngine;

public class WindState : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WorldClock clock;
    [SerializeField] private Weather weather;
    [SerializeField] private Transform target;   // camera now, player later
    [SerializeField] private float crestWindScale = 3f;
    [SerializeField] private float crestResponseSeconds = 20f;
    private float crestSpeed = -1f;
    private float crestDir = float.NaN;
    private WindZone zone;

    [Header("Affectors")]
    [SerializeField] private float currentWindSpeed;
    [SerializeField] private float currentWindHeading;
    [SerializeField] private float minSpeed = 2f, maxSpeed = 25f;

    private float fromHeading, toHeading, fromSpeed, toSpeed;
    private double shiftStart, shiftEnd;

    [Header("Gusts")]
    [SerializeField] private float gustMin = 0.2f;
    [SerializeField] private float gustMax = 0.6f;
    private double gustStart, gustEnd, nextGust;
    private float gustStrength;

    public float EffectiveSpeed { get; private set; }   // what sails will read later

    [Header("Island breezes")]
    [SerializeField] private float breezeRadius = 800f;   // how far offshore islands affect the wind
    [SerializeField] private float breezeStrength = 6f;   // speed added at the shoreline

    [System.Serializable]
    public struct SeasonWind
    {
        public float prevailingHeading;   // the direction the wind settles towards
        [Range(0f, 1f)] public float pull; // how strongly shifts drift back to it
        public float minSpeed, maxSpeed;
    }
    [SerializeField] private SeasonWind[] seasons = new SeasonWind[4]; // Spring, Summer, Fall, Winter

    private void Start()
    {
        if (target == null) target = Camera.main.transform;
        zone = GetComponent<WindZone>();
        currentWindHeading = Random.Range(0f, 360f);
        currentWindSpeed = Random.Range(minSpeed, maxSpeed);
        PickNextShift(clock.TotalHours);
    }

    private void LateUpdate()
    {
        double now = clock.TotalHours;
        if (now >= shiftEnd) PickNextShift(now);

        float t = (float)((now - shiftStart) / (shiftEnd - shiftStart));
        t = Mathf.SmoothStep(0f, 1f, t);

        currentWindHeading = Mathf.LerpAngle(fromHeading, toHeading, t);
        currentWindHeading = Mathf.Repeat(currentWindHeading, 360f);
        currentWindSpeed = Mathf.Lerp(fromSpeed, toSpeed, t);

        if (now >= nextGust && now >= gustEnd)
        {
            gustStart = now;
            gustEnd = now + Random.Range(0.02f, 0.08f);      // ~1–5 real seconds at 60 s/hour
            gustStrength = Random.Range(gustMin, gustMax);
            nextGust = gustEnd + Random.Range(0.1f, 0.5f);   // calm gap before the next one
        }

        float g = 0f;
        if (now < gustEnd)
        {
            float u = (float)((now - gustStart) / (gustEnd - gustStart));
            g = Mathf.Sin(u * Mathf.PI) * gustStrength;      // swell up, then die away
        }

        EffectiveSpeed = currentWindSpeed * (1f + g);

        Vector3 w = SampleWind(target != null ? target.position : transform.position);
        float local = w.magnitude;
        Vector3 steadyDir = Quaternion.Euler(0f, 90f - crestDir, 0f) * Vector3.forward;   // back from Crest's +X angle to a heading
        transform.rotation = Quaternion.LookRotation(steadyDir);
        zone.windMain = local / maxSpeed;
        zone.windPulseMagnitude = 0.5f + g;

        Vector3 steadyVec = SampleWind(target.position, false);
        float steady = steadyVec.magnitude * crestWindScale;
        float k = 1f - Mathf.Exp(-Time.deltaTime / crestResponseSeconds);

        if (crestSpeed < 0f) crestSpeed = steady;
        crestSpeed = Mathf.Lerp(crestSpeed, steady, k);

        float dirTarget = Mathf.Atan2(steadyVec.z, steadyVec.x) * Mathf.Rad2Deg;   // Crest measures from +X
        crestDir = float.IsNaN(crestDir) ? dirTarget : Mathf.LerpAngle(crestDir, dirTarget, k);


        var water = WaveHarmonic.Crest.WaterRenderer.Instance;
        if (water != null) water.WindSpeed = crestSpeed;
        if (water != null) water.WindDirection = crestDir;
    }

    private void PickNextShift(double now)
    {
        SeasonWind s = seasons[(int)clock.CurrentSeason];

        fromHeading = currentWindHeading; fromSpeed = currentWindSpeed;

        float veer = currentWindHeading + Random.Range(-40f, 40f);
        toHeading = Mathf.LerpAngle(veer, s.prevailingHeading, s.pull);   // wander, but drift home
        toSpeed = Random.Range(s.minSpeed, s.maxSpeed);

        shiftStart = now;
        shiftEnd = now + Random.Range(2f, 7f);
    }

    private Vector3 Breeze(Vector3 pos)
    {
        IslandMaster nearest = null; float best = breezeRadius;
        foreach (var bm in BiomeMaster.Active)
            if (bm is IslandMaster im && im.resolved)
            {
                Vector3 d = im.transform.position - pos; d.y = 0f;
                float dist = d.magnitude;
                if (dist < best) { best = dist; nearest = im; }
            }
        if (nearest == null) return Vector3.zero;

        Vector3 toIsland = nearest.transform.position - pos; toIsland.y = 0f; toIsland.Normalize();
        float proximity = 1f - best / breezeRadius;                       // 1 at the island, 0 at the edge

        // +1 midday (sea breeze, blows onshore) … −1 small hours (land breeze, blows offshore)
        float dayNight = Mathf.Cos((clock.HourOfDay - 14f) / 24f * 2f * Mathf.PI);

        return toIsland * (dayNight * proximity * breezeStrength);
    }

    public Vector3 SampleWind(Vector3 worldPos, bool includeGust = true)
    {
        float speed = includeGust ? EffectiveSpeed : currentWindSpeed;
        Vector3 baseWind = Quaternion.Euler(0f, currentWindHeading, 0f) * Vector3.forward * speed;
        return baseWind + Breeze(worldPos);
    }
}
