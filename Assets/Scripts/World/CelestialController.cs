using UnityEngine;
using static AvariceEvents;

public class CelestialController : MonoBehaviour
{
    [Header("Sun")]
    [SerializeField] private WorldClock clock;
    [SerializeField] private Transform sunRig;
    [SerializeField] private Light sunLight;
    [SerializeField] private float azimuth = -30f;   // tilts the sun's path so it isn't straight overhead

    [Header("Moon")]
    [SerializeField] private Transform moonRig;
    [SerializeField] private Light moonLight;
    [SerializeField] private float lunarCycleDays = 18f;
    [SerializeField] private float nodeCycleDays = 300f;   // ~3 in-game years with 100-day years
    public float MoonPhase { get; private set; }
    public float MoonElevation { get; private set; }

    [Header("Sun by elevation (0 = midnight, 0.5 = horizon, 1 = noon)")]
    [SerializeField] private AnimationCurve sunIntensity = AnimationCurve.EaseInOut(0.45f, 0f, 0.7f, 1.3f);
    [SerializeField] private Gradient sunColour;
    [SerializeField] private AnimationCurve moonIntensity = AnimationCurve.EaseInOut(0.45f, 0f, 0.7f, 1f);
    [SerializeField] private float maxMoonIntensity = 0.25f;

    [Header("Ambient")]
    [SerializeField] private Gradient ambientSky;
    [SerializeField] private Gradient ambientEquator;
    [SerializeField] private Gradient ambientGround;
    [SerializeField] private Gradient fogColour;
    [SerializeField] private AnimationCurve skyExposure;
    [SerializeField] private AnimationCurve reflectionIntensity;
    [SerializeField] private AnimationCurve fogDensity;
    private Material skyMat;
    [SerializeField] private BiomeColorFollower atmosphere;

    [Header("Sun Events")]
    [SerializeField] private float horizonAngle = 0f;
    private bool sunUp;
    private bool sunStateKnown;
    public bool IsSunUp => sunUp;

    private void OnDestroy() { if (skyMat != null) Destroy(skyMat); }
    private void Start()
    {
        if (atmosphere == null) { atmosphere = Camera.main.GetComponent<BiomeColorFollower>(); }
        RenderSettings.sun = sunLight;
        if (RenderSettings.skybox != null)
        {
            skyMat = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyMat;
        }
        else Debug.LogWarning("CelestialController: no skybox assigned in Lighting settings");
    }

    private void LateUpdate()
    {
        //Sun Rotation
        sunRig.rotation = Quaternion.Euler(clock.DayFraction * 360f - 90f, azimuth, 0f);

        float elev = Vector3.Dot(-sunLight.transform.forward, Vector3.up);   // -1 midnight .. 1 noon
        float t = Mathf.InverseLerp(-1f, 1f, elev);                     // 0 .. 1
        float altitude = Mathf.Asin(Mathf.Clamp(elev, -1, 1f)) * Mathf.Rad2Deg;
        UpdateSunEvents(altitude);

        //Sun Lighting
        sunLight.intensity = sunIntensity.Evaluate(t);
        sunLight.color = sunColour.Evaluate(t);
        //sunLight.enabled = sunLight.intensity > 0.01f;   // no shadow cost at night

        //Sky
        RenderSettings.ambientSkyColor = ambientSky.Evaluate(t);
        RenderSettings.ambientEquatorColor = ambientEquator.Evaluate(t);
        RenderSettings.ambientGroundColor = ambientGround.Evaluate(t);

        //Fog
        Color tint = atmosphere ? atmosphere.FogTint : Color.white;
        float dMul = atmosphere ? atmosphere.FogDensityMul : 1f;
        RenderSettings.fogColor = fogColour.Evaluate(t) * atmosphere.FogTint;
        RenderSettings.fogDensity = fogDensity.Evaluate(t) * atmosphere.FogDensityMul;


        //Moon rotation and lighting
        float phase = (float)((clock.TotalHours / 24.0 % lunarCycleDays) / lunarCycleDays); // 0 new .. 0.5 full .. 1 new
        float nodeAngle = (float)(clock.TotalHours / 24.0 / nodeCycleDays) * 360f;
        float moonTilt = Mathf.Sin(nodeAngle * Mathf.Deg2Rad) * 5f;
        float moonAngle = (clock.DayFraction - phase) * 360f - 90f;
        moonRig.rotation = Quaternion.Euler(moonAngle, azimuth + moonTilt, 0f);

        //Moon Lighting
        float fullness = (1f - Mathf.Cos(phase * Mathf.PI * 2f)) * 0.5f;       // 0 new .. 1 full
        float moonElev = Vector3.Dot(-moonRig.transform.forward, Vector3.up);
        moonLight.intensity = moonIntensity.Evaluate(Mathf.InverseLerp(-1f, 1f, moonElev)) * fullness * maxMoonIntensity;
        MoonPhase = phase;
        MoonElevation = moonElev;

        //Moon not contributing, remove light
        //moonLight.enabled = moonLight.intensity > 0.005f;
        bool sunWins = sunLight.intensity >= moonLight.intensity;
        sunLight.shadows = sunWins ? LightShadows.Soft : LightShadows.None;
        moonLight.shadows = sunWins ? LightShadows.None : LightShadows.Soft;

        //Looks for eclipsing
        float alignment = Vector3.Angle(sunRig.transform.forward, moonRig.transform.forward);
        // solar eclipse: alignment < ~2°, sun above horizon -> dim sun intensity, darken sky
        // lunar eclipse: alignment > ~178° (opposite), moon above horizon -> tint moon light red

        //Skybox
        if (skyMat != null)
        {
            skyMat.SetFloat("_Exposure", skyExposure.Evaluate(t));
        }

        //General visuals
        RenderSettings.reflectionIntensity = reflectionIntensity.Evaluate(t);
    }

    private void UpdateSunEvents(float altitude)
    {
        const float hysteresis = 0.25f;
        bool up = sunUp ? altitude > horizonAngle - hysteresis : altitude > horizonAngle + hysteresis;
        if (!sunStateKnown)
        {
            sunUp = up;
            sunStateKnown = true;
            return;
        }
        if (up == sunUp)
        {
            return;
        }
        sunUp = up;
        TriggerEvent(up ? GameEvents.Sunrise : GameEvents.Sundown);
    }
}
