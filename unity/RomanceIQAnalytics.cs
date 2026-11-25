using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RomanceIQ
{
    // Stage-2 replacement for the previous Unity Services Analytics class.
    // Does NOT initialize Unity Services, store a persistent player ID, or send story text.
    // Keep exactly ONE RomanceIQAnalytics.cs file in the Unity project.
    public sealed class RomanceIQAnalytics : MonoBehaviour
    {
        [Serializable]
        private class MilestonePayload
        {
            public string event_id;
            public string story_version;
            public string gate_id;
            public string choice_id;
            public string action;
        }

        private class PendingChoice
        {
            public string EventId;
            public string ChoiceId;
            public bool SelectionConfirmed;
            public bool ContinuedDisplayed;
            public bool ContinuedRequested;
        }

        private static RomanceIQAnalytics instance;
        private readonly Dictionary<string, PendingChoice> pending =
            new Dictionary<string, PendingChoice>();
        private string functionUrl = "";
        private string storyVersion = "canonical-v2";
        private bool enabled = true;
        private bool playing;
        private int currentStage = 1;

        // These are compatibility values for the old menu interface, NOT Unity consent flags.
        // If the old popup remains in the game, SetPlayerChoice(false) must be respected.
        public static int Choice { get { return GetInstance().enabled ? 1 : 0; } }
        public static bool Allowed { get { return GetInstance().enabled; } }

        private static RomanceIQAnalytics GetInstance()
        {
            if (instance != null) return instance;
            var obj = new GameObject("RomanceIQ Milestones");
            DontDestroyOnLoad(obj);
            instance = obj.AddComponent<RomanceIQAnalytics>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // Call once from the game bootstrap; the public Edge URL contains NO secret key.
        public static void Configure(string edgeFunctionUrl, string version = "canonical-v2")
        {
            var service = GetInstance();
            service.functionUrl = (edgeFunctionUrl ?? "").Trim();
            service.storyVersion = version;
        }

        // Legacy method names are intentionally retained to avoid breaking existing callers.
        // They DO NOT send any network events. Remove the old analytics popup from your UI.
        public static void MenuShown() { }
        public static void SetPlayerChoice(bool allowed) { GetInstance().enabled = allowed; }
        public static void EnsureStoryStarted() { GetInstance().playing = true; }
        public static void StoryStarted() { GetInstance().playing = true; }
        public static void StageReached(int stage, string runId) { GetInstance().currentStage = stage; }
        public static void CurrentStage(int stage) { GetInstance().currentStage = stage; }
        public static void ChoiceMade(int stage, string choiceId) { } // Old index-based event: do not count.
        public static void SceneFlow(int stage, string phase, string traceId,
            int durationMs, int httpStatus) { } // No performance trace IDs stored.
        public static void StoryCompleted(string endingId) { GetInstance().playing = false; }
        public static void StoryAbandoned(int stage) { GetInstance().playing = false; }

        // Only when a player explicitly starts a NEW story, not when they resume it.
        public static void ResetForNewStory()
        {
            var service = GetInstance();
            service.pending.Clear();
            service.playing = true;
        }

        // Wire this to the REAL D1/D2/... choice-button handler, not cache pre-generation.
        // 'choiceId' is a semantic stable ID; NEVER the randomized button index.
        public static void GateChoiceSelected(string gateId, string choiceId)
        {
            var service = GetInstance();
            if (!service.enabled || string.IsNullOrEmpty(service.functionUrl)) return;
            if (service.pending.ContainsKey(gateId)) return; // No double-count on repeated click.
            var item = new PendingChoice { EventId = Guid.NewGuid().ToString(), ChoiceId = choiceId };
            service.pending[gateId] = item;
            service.StartCoroutine(service.SendSelected(gateId, item));
        }

        // Call only AFTER the next narrative passage is successfully displayed to the reader.
        // Never call from a fetch/prefetch/cache hit or on initial rendering of a resumed game.
        public static void GateContinuationDisplayed(string gateId)
        {
            var service = GetInstance();
            PendingChoice item;
            if (!service.enabled || !service.pending.TryGetValue(gateId, out item)) return;
            if (item.ContinuedRequested) return;
            item.ContinuedDisplayed = true;
            if (item.SelectionConfirmed)
            {
                item.ContinuedRequested = true;
                service.StartCoroutine(service.SendContinued(gateId, item));
            }
        }

        private IEnumerator SendSelected(string gateId, PendingChoice item)
        {
            bool ok = false;
            yield return StartCoroutine(Post(gateId, item, "selected", success => ok = success));
            item.SelectionConfirmed = ok;
            if (ok && item.ContinuedDisplayed && !item.ContinuedRequested)
            {
                item.ContinuedRequested = true;
                yield return StartCoroutine(SendContinued(gateId, item));
            }
        }

        private IEnumerator SendContinued(string gateId, PendingChoice item)
        {
            yield return StartCoroutine(Post(gateId, item, "continued", success => { }));
        }

        private IEnumerator Post(string gateId, PendingChoice item, string action, Action<bool> complete)
        {
            var payload = new MilestonePayload
            {
                event_id = item.EventId,
                story_version = storyVersion,
                gate_id = gateId,
                choice_id = item.ChoiceId,
                action = action
            };
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            bool success = false;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                using (var req = new UnityWebRequest(functionUrl, UnityWebRequest.kHttpVerbPOST))
                {
                    req.uploadHandler = new UploadHandlerRaw(body);
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 10;
                    yield return req.SendWebRequest();
                    success = req.result == UnityWebRequest.Result.Success;
                }
                if (success) break;
                if (attempt < 2) yield return new WaitForSecondsRealtime(attempt + 1);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!success) Debug.LogWarning("[RomanceIQ] Supabase milestone delivery failed (story unaffected).");
#endif
            complete(success);
        }
    }
}
