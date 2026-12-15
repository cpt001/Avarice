using System.Collections.Generic;
using UnityEngine;

public class SlotFiller : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float budgetMS = 2f;

    // Static, so slots can register even if this object hasn't woken up yet.
    private static readonly Queue<NaturalSlot> queue = new Queue<NaturalSlot>();

    public static void Register(NaturalSlot slot) => queue.Enqueue(slot);

    private void Update()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int checks = queue.Count;                        // look at each slot at most once per frame

        while (checks-- > 0 && sw.Elapsed.TotalMilliseconds < budgetMS)
        {
            NaturalSlot slot = queue.Dequeue();
            if (slot == null || !slot.isActiveAndEnabled) continue;   // tile unloaded meanwhile
            if (!slot.TryFill()) queue.Enqueue(slot);                 // IM not resolved yet: retry later
        }
    }

    private void OnDestroy() => queue.Clear();          // clean slate between Play sessions
}