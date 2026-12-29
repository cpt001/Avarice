using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Splines;
using System.Collections;

public class CaveGenerator : MonoBehaviour
{
    public enum CaveType
    {
        Moist,
        Submerged,
        Volcanic,
        Crypt,
        Mineshaft,
        Rocky,
        Cenote,
        City,
        Temple,

        SeaCave,
        Saltpetre,
        SmugglerCove,
        Ossuary,
    }
    public CaveType caveType;

    public bool active;
    public bool abandoned;
    public bool flooded;
    public bool collapsed;
    public bool haunted;

    public GameObject rimPrefab;
    [SerializeField] float rimInset = 1.0f;   // pull the rim over the hole edge
    [SerializeField] float rimSink = 0.5f;   // bed it into the ground
    private Terrain terrain;

    private void OnEnable() => StartCoroutine(Setup());
    private void OnDisable() { if (rim) Destroy(rim); rim = null; }   // MM2 pooling

    private IEnumerator Setup()
    {
        IslandMaster im = null;
        while (im == null)
        {
            im = FindResolvedIM();
            if (im == null)
            {
                yield return new WaitForSeconds(0.2f);
            }
        }
        yield return null;   // one extra frame for the collider to catch up

        terrain = im.MainTerrain;

        float radius = baseRadius * transform.localScale.x;
        List<Vector3> pts = SampleRim(transform.position, radius, rimSamples);
        BuildRim(pts);

        // Lowest rim point = the lip (where you'd step in); highest = deepest into the hill
        Vector3 lowest = pts[0], highest = pts[0];
        foreach (var p in pts)
        {
            if (p.y < lowest.y) lowest = p;
            if (p.y > highest.y) highest = p;
        }

        float lipHeight = lowest.y;                       // feeds lowElevation/highElevation in BuildPath
        Vector3 inward = highest - lowest; inward.y = 0f;
        inward = inward.sqrMagnitude > 0.01f ? inward.normalized : transform.forward;   // flat ground: any direction    
    }



    struct CaveProfile { public float exponent, bevel, roughness; public bool flatFloor; }
    CaveProfile GetProfile(CaveType t)
    {
        switch (t)
        {
            case CaveType.Crypt:
            case CaveType.Mineshaft:
            case CaveType.City:
            case CaveType.Temple:
            case CaveType.Ossuary:
                return new CaveProfile { exponent = 5f, bevel = 0f, roughness = 0.1f, flatFloor = true };
            case CaveType.SmugglerCove:
            case CaveType.Saltpetre:
                return new CaveProfile { exponent = 3f, bevel = 0.3f, roughness = 0.25f };
            default:
                return new CaveProfile { exponent = 2f, bevel = 0.4f, roughness = 0.4f };
        }
    }

    [SerializeField] LayerMask terrainMask;
    [SerializeField] float baseRadius = 10f;   // matches the Stroke radius
    [SerializeField] int rimSamples = 20;
    private GameObject rim;
    private GameObject cave;

    private List<Vector3> SampleRim(Vector3 center, float radius, int samples)
    {
        var pts = new List<Vector3>();
        for (int i = 0; i < samples; i++)
        {
            float a = i * Mathf.PI * 2f / samples;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));

            // CHANGED: start inside the hole (0.6) so every ray walks out to the real edge
                for (float r = radius * 0.6f; r < radius * 1.6f; r += 0.5f)
            {
                Vector3 p = center + dir * r;
                if (IsSolid(terrain, p) && Physics.Raycast(p + Vector3.up * 500f, Vector3.down, out var hit, 1000f, terrainMask))
                {
                    // NEW: pull the knot back over the edge and bed it slightly into the ground
                    Vector3 inward = center - hit.point; inward.y = 0f; inward.Normalize();
                    pts.Add(hit.point + inward * rimInset + Vector3.down * rimSink);
                    break;
                }
            }
        }
        return pts;
    }

    private void BuildRim(List<Vector3> pts)
    {
        var container = GetComponent<SplineContainer>();
        var knots = new List<BezierKnot>();
        foreach (Vector3 p in pts)
            knots.Add(new BezierKnot(transform.InverseTransformPoint(p)));   // this object's space now, not the rim's
        container.Spline.Knots = knots;
        container.Spline.Closed = true;
        container.Spline.SetTangentMode(TangentMode.AutoSmooth);
        GetComponent<SplineExtrude>().Rebuild();
    }

    private bool IsSolid(Terrain t, Vector3 world)
    {
        var td = t.terrainData;
        Vector3 local = world - t.transform.position;
        int res = td.holesResolution;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / td.size.x * res), 0, res - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / td.size.z * res), 0, res - 1);
        return td.GetHoles(x, z, 1, 1)[0, 0];   // true = ground, false = hole
    }

    private IslandMaster FindResolvedIM()
    {
        var tile = GetComponentInParent<MapMagic.Terrains.TerrainTile>();
        if (tile == null) return null;
        foreach (var im in tile.GetComponentsInChildren<IslandMaster>())   // skips inactive losers by default
            if (im.resolved) return im;
        return null;
    }

    [SerializeField] private int minSteps = 10, maxSteps = 25;
    [SerializeField] private float minStep = 2f, maxStep = 4f;
    [SerializeField] private float lowElevation = 10f, highElevation = 150f;
    [SerializeField] private float cover = 100f;
    [SerializeField] private float minRock = 3f;

    struct PathPoint
    {

        public Vector3 pos;
        public float allowedCeiling;
    }

    private List<PathPoint> BuildPath(Vector3 start, Vector3 inward, float lipHeight, System.Random rng)
    {
        var path = new List<PathPoint> { new PathPoint { pos = start, allowedCeiling = cover - minRock } };
        float t = Mathf.InverseLerp(lowElevation, highElevation, lipHeight);   // 0 = low entrance, 1 = high
        float pitchMin = Mathf.Lerp(-15f, -10f, t);   // degrees; negative = downward
        float pitchMax = Mathf.Lerp(-5f, 10f, t);   // high caves may climb a little


        Vector3 flat = new Vector3(inward.x, 0f, inward.z).normalized;
        Vector3 pos = start;
        int steps = rng.Next(minSteps, maxSteps + 1);


        for (int i = 0; i < steps; i++)
        {
            float yaw = Mathf.Lerp(-15f, 15f, (float)rng.NextDouble());
            float pitch = Mathf.Lerp(pitchMin, pitchMax, (float)rng.NextDouble());
            float len = Mathf.Lerp(minStep, maxStep, (float)rng.NextDouble());

            flat = Quaternion.AngleAxis(yaw, Vector3.up) * flat;               // turn left/right
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            Vector3 heading = Quaternion.AngleAxis(-pitch, right) * flat;      // tilt from horizontal

            pos += heading * len;

            // ceiling check goes here: measure cover -> squash / drop / end (break)

            path.Add(new PathPoint { pos = pos, allowedCeiling = cover - minRock });
        }


        return path;
    }
    ///Todo
    ///Rebuild with following parameters:
    ///Get each point on rim, store as list<v3>
    ///Pick direction - trend down, unless aiming for another cave entrance. 
    ///Raycast center in direction, check clearance.
    ///Raycast from 4 furthest points, check clearance, adjust if impact.


}
