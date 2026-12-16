using UnityEngine;
using System.Collections;

[System.Serializable] public class WeightedPrefab { public GameObject prefab; public float weight = 1f; }
[System.Serializable] public class SlotTable { public NaturalSlot.SlotType natSlotType; public WeightedPrefab[] entries; [Range(0f, 1f)] public float fillChance = 1f; }

[CreateAssetMenu(menuName = "Avarice/Biome")]
public class BiomeScriptObjs : ScriptableObject
{
    [Header("Water & Air")]
    public Color waterAbsorption = Color.white;
    public Color waterScattering = Color.white;
    //public Color waterFoamTint = Color.white;
    public Color fogTint = Color.white;
    [Min(0f)] public float fogDensityMultiplier = 1f;

    public TerrainLayer[] groundLayers;
    public SlotTable[] tables;

    public GameObject Pick(NaturalSlot.SlotType type, System.Random rng)
    {
        SlotTable table = null;
        foreach (var t in tables)
        {
            if (t.natSlotType == type) 
            { 
                table = t; 
                break; 
            }

        }
        if (table == null || table.entries == null || table.entries.Length == 0)
        {
            return null;
        }

        float total = 0f;
        foreach (var e in table.entries)
        {
            total += e.weight;
        }

        if (total <= 0f)
        {
            return null;
        }

        if (rng.NextDouble() > table.fillChance)
        {
            return null;                 // this slot stays empty
        }

        float roll = (float)(rng.NextDouble() * total);

        foreach (var e in table.entries)
        {
            roll -= e.weight;
            if (roll < 0f)
            {
                return e.prefab;
            }
        }
        return table.entries[table.entries.Length - 1].prefab;
    }
}
