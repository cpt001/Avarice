using System.Collections.Generic;
using UnityEngine;

public class BiomeMaster : MonoBehaviour
{
    public enum IslandBiome
    {
        Desert,
        Swamp,
        Jungle,
        DormantVolcano,
        ActiveVolcano,
        Tundra,
        Ethereal,
        Deadlands,
    }

    public enum SeaBiome
    {
        CoralReef,
        KelpForest,
        ShipGraveyard,
        SeagrassMeadows,
        Dunes,
        Volcanic,
        BioluminescentAbyss,
    }

    public enum TerritoryOwnership
    {
        Wild,
        Faction1,
        Faction2,
        Faction3,

    }

    public BiomeScriptObjs biome;
    public bool resolved;

    public static readonly List<BiomeMaster> Active = new List<BiomeMaster>();
    protected virtual void OnEnable() => Active.Add(this);
    protected virtual void OnDisable() => Active.Remove(this);
}
