using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class AvariceEvents : MonoBehaviour
{
    /// <summary>
    /// Usage:
    /// [TimeScalar]
    /// EventsManager.TriggerEvent("XYZ") - creates a new event, and sends the signal outward
    /// 
    /// [Structure]
    /// EventsManager.StartListening("XYZ", localUpdateName); - Listens for the named event when it's fired
    /// EventsManager.StopListening("XYZ", localUpdateName); - Stops listening for named event
    /// 
    /// </summary>
    private Dictionary<string, UnityEvent> eventDictionary;
    private static AvariceEvents eventManager;

    public static class GameEvents
    {
        public const string NewHour = "NewHour";
        public const string NewDay = "NewDay";
        public const string NewYear = "NewYear";
        public const string DayOfRest = "DayOfRest";
        public const string ToggleLights = "ToggleLights";
        public const string StartStorm = "StartStorm";
        public const string EndStorm = "EndStorm";
        public const string ChangeWindDirection = "ChangeWindDirection";
        public const string NewSeason = "NewSeason";
        public const string Sunrise = "Sunrise";
        public const string Sundown = "Sundown";
    }

    //Ensures the eventmanager exists
    public static AvariceEvents instance
    {
        get
        {
            if (!eventManager)
            {
                eventManager = FindFirstObjectByType<AvariceEvents>();
                if (!eventManager)
                {
                    Debug.LogError("Missing EventManager in scene");
                }
                else
                {
                    eventManager.Init();
                }
            }
            return eventManager;
        }
    }

    //Creates dictionary with events
    private void Init()
    {
        if (eventDictionary == null)
        {
            eventDictionary = new Dictionary<string, UnityEvent>();
        }
    }

    public static void StartListening(string eventName, UnityAction listener)
    {
        AvariceEvents events = instance;
        if (events == null) return;
        UnityEvent thisEvent = null;
        if (instance.eventDictionary.TryGetValue(eventName, out thisEvent))
        {
            thisEvent.AddListener(listener);
        }
        else
        {
            thisEvent = new UnityEvent();
            thisEvent.AddListener(listener);
            instance.eventDictionary.Add(eventName, thisEvent);
        }
    }

    public static void StopListening(string eventName, UnityAction listener)
    {
        AvariceEvents events = instance;
        if (events == null) return;
        if (eventManager.eventDictionary.TryGetValue(eventName, out UnityEvent thisEvent))
        {
            thisEvent.RemoveListener(listener);
        }
        UnityEvent thisevent = null;
        if (instance.eventDictionary.TryGetValue(eventName, out thisevent))
        {
            thisevent.RemoveListener(listener);
        }
    }

    public static void TriggerEvent(string eventName)
    {
        AvariceEvents events = instance;
        if (events == null) return;
        UnityEvent thisEvent = null;
        if (instance.eventDictionary.TryGetValue(eventName, out thisEvent))
        {
            thisEvent.Invoke();
        }
    }
}
