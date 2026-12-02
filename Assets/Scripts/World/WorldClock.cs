using UnityEngine;
using static AvariceEvents;

public class WorldClock : MonoBehaviour
{
    [Header("Time")]
    [SerializeField, Min(0.1f)] private float secondsPerGameHour = 60f;
    [SerializeField, Min(0f)] private float timeScale = 1f;       // Timelapse raises this later
    [SerializeField] private double totalHours = 8;      // start at 8am on day 0

    [Header("Calendar")]
    [SerializeField, Min(1)] private int daysPerYear = 100;
    [SerializeField, Min(1)] private int daysPerSeason = 25;
    [SerializeField] private int seasonOffset = 11;         // day the first spring begins (old script's value)

    [ContextMenu("Advance 1 Hour")] private void DbgHour() => totalHours += 1;
    [ContextMenu("Advance 5 Hour")] private void DbgFiveHour() => totalHours += 5;
    [ContextMenu("Advance 1 Day")] private void DbgDay() => totalHours += 24;
    [ContextMenu("Advance 10 Day")] private void DbgTenDay() => totalHours += 240;
    [ContextMenu("Advance 1 Season")] private void DbgSeason() => totalHours += 24 * daysPerSeason;
    [ContextMenu("Jump to Noon")] private void DbgNoon() => totalHours = System.Math.Floor(totalHours / 24) * 24 + 12;
    [ContextMenu("Jump to Midnight")] private void DbgMidnight() => totalHours = System.Math.Floor(totalHours / 24) * 24 + 24;

    public enum DayName { Sun, Moon, Stone, Sky, Rest }
    public enum Season { Spring, Summer, Fall, Winter }

    public double TotalHours => totalHours;
    public float HourOfDay => (float)(totalHours % 24.0);
    public float DayFraction => HourOfDay / 24.0f;
    public int Day => (int)(totalHours / 24.0);
    public int Year => Day / daysPerYear;
    public int DayOfYear => Day % daysPerYear;
    public DayName Weekday => (DayName)(Day % 5);
    public Season CurrentSeason =>
        (Season)(((DayOfYear - seasonOffset + daysPerYear) % daysPerYear) / daysPerSeason % 4);

    private Season lastSeason;
    private int lastYear;


    private void Awake()
    {
        lastSeason = CurrentSeason;
        lastYear = Year;
    }

    private void Update()
    {
        double prev = totalHours;
        totalHours += Time.deltaTime / secondsPerGameHour * timeScale;

        //Counting Hours
        long prevHour = (long)System.Math.Floor(prev);
        long curHour = (long)System.Math.Floor(totalHours);
        for (long h = prevHour + 1; h <= curHour; h++)
        {
            TriggerEvent(GameEvents.NewHour);
        }

        //Counting days
        long prevDay = (long)(prev / 24.0f);
        long curDay = (long)(totalHours / 24.0f);
        for (long d = prevDay + 1; d <= curDay; d++)
        {
            OnNewDay((int)d);
        }

    }

    private void OnNewDay(int day)
    {
        TriggerEvent(GameEvents.NewDay);

        if ((DayName)(day % 5) == DayName.Rest)
        {
            TriggerEvent(GameEvents.DayOfRest);
        }
        if (CurrentSeason != lastSeason)
        {
            lastSeason = CurrentSeason;
            TriggerEvent(GameEvents.NewSeason);
        }        
        if (Year != lastYear)
        {
            lastYear = Year;
            TriggerEvent(GameEvents.NewYear);
        }
    }

    //Temp readout, remove later
    private void OnGUI() =>
    GUI.Label(new Rect(10, 10, 400, 20),
        $"Y{Year} D{DayOfYear} | {Weekday} | {CurrentSeason}  {HourOfDay:00.00}h");
}
