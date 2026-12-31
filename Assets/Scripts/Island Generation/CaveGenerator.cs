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

    [Header("Rim")]
    [SerializeField] private LayerMask terrainMask;
    [SerializeField] private float baseRadius = 10f;    // matches the Stroke radius
    [SerializeField] private int rimSamples = 48;
    [SerializeField] private float rimInset = 0f;       // pull the rim over the hole edge
    [SerializeField] private float rimSink = 0.5f;      // bed it into the ground

    [Header("Path")]
    [SerializeField] private int minSteps = 10, maxSteps = 25;
    [SerializeField] private float minStep = 2f, maxStep = 4f;
    [SerializeField] private float lowElevation = 10f, highElevation = 150f;
    [SerializeField] private float minRock = 3f;          // rock needed above the tunnel's roof
    [SerializeField] private float tunnelRadius = 3f;     // base half-size of the tunnel
    [SerializeField] private int maxEntrySteps = 8;       // safety cap on the entry dive
    [SerializeField] private float maxEntryPitch = -75f;  // steepest the entry may get
    [SerializeField] private float entryPitch = -30f;     // shaft angle while under the hole
    [SerializeField] private float entryStep = 4f;        // longer steps to clear the hole quickly
    [SerializeField] private float maxTurn = 25f;          // max yaw swing from the path noise
    [SerializeField] private float maxDrift = 60f;         // slow wander of the overall bearing

    [Header("Cave shape")]
    [SerializeField] private MeshFilter caveMesh;         // child with MeshFilter + MeshRenderer
    [SerializeField] private float funnelDrop = 1.5f;     // tuck the top ring under the rim tube
    [SerializeField] private float mouthRadius = 2.0f;    // size multiplier at the mouth
    [SerializeField] private float deepRadius = 0.8f;     // size multiplier at the far end
    [SerializeField] private float wobble = 0.25f;        // ± smooth size variation
    [SerializeField] private float wobbleFreq = 0.35f;    // how quickly the size changes along the cave
    [SerializeField] private int maxChambers = 2;
    [SerializeField] private float chamberSize = 1.2f;    // extra size at a chamber's centre (1.2 = +120%)
    [SerializeField] private float chamberLength = 2.5f;  // chamber length, in rings
    [SerializeField] private bool flipCave = false;       // tick if the cave is invisible from inside
    [SerializeField] private float wallSkin = 1f;   // minimum rock between a cave wall and the surface
    [SerializeField] private float seaLevelY = 8f;   // dry caves end at the coast.

    [Header("Mouth & ending")]
    [SerializeField] private int funnelRings = 3;        // in-between rings from the terrain edge to the tunnel
    [SerializeField] private float mouthCarry = 6f;      // rings over which the mouth's shape fades into the tunnel
    [SerializeField] private float facetNoise = 0.12f;   // ± per-vertex variation (faceted walls)
    [SerializeField] private float facetScale = 1.5f;    // facet frequency around the ring
    [SerializeField] private float facetFreq = 0.4f;     // facet frequency along the tunnel
    [SerializeField] private int taperRings = 4;         // rings the end pinches over
    [SerializeField] private float endRadius = 0.15f;    // last ring's size, as a fraction of the tunnel radius
    [SerializeField] private MeshFilter clipMesh;        // CaveClip child for Crest (optional)
    [SerializeField] private float mouthChamberScale = 0.2f;   // chamber size near the mouth, as a fraction of Chamber Size
    [SerializeField] private float capDepth = 2.5f;      // how far a collapsed cap sinks at the centre
    [SerializeField] private float capRubble = 0.4f;     // ± lumpiness of the rubble

    [Header("Debug")]
    [SerializeField] private bool drawDebug = true;

    private Terrain terrain;
    private int coverIndex = -1;                          // first path point that's properly underground

    struct PathPoint
    {
        public Vector3 pos;
        public float allowedCeiling;                      // rock above the roof at this point
    }

    //private void OnEnable() => StartCoroutine(Setup());
    private void OnDisable()
    {
        if (caveMesh != null && caveMesh.sharedMesh != null) Destroy(caveMesh.sharedMesh);   // MM2 pooling
    }

    private void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.U)) StartCoroutine(Setup());   // test trigger
    }

    private IEnumerator Setup()
    {
        collapsed = false;
        IslandMaster im = null;
        int tries = 0;
        while (im == null)
        {
            im = FindResolvedIM();
            if (im == null)
            {
                if (++tries > 50) yield break;            // tile never resolved: give up quietly
                yield return new WaitForSeconds(0.2f);
            }
        }
        yield return null;

        terrain = im.MainTerrain;

        // 1. Rim
        float radius = baseRadius * transform.localScale.x;
        var edge = new List<Vector3>();
        List<Vector3> pts = SampleRim(transform.position, radius, rimSamples, edge);
        if (pts.Count < 3) yield break;
        BuildRim(pts);

        // 2. Lip and direction
        Vector3 lowest = pts[0], highest = pts[0];
        foreach (var p in pts)
        {
            if (p.y < lowest.y) lowest = p;
            if (p.y > highest.y) highest = p;
        }
        float lipHeight = lowest.y;
        Vector3 start = new Vector3(transform.position.x, lipHeight, transform.position.z);
        Vector3 inward = highest - start; inward.y = 0f;
        inward = inward.sqrMagnitude > 0.01f ? inward.normalized : transform.forward;

        // 3. Seeded path
        var mm = GetComponentInParent<MapMagic.Core.MapMagicObject>();
        Vector3 local = mm.transform.InverseTransformPoint(transform.position);
        int seed = Mathf.FloorToInt(local.x) * 73856093 ^ Mathf.FloorToInt(local.z) * 19349663;
        var rng = new System.Random(seed);

        List<PathPoint> path = null;
        float[] tryAngles = { 0f, 45f, -45f, 90f, -90f };
        foreach (float ang in tryAngles)
        {
            path = BuildPath(start, Quaternion.AngleAxis(ang, Vector3.up) * inward, lipHeight, rng);
            if (path != null) break;
        }
        if (path == null) { BuildCollapsedCap(edge); yield break; }   // no tunnel fits: collapsed cave

        if (drawDebug)
        {
            Debug.DrawRay(start, inward * 10f, Color.cyan, 60f);
            for (int i = 1; i < path.Count; i++)
                Debug.DrawLine(path[i - 1].pos, path[i].pos, Color.magenta, 60f);
        }

        // 4. One mesh: rim funnel + tunnel
        BuildCaveMesh(edge, path, rng);
    }

    // ---------------- Rim ----------------

    private List<Vector3> SampleRim(Vector3 center, float radius, int samples, List<Vector3> edgeOut)
    {
        var pts = new List<Vector3>();
        for (int i = 0; i < samples; i++)
        {
            float a = i * Mathf.PI * 2f / samples;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));

            // start inside the hole so every ray walks out to the real edge
            for (float r = radius * 0.3f; r < radius * 2.5f; r += 0.5f)
            {
                Vector3 p = center + dir * r;
                if (IsSolid(terrain, p) && Physics.Raycast(p + Vector3.up * 500f, Vector3.down, out var hit, 1000f, terrainMask))
                {
                    Vector3 toCenter = center - hit.point; toCenter.y = 0f; toCenter.Normalize();
                    edgeOut.Add(hit.point);                                              // exact terrain edge
                    pts.Add(hit.point + toCenter * rimInset + Vector3.down * rimSink);  // rim tube knot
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
            knots.Add(new BezierKnot(transform.InverseTransformPoint(p)));
        container.Spline.Knots = knots;
        container.Spline.Closed = true;
        container.Spline.SetTangentMode(TangentMode.AutoSmooth);
        GetComponent<SplineExtrude>().Rebuild();
    }

    // ---------------- Path ----------------

    private List<PathPoint> BuildPath(Vector3 start, Vector3 inward, float lipHeight, System.Random rng)
    {
        var path = new List<PathPoint> { new PathPoint { pos = start, allowedCeiling = 0f } };
        coverIndex = -1;

        float t = Mathf.InverseLerp(lowElevation, highElevation, lipHeight);   // 0 = low entrance, 1 = high
        float pitchMin = Mathf.Lerp(-15f, -10f, t);   // degrees; negative = downward
        float pitchMax = Mathf.Lerp(-5f, 10f, t);     // high caves may climb a little

        Vector3 flat = new Vector3(inward.x, 0f, inward.z).normalized;
        Vector3 baseFlat = flat;
        Vector3 pos = start;
        int steps = rng.Next(minSteps, maxSteps + 1);
        bool underCover = false;
        float noiseSeedPath = (float)rng.NextDouble() * 1000f;
        float caveEntryPitch = entryPitch + Mathf.Lerp(-10f, 10f, (float)rng.NextDouble());   // −30 ± 10
        for (int i = 0; i < steps; i++)
        {
            // still under the open hole? then we're in the entry shaft
            bool inShaft = !underCover && i < maxEntrySteps && !IsSolid(terrain, pos);
            float bearing = !underCover ? 0f                                                           // head straight in until covered
                : (Mathf.PerlinNoise(noiseSeedPath + i * 0.12f, 1.3f) * 2f - 1f) * maxTurn           // bends
                + (Mathf.PerlinNoise(noiseSeedPath + i * 0.03f, 7.7f) * 2f - 1f) * maxDrift;         // slow wander

            float pitch = inShaft ? caveEntryPitch : Mathf.Lerp(pitchMin, pitchMax, (float)rng.NextDouble());
            float len = inShaft ? entryStep : Mathf.Lerp(minStep, maxStep, (float)rng.NextDouble());

            flat = Quaternion.AngleAxis(bearing, Vector3.up) * baseFlat;   // offset from the start bearing, never accumulates
            Vector3 right = Vector3.Cross(Vector3.up, flat);

            bool placed = false;
            float rock = 0f;
            Vector3 candidate = pos;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                Vector3 heading = Quaternion.AngleAxis(-pitch, right) * flat;
                candidate = pos + heading * len;
                if (!InTerrain(candidate)) break;

                // under the hole there's no rock, whatever the heightmap says
                float surface = terrain.SampleHeight(candidate) + terrain.transform.position.y;
                if (drawDebug) Debug.DrawLine(candidate, new Vector3(candidate.x, surface, candidate.z), Color.yellow, 60f);
                bool open = !IsSolid(terrain, candidate);
                rock = open ? 0f : surface - candidate.y - tunnelRadius;
                bool overLand = open || surface > seaLevelY;      // never step out under the sea

                if (inShaft) { if (overLand) { placed = true; if (rock >= minRock) underCover = true; } break; }   // shaft
                if (rock >= minRock && overLand) { placed = true; underCover = true; break; }                       // enough cover

                bool entering = !underCover && i < maxEntrySteps;
                if (entering)
                {
                    pitch = Mathf.Max(pitch - 10f, maxEntryPitch);   // dive a little harder each attempt
                    if (attempt == 2 && overLand && (open || candidate.y < surface - tunnelRadius)) { placed = true; break; }
                }
                else
                {
                    pitch -= 10f;                                     // normal tunnel: gentle correction
                }
                if (drawDebug) Debug.DrawLine(candidate, candidate + Vector3.up * 3f, Color.red, 60f);
            }

            if (!placed)
            {
                if (drawDebug) Debug.DrawLine(pos, pos + Vector3.up * 6f, Color.white, 60f);
                break;                                                // can't stay underground: tunnel ends
            }

            pos = candidate;
            path.Add(new PathPoint { pos = pos, allowedCeiling = rock });
            if (underCover && coverIndex < 0) coverIndex = path.Count - 1;
        }

        if (coverIndex < 0) return null;   // never got under cover: no viable tunnel this way
        return path;
    }

    // ---------------- Mesh ----------------

    private void BuildCaveMesh(List<Vector3> edgePts, List<PathPoint> path, System.Random rng)
    {
        int n = edgePts.Count;
        int first = coverIndex;
        int m = path.Count - first;
        if (caveMesh == null || n < 3 || m < 2) return;

        const float TAU = Mathf.PI * 2f;
        var profile = GetProfile(caveType);
        float e = 2f / profile.exponent;
        float noiseSeed = (float)rng.NextDouble() * 1000f;
        float facetSeed = (float)rng.NextDouble() * 1000f;

        // chambers: x = ring position, y = size; small near the mouth, growing with depth
        var chambers = new List<Vector2>();
        int count = rng.Next(0, maxChambers + 1);
        float cStart = Mathf.Min(mouthCarry, m - 1), cEnd = Mathf.Max(cStart, m - 1 - taperRings);
        for (int c = 0; c < count; c++)
        {
            float pos = Mathf.Lerp(cStart, cEnd, (float)rng.NextDouble());
            float depth = pos / Mathf.Max(1f, m - 1);
            float size = chamberSize * Mathf.Lerp(mouthChamberScale, 1f, depth) * Mathf.Lerp(0.7f, 1f, (float)rng.NextDouble());
            chambers.Add(new Vector2(pos, size));
        }

        Vector3 cA = transform.position;

        // mouth shape: each edge point's distance from the centre, relative to the average
        var shape = new float[n];
        float mean = 0f;
        for (int i = 0; i < n; i++) { Vector3 d = edgePts[i] - cA; d.y = 0f; shape[i] = d.magnitude; mean += shape[i]; }
        mean /= n;
        for (int i = 0; i < n; i++) shape[i] /= mean;

        // ring 0: the terrain edge
        var rim = new Vector3[n];
        Vector3 rimCentre = Vector3.zero;
        for (int i = 0; i < n; i++) { rim[i] = edgePts[i] + Vector3.down * funnelDrop; rimCentre += rim[i]; }
        rimCentre /= n;

        // tunnel rings
        var tunnel = new List<Vector3[]>(m);
        Vector3 prevRight = Vector3.zero, lastTan = Vector3.forward;
        Vector3 prevTan = Vector3.zero, prevPos = Vector3.zero;
        float phase0 = 0f, dirSign = 1f;

        for (int k = 0; k < m; k++)
        {
            int pi = first + k;
            Vector3 c = path[pi].pos;
            Vector3 tan = (pi + 1 < path.Count && pi > 0) ? (path[pi + 1].pos - path[pi - 1].pos).normalized
                        : (pi + 1 < path.Count ? path[pi + 1].pos - c : c - path[pi - 1].pos).normalized;
            lastTan = tan;

            Vector3 right = k == 0 ? Vector3.Cross(Vector3.up, tan) : prevRight - Vector3.Dot(prevRight, tan) * tan;
            if (right.sqrMagnitude < 1e-4f) right = Vector3.Cross(Vector3.forward, tan);
            right.Normalize();
            Vector3 up = Vector3.Cross(tan, right).normalized;
            prevRight = right;

            if (k == 0)
            {
                // line vertex 0 up with rim point 0, and wind the same way as the rim (no folding)
                Vector3 d0 = edgePts[0] - cA; d0.y = 0f;
                d0 -= Vector3.Dot(d0, tan) * tan;
                phase0 = d0.sqrMagnitude > 1e-4f ? Mathf.Atan2(Vector3.Dot(d0, up), Vector3.Dot(d0, right)) : 0f;
                dirSign = Vector3.Dot(tan, c - rimCentre) >= 0f ? 1f : -1f;
            }

            float f = k / (float)(m - 1);
            float r = tunnelRadius * Mathf.Lerp(mouthRadius, deepRadius, f);
            r *= 1f + wobble * (Mathf.PerlinNoise(noiseSeed + k * wobbleFreq, 0.5f) * 2f - 1f);
            foreach (var ch in chambers) { float x = (k - ch.x) / chamberLength; r *= 1f + ch.y * Mathf.Exp(-x * x); }

            int fromEnd = m - 1 - k;                                     // natural ending: pinch closed
            if (fromEnd < taperRings) r *= Mathf.Lerp(endRadius, 1f, Mathf.SmoothStep(0f, 1f, fromEnd / (float)taperRings));
            if (k > 0)
            {
                float turn = Vector3.Angle(prevTan, tan) * Mathf.Deg2Rad;
                float seg = Vector3.Distance(c, prevPos);
                if (turn > 1e-3f) r = Mathf.Min(r, seg / turn * 0.8f);   // ring can't exceed the turn radius
            }
            prevTan = tan; prevPos = c;
            float carry = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / Mathf.Max(1f, mouthCarry)));   // 0 = mouth shape, 1 = plain tunnel

            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i * TAU / n;
                float a = phase0 + dirSign * t;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float px = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), e);
                float py = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), e);
                if (profile.flatFloor) py = Mathf.Max(py, -0.6f);

                float s = Mathf.Lerp(shape[i], 1f, carry);
                float facet = 1f + facetNoise * (Mathf.PerlinNoise(facetSeed + Mathf.Cos(t) * facetScale + k * facetFreq,
                                                                  Mathf.Sin(t) * facetScale + k * facetFreq * 0.61f) * 2f - 1f);
                ring[i] = KeepUnderground(c, c + (right * px + up * py) * (r * s * facet));
            }
            tunnel.Add(ring);
        }

        // all rings: rim → funnel blend → tunnel
        var rings = new List<Vector3[]> { rim };
        for (int j = 1; j <= funnelRings; j++)
        {
            float tt = Mathf.SmoothStep(0f, 1f, j / (funnelRings + 1f));
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++) ring[i] = Vector3.Lerp(rim[i], tunnel[0][i], tt);
            rings.Add(ring);
        }
        rings.AddRange(tunnel);

        // vertices (+1 seam vertex per ring), UVs along the centreline
        Transform tf = caveMesh.transform;
        int stride = n + 1, R = rings.Count;
        var verts = new List<Vector3>(stride * R + 1);
        var uvs = new List<Vector2>(stride * R + 1);
        float along = 0f;
        Vector3 prevC = rimCentre, lastC = rimCentre;
        for (int k = 0; k < R; k++)
        {
            Vector3 cc = Vector3.zero;
            foreach (var p in rings[k]) cc += p;
            cc /= n;
            along += Vector3.Distance(prevC, cc);
            prevC = lastC = cc;
            float v = along / (tunnelRadius * 4f);
            for (int i = 0; i <= n; i++)
            {
                verts.Add(tf.InverseTransformPoint(rings[k][i % n]));
                uvs.Add(new Vector2(i / (float)n, v));
            }
        }

        var tris = new List<int>(n * 6 * R + n * 3);
        for (int k = 0; k < R - 1; k++)
        {
            int ra = k * stride, rb = (k + 1) * stride;
            for (int i = 0; i < n; i++)
            {
                int a0 = ra + i, a1 = ra + i + 1, b0 = rb + i, b1 = rb + i + 1;
                if (!flipCave) tris.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                else tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
            }
        }

        // tip: the pinched end closes to a point slightly ahead, not a flat disc
        int tip = verts.Count;
        verts.Add(tf.InverseTransformPoint(lastC + lastTan * tunnelRadius * 0.5f));
        uvs.Add(new Vector2(0.5f, (along + tunnelRadius * 0.5f) / (tunnelRadius * 4f)));
        int last = (R - 1) * stride;
        for (int i = 0; i < n; i++)
        {
            int v0 = last + i, v1 = last + i + 1;
            if (!flipCave) tris.AddRange(new[] { v0, v1, tip });
            else tris.AddRange(new[] { v0, tip, v1 });
        }

        if (caveMesh.sharedMesh != null) Destroy(caveMesh.sharedMesh);
        var mesh = new Mesh { name = "Cave" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();

        // lighting seam: the duplicated seam vertices share one averaged normal
        var normals = mesh.normals;
        for (int k = 0; k < R; k++)
        {
            int a = k * stride, b = a + n;
            Vector3 nn = (normals[a] + normals[b]).normalized;
            normals[a] = nn; normals[b] = nn;
        }
        mesh.normals = normals;
        mesh.RecalculateBounds();

        caveMesh.sharedMesh = mesh;
        var col = caveMesh.GetComponent<MeshCollider>();
        if (col != null) col.sharedMesh = mesh;
        if (clipMesh != null) clipMesh.sharedMesh = mesh;
    }

    // ---------------- Helpers ----------------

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

    private Vector3 KeepUnderground(Vector3 centre, Vector3 p)
    {
        for (int s = 0; s < 6; s++)
        {
            if (!InTerrain(p)) { p = Vector3.Lerp(centre, p, 0.75f); continue; }
            if (!IsSolid(terrain, p)) return p;                            // over the hole: the mouth must stay open
            float ground = terrain.SampleHeight(p) + terrain.transform.position.y;
            if (p.y <= ground - wallSkin) return p;                        // enough rock above this vertex
            p = Vector3.Lerp(centre, p, 0.75f);                            // pull it in toward the centreline
        }
        return p;
    }

    private void BuildCollapsedCap(List<Vector3> edgePts)
    {
        collapsed = true;
        int n = edgePts.Count;
        if (caveMesh == null || n < 3) return;

        Transform tf = caveMesh.transform;
        Vector3 centre = Vector3.zero;
        foreach (var p in edgePts) centre += p;
        centre /= n;
        centre.y = float.MaxValue;
        foreach (var p in edgePts) centre.y = Mathf.Min(centre.y, p.y);   // bowl hangs off the lowest lip

        float seed = (transform.position.x * 0.137f + transform.position.z * 0.311f) % 1000f;
        float Rubble(Vector3 p) => (Mathf.PerlinNoise(seed + p.x * 0.4f, p.z * 0.4f) * 2f - 1f) * capRubble;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        float[] ringT = { 0f, 0.55f };                     // edge ring, mid ring; centre point after
        float[] ringDrop = { funnelDrop, capDepth * 0.7f };
        foreach (int j in new[] { 0, 1 })
        {
            for (int i = 0; i <= n; i++)
            {
                Vector3 e = edgePts[i % n];
                Vector3 p = Vector3.Lerp(e, new Vector3(centre.x, e.y, centre.z), ringT[j]);
                p.y = Mathf.Lerp(e.y, centre.y, ringT[j]) - ringDrop[j] + (j > 0 ? Rubble(p) : 0f);
                verts.Add(tf.InverseTransformPoint(p));
                uvs.Add(new Vector2(i / (float)n, j * 0.5f));
            }
        }
        int mid = verts.Count;
        Vector3 c = centre + Vector3.down * capDepth;
        c.y += Rubble(c);
        verts.Add(tf.InverseTransformPoint(c));
        uvs.Add(new Vector2(0.5f, 1f));

        int stride = n + 1;
        var tris = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int a0 = i, a1 = i + 1, b0 = stride + i, b1 = stride + i + 1;
            tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
            tris.AddRange(new[] { b0, mid, b1 });
        }

        if (caveMesh.sharedMesh != null) Destroy(caveMesh.sharedMesh);
        var mesh = new Mesh { name = "CaveCap" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();

        // make sure it faces up, whichever way the rim runs
        Vector3 avg = Vector3.zero;
        foreach (var nn in mesh.normals) avg += nn;
        if (tf.TransformDirection(avg).y < 0f)
        {
            for (int t = 0; t < tris.Count; t += 3) (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
        }
        mesh.RecalculateBounds();

        caveMesh.sharedMesh = mesh;
        var col = caveMesh.GetComponent<MeshCollider>();
        if (col != null) col.sharedMesh = mesh;
    }

    private bool InTerrain(Vector3 p)
    {
        Vector3 l = p - terrain.transform.position, s = terrain.terrainData.size;
        return l.x >= 0f && l.z >= 0f && l.x <= s.x && l.z <= s.z;
    }

    ///Todo
    ///Branches: fork a second BuildPath from a chamber, cut the facing wall quads, loft the branch.
    ///Crest clip volumes along the path (except flooded / sea caves / cenotes).
}