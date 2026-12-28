using MapMagic.Core;
using System.Collections.Generic;
using UnityEngine;

public class SeaMaster : BiomeMaster
{
    public SeaBiome seaBiome;
    public TerritoryOwnership allegiance;


    private MapMagicObject mmObject;
    private Transform terrainTile;

    private void Start()
    {
        if (isActiveAndEnabled)
        {
            terrainTile = transform.parent.parent;
            IsolateSeaMaster();

            var main = terrainTile.Find("Main Terrain");
            if (main != null)
            {
                main.gameObject.layer = LayerMask.NameToLayer("Terrain");

            }
            //Debug.Log("Tile status: " + terrainTile.GetComponent<MapMagic.Terrains.TerrainTile>().)
            //attachedTileStatus = transform.parent.parent.GetComponent<MapMagic.Terrains.TerrainTile>();
            //Not sure what to access to view changes right now -- Its in terrainTile script, but not sure what variable <-- this is related to the render status
        }
    }

    private void IsolateSeaMaster()
    {
        // Gather this tile's IMs, including this one
        mmObject = GetComponentInParent<MapMagicObject>();
        List<SeaMaster> candidates = new List<SeaMaster>();
        foreach (Transform t in transform.parent)
        {
            SeaMaster sm = t.GetComponent<SeaMaster>();
            if (sm != null) candidates.Add(sm);
        }

        // Stable order: biome first, then position as a tiebreaker
        candidates.Sort((a, b) =>
        {
            int byBiome = a.seaBiome.CompareTo(b.seaBiome);
            if (byBiome != 0) return byBiome;
            return a.transform.position.x.CompareTo(b.transform.position.x);
        });

        // Seed from world seed + tile coordinate (integer math, stable across runs)
        Vector2Int tile = new Vector2Int(
            Mathf.FloorToInt(transform.position.x / mmObject.tileSize.x),
            Mathf.FloorToInt(transform.position.z / mmObject.tileSize.z));
        int seed = mmObject.graph.random.Seed ^ (tile.x * 73856093) ^ (tile.y * 19349663);

        // Group candidates by biome; candidates is already sorted, so insertion order is stable
        var groups = new Dictionary<SeaBiome, List<SeaMaster>>();
        foreach (var sm in candidates)
        {
            if (!groups.TryGetValue(sm.seaBiome, out var list))
                groups[sm.seaBiome] = list = new List<SeaMaster>();
            list.Add(sm);
        }

        // Biggest group wins (ties go to the first biome in sort order, deterministic)
        List<SeaMaster> best = null;
        foreach (var kv in groups)
            if (best == null || kv.Value.Count > best.Count) best = kv.Value;

        // Seeded pick inside the winning group
        SeaMaster winner = best[new System.Random(seed).Next(best.Count)];

        if (winner == this) resolved = true;
        else gameObject.SetActive(false);
    }
}
