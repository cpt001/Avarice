// Avarice dev tool: jump the world clock forward to a chosen moment.
// Play mode only. Use the component's ⋮ menu (or right-click its header) → "Snap/...".
//
// How it works: it fast-forwards the clock one small step per frame, lets your own
// controllers (CelestialController, TideController) update normally, and watches the
// results until the moment it wants arrives. So it never has to know your formulas.
//
// ADAPT ME: the one line inside AdvanceClock() must call whatever WorldClock uses to move time.
using System.Collections;
using UnityEngine;

public class TimeSnapper : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WorldClock clock;
    [SerializeField] private CelestialController celestial;
    [SerializeField] private Light sunLight;
    [SerializeField] private Transform water;          // the Crest WaterRenderer that TideController moves

    [Header("Search")]
    [SerializeField] private float tideStepHours = 0.1f;   // fine steps: tides turn every ~6 h
    [SerializeField] private float moonStepHours = 1f;     // coarse steps: phases change over days
    [SerializeField] private float maxSearchDays = 60f;
    [SerializeField] private float dayElevation = 0.15f;   // sun height (sin) counted as "day"
    [SerializeField] private float nightElevation = -0.15f;// and as "night"

    private Coroutine running;

    // ---------- ADAPT ME ----------
    private void AdvanceClock(float hours)
    {
        clock.AddHours(hours);   // <- replace with your WorldClock's way of adding time
    }
    // ------------------------------

    private float TideY => water.position.y;
    private float SunElevation => -sunLight.transform.forward.y;               // >0 = sun above horizon
    // Assumes MoonPhase 0 = new, 0.5 = full. Flip if your phase is the other way round.
    private float MoonFullness => 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * celestial.MoonPhase);

    private bool IsDay => SunElevation > dayElevation;
    private bool IsNight => SunElevation < nightElevation;

    [ContextMenu("Snap/High Tide")] void HighTide() => Go(Peak(() => TideY, true, null, tideStepHours, "High tide"));
    [ContextMenu("Snap/Low Tide")] void LowTide() => Go(Peak(() => TideY, false, null, tideStepHours, "Low tide"));
    [ContextMenu("Snap/High Tide (Day)")] void HighTideDay() => Go(Peak(() => TideY, true, () => IsDay, tideStepHours, "High tide, day"));
    [ContextMenu("Snap/High Tide (Night)")] void HighTideNight() => Go(Peak(() => TideY, true, () => IsNight, tideStepHours, "High tide, night"));
    [ContextMenu("Snap/Low Tide (Day)")] void LowTideDay() => Go(Peak(() => TideY, false, () => IsDay, tideStepHours, "Low tide, day"));
    [ContextMenu("Snap/Low Tide (Night)")] void LowTideNight() => Go(Peak(() => TideY, false, () => IsNight, tideStepHours, "Low tide, night"));
    [ContextMenu("Snap/New Moon")] void NewMoon() => Go(Peak(() => MoonFullness, false, null, moonStepHours, "New moon"));
    [ContextMenu("Snap/Full Moon")] void FullMoon() => Go(Peak(() => MoonFullness, true, null, moonStepHours, "Full moon"));
    [ContextMenu("Snap/Stop")] void Stop() { if (running != null) StopCoroutine(running); running = null; }

    private void Go(IEnumerator search)
    {
        if (!Application.isPlaying) { Debug.LogWarning("TimeSnapper only works in Play mode."); return; }
        if (!clock || !celestial || !sunLight || !water) { Debug.LogWarning("TimeSnapper: assign all four references."); return; }
        Stop();
        running = StartCoroutine(search);
    }

    // Steps forward until 'value' turns over (a peak if findMax, a trough if not),
    // at a moment where 'condition' holds (or any moment if condition is null).
    private IEnumerator Peak(System.Func<float> value, bool findMax, System.Func<bool> condition, float stepHours, string label)
    {
        float searched = 0f;
        float limit = maxSearchDays * 24f;

        yield return new WaitForEndOfFrame();           // read a settled starting value
        float previous = value();
        bool movingRightWay = false;                    // must see it head towards the peak first

        while (searched < limit)
        {
            AdvanceClock(stepHours);
            searched += stepHours;
            yield return new WaitForEndOfFrame();       // controllers have updated by now

            float current = value();
            bool towards = findMax ? current > previous : current < previous;

            if (towards) movingRightWay = true;
            else if (movingRightWay)                    // just passed the turning point
            {
                if (condition == null || condition())
                {
                    AdvanceClock(-stepHours);           // step back onto the peak itself
                    Debug.Log($"TimeSnapper: {label} found after {searched / 24f:F1} days.");
                    running = null;
                    yield break;
                }
                movingRightWay = false;                 // right peak, wrong time of day: keep looking
            }
            previous = current;
        }

        Debug.LogWarning($"TimeSnapper: no {label} within {maxSearchDays} days.");
        running = null;
    }
}