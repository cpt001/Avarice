using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Repeatable performance run: moves the camera along a fixed path at a constant
/// speed with a slow yaw sweep, then logs avg fps, 1% low, worst frame and memory
/// (Console, plus an optional CSV in <project>/Benchmarks/).
/// Put it on the Main Camera and disable any other camera controller while it runs.
/// </summary>
public class BenchmarkCamera : MonoBehaviour
{
    [Header("Path")]
    [SerializeField] private Vector3 startPosition = new Vector3(0f, 60f, 0f);
    [SerializeField] private Vector3 startEuler = new Vector3(15f, 0f, 0f);
    [Tooltip("Units per second along the travel direction.")]
    [SerializeField, Min(0f)] private float speed = 40f;
    [Tooltip("Degrees per second of yaw sweep.")]
    [SerializeField] private float yawSpeed = 6f;
    [Tooltip("Off = travel in a straight line (the start heading). On = travel where the camera faces.")]
    [SerializeField] private bool moveAlongYaw = false;

    [Header("Timing")]
    [Tooltip("Seconds to sit still at the start so the first tiles can finish generating.")]
    [SerializeField, Min(0f)] private float warmupSeconds = 30f;
    [SerializeField, Min(1f)] private float runSeconds = 240f;
    [Tooltip("Turns vsync off and uncaps the frame rate for the run, restoring them afterwards.")]
    [SerializeField] private bool uncapFrameRate = true;
    [SerializeField] private bool stopPlayModeWhenDone = true;

    [Header("Output")]
    [Tooltip("What changed in this run, e.g. 'baseline', 'objects 100', 'P0.1'. Commas become semicolons.")]
    [SerializeField] private string runLabel = "unlabelled";
    [SerializeField] private bool writeCsv = true;

    private const string CsvName = "benchmark_log_v2.csv"; // new columns, so a new file
    private const string CsvHeader =
        "date,label,machine,profiler_on,seconds,frames,avg_fps,low1_fps,worst_ms," +
        "mem_start_mb,mem_end_mb,mem_delta_mb,reserved_end_mb,managed_end_mb";

    private readonly List<float> frameTimes = new List<float>(40000);
    private Vector3 travelDir;
    private float timer;
    private bool running;
    private bool finished;

    private int prevVSync;
    private int prevTargetFps;

    private long memStart;
    private bool profilerSeen;

    private static float ToMB(long bytes) => bytes / (1024f * 1024f);

    private void Start()
    {
        transform.SetPositionAndRotation(startPosition, Quaternion.Euler(startEuler));

        travelDir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (travelDir == Vector3.zero) travelDir = Vector3.forward;

        prevVSync = QualitySettings.vSyncCount;
        prevTargetFps = Application.targetFrameRate;
        if (uncapFrameRate)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        if (string.IsNullOrWhiteSpace(runLabel) || runLabel == "unlabelled" || runLabel == "desktop")
            Debug.LogWarning("[Benchmark] Run label is not set. Give each run a label describing what changed.");

        Debug.Log($"[Benchmark] Warming up for {warmupSeconds:0.#}s...");
    }

    private void Update()
    {
        if (finished) return;

        timer += Time.unscaledDeltaTime;

        if (!running)
        {
            if (timer < warmupSeconds) return;
            running = true;
            timer = 0f;
            frameTimes.Clear();
            memStart = Profiler.GetTotalAllocatedMemoryLong();
            profilerSeen = Profiler.enabled;
            Debug.Log($"[Benchmark] Run started ({runSeconds:0.#}s). Memory {ToMB(memStart):0} MB.");
            if (profilerSeen)
                Debug.LogWarning("[Benchmark] The Profiler is recording; this run will be flagged profiler_on=1.");
            return;
        }

        if (Profiler.enabled) profilerSeen = true;

        float dt = Time.deltaTime;

        Vector3 dir = travelDir;
        if (moveAlongYaw)
        {
            dir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (dir == Vector3.zero) dir = travelDir;
        }

        transform.position += dir * (speed * dt);
        transform.Rotate(0f, yawSpeed * dt, 0f, Space.World);

        frameTimes.Add(Time.unscaledDeltaTime);

        if (timer >= runSeconds) Finish();
    }

    private void Finish()
    {
        finished = true;
        RestoreFrameRate();

        int frames = frameTimes.Count;
        if (frames == 0)
        {
            Debug.LogWarning("[Benchmark] No frames recorded.");
            return;
        }

        float total = 0f;
        float worst = 0f;
        for (int i = 0; i < frames; i++)
        {
            total += frameTimes[i];
            if (frameTimes[i] > worst) worst = frameTimes[i];
        }

        float avgFps = frames / total;

        // 1% low = fps over the slowest 1% of frames (at least one frame).
        var sorted = new List<float>(frameTimes);
        sorted.Sort((a, b) => b.CompareTo(a)); // slowest first
        int lowCount = Mathf.Max(1, frames / 100);
        float lowSum = 0f;
        for (int i = 0; i < lowCount; i++) lowSum += sorted[i];
        float lowFps = lowCount / lowSum;

        float worstMs = worst * 1000f;

        // Memory: Unity-tracked allocations at start and end, plus reserved and managed (Mono) heap at the end.
        long memEnd = Profiler.GetTotalAllocatedMemoryLong();
        long reservedEnd = Profiler.GetTotalReservedMemoryLong();
        long managedEnd = System.GC.GetTotalMemory(false);
        float memStartMb = ToMB(memStart);
        float memEndMb = ToMB(memEnd);
        float memDeltaMb = memEndMb - memStartMb;

        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        string profilerTag = profilerSeen ? " | PROFILER ON" : "";

        Debug.Log($"[Benchmark] {stamp} | {runLabel}{profilerTag} | {frames} frames over {total:0.0}s | " +
                  $"avg {avgFps:0.0} fps | 1% low {lowFps:0.0} fps | worst {worstMs:0.0} ms | " +
                  $"mem {memStartMb:0} -> {memEndMb:0} MB ({memDeltaMb:+0;-0;0} MB)");

        if (writeCsv)
            WriteCsv(stamp, frames, total, avgFps, lowFps, worstMs,
                     memStartMb, memEndMb, memDeltaMb, ToMB(reservedEnd), ToMB(managedEnd));

#if UNITY_EDITOR
        if (stopPlayModeWhenDone) UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void WriteCsv(string stamp, int frames, float seconds, float avgFps, float lowFps, float worstMs,
                          float memStartMb, float memEndMb, float memDeltaMb, float reservedEndMb, float managedEndMb)
    {
        try
        {
#if UNITY_EDITOR
            string dir = Path.Combine(Application.dataPath, "..", "Benchmarks"); // project root, outside Assets
#else
            string dir = Path.Combine(Application.persistentDataPath, "Benchmarks");
#endif
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, CsvName);

            bool newFile = !File.Exists(path);
            using (var w = new StreamWriter(path, append: true))
            {
                if (newFile) w.WriteLine(CsvHeader);
                string label = (runLabel ?? "").Replace(",", ";");
                w.WriteLine($"{stamp},{label},{SystemInfo.deviceName},{(profilerSeen ? 1 : 0)}," +
                            $"{seconds:0.0},{frames},{avgFps:0.0},{lowFps:0.0},{worstMs:0.0}," +
                            $"{memStartMb:0},{memEndMb:0},{memDeltaMb:0},{reservedEndMb:0},{managedEndMb:0}");
            }
            Debug.Log($"[Benchmark] Appended to {Path.GetFullPath(path)}");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Benchmark] Couldn't write CSV: {e.Message}");
        }
    }

    private void RestoreFrameRate()
    {
        if (!uncapFrameRate) return;
        QualitySettings.vSyncCount = prevVSync;
        Application.targetFrameRate = prevTargetFps;
    }

    private void OnDisable()
    {
        if (!finished) RestoreFrameRate();
    }
}