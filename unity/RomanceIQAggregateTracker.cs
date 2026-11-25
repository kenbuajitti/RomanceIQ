using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RomanceIQ
{
    // NEW class: does not conflict with legacy RomanceIQAnalytics.cs.
    // Use ONLY aggregate counters. No ID, cookie, fingerprint, analytics SDK, or player record.
    public sealed class RomanceIQAggregateTracker : MonoBehaviour
    {
        [Serializable]
        private sealed class EventPayload
        {
            public string kind;
            public string metric_name;
            public string gate_id;
            public string choice_id;
        }
        private sealed class GateState
        {
            public string Choice;
            public bool SelectionConfirmed;
            public bool ContinuationShown;
            public bool ContinuationSent;
        }
        private static RomanceIQAggregateTracker instance;
        private string functionUrl = "";
        private bool countEvents;
        private readonly HashSet<string> observed = new HashSet<string>();
        private readonly Dictionary<string, GateState> gateStates = new Dictionary<string, GateState>();

        private static RomanceIQAggregateTracker Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("RomanceIQ Aggregate Tracker");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<RomanceIQAggregateTracker>();
                return instance;
            }
        }
        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        // Call once from bootstrap. Developer builds must pass false, even when using live story data.
        public static void Configure(string edgeFunctionUrl, bool enableCounters)
        {
            var s = Instance;
            s.functionUrl = (edgeFunctionUrl ?? "").Trim();
            s.countEvents = enableCounters;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            s.countEvents = false; // Don't count editor/dev-test playthroughs.
#endif
        }
        // Call only when creating a NEW playthrough, not when resuming an old one.
        public static void NewPlaythrough()
        {
            var s = Instance;
            s.observed.Clear();
            s.gateStates.Clear();
            StoryStarted();
        }
        public static void StoryStarted() { Mark("story_started"); }
        public static void ChapterCompleted(int chapter) { Mark("chapter_" + chapter + "_completed"); }
        public static void DecisionReached(string gate) {
            if (gate == "D1") Mark("d1_reached");
            if (gate == "D2") Mark("d2_reached");
        }
        private static void Mark(string milestone)
        {
            var s = Instance;
            if (!s.countEvents || !s.observed.Add(milestone)) return;
            s.StartCoroutine(s.Send(new EventPayload { kind="milestone", metric_name=milestone }, null));
        }
        // Call with stable semantic choice ID, not randomized UI position.
        public static void ChoiceSelected(string gate, string choice)
        {
            var s = Instance;
            if (!s.countEvents || s.gateStates.ContainsKey(gate)) return;
            var state = new GateState { Choice=choice };
            s.gateStates.Add(gate, state);
            s.StartCoroutine(s.Send(new EventPayload {kind="choice_selected",gate_id=gate,choice_id=choice},
                ok => {
                    state.SelectionConfirmed=ok;
                    if (ok && state.ContinuationShown && !state.ContinuationSent) {
                        state.ContinuationSent=true;
                        s.StartCoroutine(s.Send(new EventPayload {kind="continued",gate_id=gate,choice_id=choice}, null));
                    }
                }));
        }
        // Call when the new passage is ACTUALLY displayed. Never on fetch/prefetch or resume.
        public static void ContinuationDisplayed(string gate)
        {
            var s = Instance;
            if (!s.countEvents || !s.gateStates.TryGetValue(gate,out var state)) return;
            state.ContinuationShown=true;
            if (!state.SelectionConfirmed || state.ContinuationSent) return;
            state.ContinuationSent=true;
            s.StartCoroutine(s.Send(new EventPayload {kind="continued",gate_id=gate,choice_id=state.Choice}, null));
        }
        private IEnumerator Send(EventPayload payload, Action<bool> completed)
        {
            if (!countEvents || string.IsNullOrEmpty(functionUrl)) {completed?.Invoke(false);yield break;}
            var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            // No retries: the server stores aggregate counters only and cannot dedupe a repeated event.
            using (var req = new UnityWebRequest(functionUrl,UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler=new UploadHandlerRaw(bytes);
                req.downloadHandler=new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type","application/json");
                req.timeout=10;
                yield return req.SendWebRequest();
                completed?.Invoke(req.result==UnityWebRequest.Result.Success && req.responseCode==200);
            }
        }
    }
}
