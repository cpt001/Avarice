using UnityEngine;
using System.Collections;

public class NaturalSlot : MonoBehaviour
{
    public enum SlotType
    {
        Tree,
        Stand,
        Plant,
        HarvestablePlant,
        Rock,
        Scree,
        Quirk,
        Habitat,
        Vent
    }
    public SlotType slotType;

    private bool filled;

    private void OnEnable() => SlotFiller.Register(this);

    private void OnDisable()
    {
        filled = false;
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
    }

    // Called by SlotFiller. Returns false if the IM isn't resolved yet (try again later).
    public bool TryFill()
    {
        if (filled) return true;
        IslandMaster im = FindResolvedIM();
        if (im == null) return false;
        Fill(im.biome);
        filled = true;
        return true;
    }

    private void Fill(BiomeScriptObjs b)
    {
        if (b == null) return;
        // Hash in MapMagic-local space, so a floating-origin shift (which moves the MapMagic root) never changes the seed.
        var mm = GetComponentInParent<MapMagic.Core.MapMagicObject>();
        Vector3 p = mm != null ? mm.transform.InverseTransformPoint(transform.position) : transform.position;

        int hash = (Mathf.RoundToInt(p.x * 10f) * 73856093) ^ (Mathf.RoundToInt(p.z * 10f) * 19349663);
        GameObject prefab = b.Pick(slotType, new System.Random(hash));
        if (prefab != null) Instantiate(prefab, transform);
    }

    private IslandMaster FindResolvedIM()
    {
        var tile = GetComponentInParent<MapMagic.Terrains.TerrainTile>();
        if (tile == null) return null;
        foreach (var im in tile.GetComponentsInChildren<IslandMaster>())   // skips inactive losers by default
            if (im.resolved) return im;
        return null;
    }
}
