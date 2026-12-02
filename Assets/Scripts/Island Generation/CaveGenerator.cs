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

        float radius = baseRadius * transform.localScale.x;
        List<Vector3> pts = SampleRim(transform.position, radius, rimSamples);
        BuildRim(pts);
        // next: lip height -> cave type check, then the throat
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
            for (float r = radius * 1.05f; r < radius * 1.6f; r += 0.5f)
            {
                Vector3 p = center + dir * r;
                if (Physics.Raycast(p + Vector3.up * 500f, Vector3.down, out var hit, 1000f, terrainMask))
                {
                    pts.Add(hit.point);
                    break;
                }
            }
        }
        return pts;
    }

    private void BuildRim(List<Vector3> pts)
    {
        if (pts.Count < 3) return;
        rim = Instantiate(rimPrefab, transform);
        var container = rim.GetComponent<SplineContainer>();
        var knots = new List<BezierKnot>();
        foreach (Vector3 p in pts)
        {
            knots.Add(new BezierKnot(rim.transform.InverseTransformPoint(p)));
        }
        container.Spline.Knots = knots;
        container.Spline.Closed = true;
        container.Spline.SetTangentMode(TangentMode.AutoSmooth);
        rim.SetActive(true);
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
