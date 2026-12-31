using UnityEngine;

public class NightLightsBridge : MonoBehaviour
{
    private void OnEnable()
    {
        AvariceEvents.StartListening("Sundown", OnSundown);
        AvariceEvents.StartListening("Sunrise", OnSunrise);
    }
    private void OnDisable()
    {
        AvariceEvents.StopListening("Sundown", OnSundown);
        AvariceEvents.StopListening("Sunrise", OnSunrise);
    }

    void OnSundown() => LightFlicker.SetNight(true);
    void OnSunrise() => LightFlicker.SetNight(false);
}
