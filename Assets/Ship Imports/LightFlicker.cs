using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Flickering candle / torch / lantern light.
///
/// Lit state comes from one of three places, set per light by <see cref="mode"/>:
///  - NightOnly: follows the world's day/night. Something calls LightFlicker.SetNight(bool) at dusk and dawn.
///  - AlwaysOn:  lit from spawn (cave braziers, ritual sites).
///  - Manual:    only changes when told to via SetLit (player's lantern, trigger volumes).
///
/// The desired state is set, never toggled, so a missed or doubled event can't leave a light inverted.
/// Lights switch at a random delay so a town doesn't flip in one frame.
/// The component disables itself while dark, so unlit lights cost nothing per frame.
/// Pooled (MM2) lights stay registered while inactive and are kept in sync, so they reappear in the right state.
/// </summary>
public class LightFlicker : MonoBehaviour
{
    public enum Mode { NightOnly, AlwaysOn, Manual }

    [Tooltip("Light to flicker. Leave empty to use the Light on this object.")]
    [FormerlySerializedAs("light"), FormerlySerializedAs("targetLight")]
    [SerializeField] private Light targetLight;

    [Tooltip("Optional glow/flame mesh that switches with the light. Assign only the glowing part, not the lantern body.")]
    [FormerlySerializedAs("meshRend")]
    [SerializeField] private Renderer flameRenderer;

    [SerializeField] private Mode mode = Mode.NightOnly;

    [Header("Flicker")]
    [SerializeField] private float minIntensity = 0.6f;
    [SerializeField] private float maxIntensity = 1f;
    [Tooltip("Speed of the slow sway. Candle ~2, lantern ~3, torch ~5.")]
    [Min(0f)] [SerializeField] private float flickerSpeed = 3f;
    [Tooltip("Fast crackle layered on the sway. 0 = smooth lantern, 1 = sputtering torch.")]
    [Range(0f, 1f)] [SerializeField] private float jitter = 0.15f;

    [Header("Switching")]
    [Tooltip("Dusk/dawn switches land after a random 0..this many seconds.")]
    [Min(0f)] [SerializeField] private float maxSwitchDelay = 15f;

    // ---- shared state ----
    private static readonly List<LightFlicker> all = new List<LightFlicker>();
    private static bool isNight;
    public static bool IsNight => isNight;

    // ---- per light ----
    private float seed;
    private bool lit;
    private bool pending;
    private bool pendingLit;
    private float switchAt;

    public bool IsLit => lit;

    // Clears statics when domain reload is off (Enter Play Mode Options)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        all.Clear();
        isNight = false;
    }

    // ---------------- World hook ----------------

    /// <summary>Call at dusk (true) and dawn (false), and once on load with instant = true.</summary>
    public static void SetNight(bool night, bool instant = false)
    {
        if (night == isNight && !instant) return;
        isNight = night;

        for (int i = all.Count - 1; i >= 0; i--)
        {
            var l = all[i];
            if (l == null) { all.RemoveAt(i); continue; }
            if (l.mode == Mode.NightOnly) l.SetLit(night, instant ? 0f : l.maxSwitchDelay);
        }
    }

    // ---------------- Lifecycle ----------------

    private void Awake()
    {
        if (targetLight == null) targetLight = GetComponent<Light>();
        if (targetLight == null)
        {
            Debug.LogWarning($"LightFlicker on {name} has no Light.", this);
            enabled = false;
            return;
        }

        seed = Random.value * 100f;   // own phase, so neighbouring lights don't pulse together
        all.Add(this);

        bool startLit = mode switch
        {
            Mode.NightOnly => isNight,
            Mode.AlwaysOn => true,
            _ => targetLight.enabled,   // Manual: keep whatever the prefab was set to
        };
        Apply(startLit);
    }

    private void OnDestroy() => all.Remove(this);

    // ---------------- Control ----------------

    /// <summary>Set the light on or off, optionally after a random 0..maxDelay seconds.</summary>
    public void SetLit(bool on, float maxDelay = 0f)
    {
        if (targetLight == null) return;

        if (maxDelay <= 0f || !gameObject.activeInHierarchy)
        {
            Apply(on);   // inactive (pooled) lights just snap
            return;
        }

        pending = true;
        pendingLit = on;
        switchAt = Time.time + Random.Range(0f, maxDelay);
        enabled = true;   // wake Update so it can apply the switch
    }

    private void Apply(bool on)
    {
        lit = on;
        pending = false;
        targetLight.enabled = on;
        //if (flameRenderer != null) flameRenderer.enabled = on;
        if (!on) targetLight.intensity = minIntensity;
        enabled = on;   // nothing to animate while dark
    }

    // ---------------- Flicker ----------------

    private void Update()
    {
        if (pending && Time.time >= switchAt)
        {
            Apply(pendingLit);
            if (!lit) return;
        }
        if (!lit) return;   // waiting on a delayed switch-on

        // Two noise layers: a slow sway plus a fast crackle. Frame-rate independent and allocation free.
        float t = Time.time * flickerSpeed;
        float sway = Mathf.PerlinNoise(seed, t);
        float crackle = Mathf.PerlinNoise(seed + 37.1f, t * 6f) - 0.5f;
        float k = Mathf.Clamp01(sway + crackle * jitter * 2f);

        targetLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, k);
    }
}
