using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;

[DefaultExecutionOrder(100)]
public class TideBehavior : MonoBehaviour
{
    [SerializeField] private CelestialController celestial;
    [SerializeField] private Transform waterTransform;
    [SerializeField] private float springAmplitude = 3f;    //Adjusts tide +- during springtime
    [SerializeField, Range(0f, 1f)] private float neapFactor = 0.5f;

    private float meanLevel;
    public float MeanLevel => meanLevel;
    public float CurrentLevel {  get; private set; }

    private void Start() => meanLevel = waterTransform.position.y;

    private void LateUpdate()
    {
        float e = celestial.MoonElevation;
        float daily = 2f * e * e - 1f;  //Adjusts +- high to low

        float springNeap = Mathf.Lerp(neapFactor, 1f, Mathf.Abs(Mathf.Cos(celestial.MoonPhase * Mathf.PI * 2f)));

        CurrentLevel = meanLevel + springAmplitude * springNeap * daily;

        Vector3 p = waterTransform.position;
        p.y = CurrentLevel;
        waterTransform.position = p;
    }
}
