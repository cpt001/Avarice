using System.Security.Cryptography;
using UnityEngine;
using static AvariceEvents;

public class WorldClock : MonoBehaviour
{
    [Header("Time")]
    [SerializeField, Min(0.1f)] private float secondsPerGameHour = 60f;
    [SerializeField, Min(0f)] private float timeScale = 1f;       // Timelapse raises this later
    [SerializeField] private double totalHours = 8;               // used as-is when no random/fixed start applies

    [Header("Calendar")]
    [SerializeField, Min(1)] private int daysPerYear = 100;
    [SerializeField, Min(1)] private int daysPerSeason = 25;
    [SerializeField] private int seasonOffset = 11;         // day the first spring begins (old script's value)
    [SerializeField] private int baseYear;           // fictional year shown for clock year 0

    // ---------------- Start time ----------------
    [System.Flags] public enum SeasonMask { Spring = 1, Summer = 2, Fall = 4, Winter = 8, Any = 15 }

    [System.Serializable]
    public struct StartWindow
    {
        public string name;                     // e.g. "Morning fog", "Midnight arrival", "Sunny afternoon"
        [Range(0f, 24f)] public float minHour;  // windows may wrap midnight (min 22, max 2)
        [Range(0f, 24f)] public float maxHour;
        public SeasonMask seasons;
    }

    [Header("Start")]
    [Tooltip("Pick a random start from the windows below. Off = use Total Hours as typed.")]
    [SerializeField] private bool randomizeStart = true;
    [Tooltip("0 = new random start every run. Any other value reproduces the same start.")]
    [SerializeField] private int startSeed = 0;
    [SerializeField]
    private StartWindow[] startWindows =
    {
        new StartWindow { name = "Morning fog",      minHour = 5.5f,  maxHour = 7.5f, seasons = SeasonMask.Spring | SeasonMask.Fall },
        new StartWindow { name = "Midnight arrival", minHour = 22.5f, maxHour = 1.5f, seasons = SeasonMask.Any },
        new StartWindow { name = "Sunny afternoon",  minHour = 13f,   maxHour = 16f,  seasons = SeasonMask.Summer },
    };

    [Tooltip("Overrides everything above: always start at this day and hour (benchmarks, repro).")]
    [SerializeField] private bool useFixedStart = false;
    [SerializeField, Min(0)] private int fixedDay = 0;
    [SerializeField, Range(0f, 24f)] private float fixedHour = 12f;

    public string StartWindowName { get; private set; } = "Manual";
    // --------------------------------------------

    [ContextMenu("Advance 1 Hour")] private void DbgHour() => AddHours(1);
    [ContextMenu("Advance 5 Hour")] private void DbgFiveHour() => AddHours(5);
    [ContextMenu("Advance 1 Day")] private void DbgDay() => AddHours(24);
    [ContextMenu("Advance 10 Day")] private void DbgTenDay() => AddHours(240);
    [ContextMenu("Advance 1 Season")] private void DbgSeason() => AddHours(24 * daysPerSeason);
    [ContextMenu("Jump to Noon")] private void DbgNoon() => AddHours(HoursUntil(12));
    [ContextMenu("Jump to Midnight")] private void DbgMidnight() => AddHours(HoursUntil(0));

    public enum DayName { Sun, Moon, Stone, Sky, Rest }
    public enum Season { Spring, Summer, Fall, Winter }

    public double TotalHours => totalHours;
    public float HourOfDay => (float)(totalHours % 24.0);
    public float DayFraction => HourOfDay / 24.0f;
    public int DaysPerYear => daysPerYear;
    public int Day => (int)(totalHours / 24.0);
    public int Year => Day / daysPerYear;
    public int DisplayYear => baseYear + Year;
    public int DayOfYear => Day % daysPerYear;
    public DayName Weekday => (DayName)(Day % 5);
    public Season CurrentSeason => SeasonOfDay(DayOfYear);

    private Season lastSeason;
    private int lastYear;


    private void Awake()
    {
        ApplyStart();
        lastSeason = CurrentSeason;
        lastYear = Year;
    }

    private void Update()
    {
        Advance(Time.deltaTime / secondsPerGameHour * timeScale);
    }

    /// <summary>Move time forward (or back), firing hour/day/season/year events for every boundary crossed.</summary>
    public void AddHours(double hours) => Advance(hours);

    /// <summary>Set the time directly with NO events (save loading, benchmarks).</summary>
    public void ForceTime(double hours)
    {
        totalHours = System.Math.Max(0, hours);
        lastSeason = CurrentSeason;
        lastYear = Year;
    }

    private void Advance(double hours)
    {
        double prev = totalHours;
        totalHours = System.Math.Max(0, totalHours + hours);
        if (totalHours <= prev) return;     // going backwards (TimeSnapper's step back) fires nothing

        //Counting Hours
        long prevHour = (long)System.Math.Floor(prev);
        long curHour = (long)System.Math.Floor(totalHours);
        for (long h = prevHour + 1; h <= curHour; h++)
        {
            TriggerEvent(GameEvents.NewHour);
        }

        //Counting days
        long prevDay = (long)(prev / 24.0);
        long curDay = (long)(totalHours / 24.0);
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
        Season season = SeasonOfDay(day % daysPerYear);
        if (season != lastSeason)
        {
            lastSeason = season;
            TriggerEvent(GameEvents.NewSeason);
        }
        int year = day / daysPerYear;
        if (year != lastYear)
        {
            lastYear = year;
            TriggerEvent(GameEvents.NewYear);
        }
    }

    // ---------------- Start helpers ----------------
    private void ApplyStart()
    {
        if (useFixedStart)
        {
            totalHours = fixedDay * 24.0 + fixedHour;
            StartWindowName = "Fixed";
            return;
        }
        if (!randomizeStart || startWindows == null || startWindows.Length == 0) return;

        int seed = startSeed != 0 ? startSeed : System.Environment.TickCount;
        var rng = new System.Random(seed);

        baseYear = rng.Next(900, 1601);

        StartWindow w = startWindows[rng.Next(startWindows.Length)];
        int day = RandomDayInSeasons(rng, w.seasons);

        float span = w.maxHour >= w.minHour ? w.maxHour - w.minHour : (24f - w.minHour) + w.maxHour;
        double hour = (w.minHour + rng.NextDouble() * span) % 24.0;

        totalHours = day * 24.0 + hour;
        StartWindowName = w.name;
        Debug.Log($"WorldClock: start \"{w.name}\" on day {day}, {hour:00.00}h (seed {seed}; type it into Start Seed to repeat).");
    }

    private int RandomDayInSeasons(System.Random rng, SeasonMask mask)
    {
        if (mask == 0) mask = SeasonMask.Any;
        for (int i = 0; i < 200; i++)
        {
            int d = rng.Next(daysPerYear);
            if ((mask & (SeasonMask)(1 << (int)SeasonOfDay(d))) != 0) return d;
        }
        return rng.Next(daysPerYear);   // no day matched (bad settings): fall back to any day
    }

    private Season SeasonOfDay(int dayOfYear) =>
        (Season)(((dayOfYear - seasonOffset + daysPerYear) % daysPerYear) / daysPerSeason % 4);

    private double HoursUntil(float targetHour)
    {
        double h = (targetHour - HourOfDay + 24.0) % 24.0;
        return h == 0 ? 24.0 : h;
    }
    // -----------------------------------------------

    //Temp readout, remove later
    private void OnGUI() =>
    GUI.Label(new Rect(10, 10, 400, 20),
        $"{DisplayYear} D{DayOfYear} | {Weekday} | {CurrentSeason}  {HourOfDay:00.00}h");
}