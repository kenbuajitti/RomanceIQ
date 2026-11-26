using UnityEngine;

namespace RomanceIQ
{
    // Compatibility shim for calls in the original RomanceIQ controller.
    // No Unity Analytics initialization, Unity Services, consent SDK,
    // network traffic or stored telemetry. The rewrite has its own
    // optional aggregate-only counter client in RomanceIQV2.cs.
    public sealed class RomanceIQAnalytics : MonoBehaviour
    {
        public static int Choice { get { return 0; } }
        public static bool Allowed { get { return false; } }
        public static void MenuShown() { }
        public static void SetPlayerChoice(bool allowed) { }
        public static void EnsureStoryStarted() { }
        public static void StoryStarted() { }
        public static void StageReached(int stage, string runId) { }
        public static void ChoiceMade(int stage, string choiceId) { }
        public static void SceneFlow(int stage, string phase, string traceId,
            int durationMs, int httpStatus) { }
        public static void StoryCompleted(string endingId) { }
        public static void StoryAbandoned(int stage) { }
        public static void CurrentStage(int stage) { }
    }
}
