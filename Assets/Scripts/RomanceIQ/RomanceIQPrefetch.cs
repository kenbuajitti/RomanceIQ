// RomanceIQ prefetch + diagnostic experiment (replaces the earlier RomanceIQPrefetch.cs).
// Preserves backend caching and story choices; adds local timing/coverage logs only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RomanceIQ
{
    public sealed partial class RomanceIQController
    {
        [SerializeField] bool vnPrefetchNextScenes = true;
        [SerializeField] bool vnLogPrefetchDiagnostics = true;

        const int VNPrefetchMaxPolls = 40;

        sealed class VNPrefetchProbe
        {
            public string status;
            public float startedAt;
            public float readyAt;
            public int pendingPolls;
            public long lastHttpStatus;
        }

        readonly Dictionary<string, VNPrefetchProbe> vnPrefetchProbes =
            new Dictionary<string, VNPrefetchProbe>();
        string vnDiagnosticRunId;
        float vnForegroundStartedAt = -1f;
        int vnForegroundStage;
        string vnForegroundPrefetchAtStart;

        // Key used only in local memory. The actual story path is never logged.
        static string VNDiagnosticKey(string[] path)
        {
            if (path == null) return "";
            var sb = new StringBuilder();
            foreach (var entry in path)
            {
                string value = entry ?? "";
                sb.Append(value.Length).Append(':').Append(value);
            }
            return sb.ToString();
        }

        void VNDiagnosticLog(string message)
        {
            if (vnLogPrefetchDiagnostics)
                Debug.Log("[RomanceIQ Perf] " + message);
        }

        static int VNMilliseconds(float seconds)
        {
            return Mathf.Max(0, Mathf.RoundToInt(seconds * 1000f));
        }

        void VNDiagnosticEnsureRun(string runId)
        {
            if (vnDiagnosticRunId == runId) return;
            vnDiagnosticRunId = runId;
            vnPrefetchProbes.Clear();
            vnForegroundStartedAt = -1f;
        }

        // Called at the beginning of VNLoadOnlineStory(), just after a choice.
        // Measures the whole coroutine (including loading UI, HTTP and polling).
        void VNDiagnosticForegroundStart()
        {
            if (vnRun == null || vnRun.path == null) return;
            VNDiagnosticEnsureRun(vnRun.runId);
            string[] chosenPath = vnRun.path.ToArray();
            vnForegroundStage = chosenPath.Length + 1;
            vnForegroundStartedAt = Time.realtimeSinceStartup;
            string key = VNDiagnosticKey(chosenPath);
            VNPrefetchProbe probe;
            if (!vnPrefetchProbes.TryGetValue(key, out probe))
                vnForegroundPrefetchAtStart = "none";
            else
                vnForegroundPrefetchAtStart = probe.status;
            string age = probe != null && probe.status == "ready"
                ? " ready_age_ms=" + VNMilliseconds(Time.realtimeSinceStartup - probe.readyAt)
                : "";
            VNDiagnosticLog("stage=" + vnForegroundStage +
                " event=foreground_start prefetch_at_choice=" + vnForegroundPrefetchAtStart + age);
        }

        // Called directly after ShowVNNode() in VNLoadOnlineStory().
        void VNDiagnosticForegroundDone()
        {
            if (vnForegroundStartedAt < 0f) return;
            int elapsed = VNMilliseconds(Time.realtimeSinceStartup - vnForegroundStartedAt);
            string[] chosenPath = vnRun != null && vnRun.path != null
                ? vnRun.path.ToArray() : null;
            VNPrefetchProbe probe = null;
            if (chosenPath != null)
                vnPrefetchProbes.TryGetValue(VNDiagnosticKey(chosenPath), out probe);
            VNDiagnosticLog("stage=" + vnForegroundStage +
                " event=foreground_visible total_ms=" + elapsed +
                " prefetch_at_choice=" + vnForegroundPrefetchAtStart +
                " prefetch_now=" + (probe == null ? "none" : probe.status) +
                " pending_polls=" + (probe == null ? 0 : probe.pendingPolls));
            vnForegroundStartedAt = -1f;
        }

        void VNStartPrefetch(string fromNode, string[] currentPath, VNChoice[] choices)
        {
            if (!vnPrefetchNextScenes || vnRun == null || vnStory == null ||
                string.IsNullOrEmpty(vnSharedStoryUrl) ||
                !vnSharedStoryUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                currentPath == null || currentPath.Length < 3 ||
                currentPath.Length >= VNMaxDecisions || choices == null || choices.Length != 3 ||
                string.IsNullOrEmpty(fromNode)) return;

            string runId = vnRun.runId;
            VNDiagnosticEnsureRun(runId);
            int started = 0;
            foreach (VNChoice option in choices)
            {
                if (option == null || string.IsNullOrEmpty(option.id)) continue;
                var nextPath = new string[currentPath.Length + 1];
                Array.Copy(currentPath, nextPath, currentPath.Length);
                nextPath[currentPath.Length] = fromNode + ":" + option.id;
                string key = VNDiagnosticKey(nextPath);
                VNPrefetchProbe previous;
                // Do not duplicate work if we already have a successful prefetch
                // or an active request for this same path in the current run.
                if (vnPrefetchProbes.TryGetValue(key, out previous) &&
                    (previous.status == "ready" || previous.status == "running"))
                    continue;

                var probe = new VNPrefetchProbe
                {
                    status = "running",
                    startedAt = Time.realtimeSinceStartup,
                    readyAt = -1f,
                    pendingPolls = 0,
                    lastHttpStatus = 0
                };
                vnPrefetchProbes[key] = probe;
                StartCoroutine(VNPrefetchScene(runId, currentPath, nextPath, probe));
                started++;
            }
            VNDiagnosticLog("stage=" + (currentPath.Length + 1) +
                " event=prefetch_dispatch next_stage=" + (currentPath.Length + 2) +
                " requests_started=" + started);
        }

        bool VNPrefetchStillRelevant(string runId, string[] sourcePath)
        {
            if (vnRun == null || vnRun.runId != runId || vnRun.path == null ||
                vnRun.path.Count != sourcePath.Length ||
                (menuRoot != null && menuRoot.gameObject.activeSelf)) return false;

            for (int i = 0; i < sourcePath.Length; i++)
                if (vnRun.path[i] != sourcePath[i]) return false;
            return true;
        }

        IEnumerator VNPrefetchScene(string runId, string[] sourcePath, string[] nextPath,
            VNPrefetchProbe probe)
        {
            var payload = JsonUtility.ToJson(new VNPathRequest
            {
                storyId = vnStory.storyId,
                storyVersion = vnStory.version,
                path = nextPath
            });
            string url = vnSharedStoryUrl.TrimEnd('/') + "/api/scene";
            int nextStage = nextPath.Length + 1;
            VNDiagnosticLog("stage=" + nextStage + " event=prefetch_start");

            for (int attempt = 0; attempt < VNPrefetchMaxPolls; attempt++)
            {
                if (!VNPrefetchStillRelevant(runId, sourcePath))
                {
                    if (probe.status == "running") probe.status = "superseded";
                    yield break;
                }

                using (var req = new UnityWebRequest(url, "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.timeout = 120;
                    yield return req.SendWebRequest();
                    probe.lastHttpStatus = req.responseCode;

                    if (!VNPrefetchStillRelevant(runId, sourcePath))
                    {
                        if (probe.status == "running") probe.status = "superseded";
                        yield break;
                    }

                    if (req.responseCode == 202)
                    {
                        probe.pendingPolls++;
                        if (probe.pendingPolls == 1 || probe.pendingPolls == 5 ||
                            probe.pendingPolls == 10 || probe.pendingPolls == 20)
                            VNDiagnosticLog("stage=" + nextStage +
                                " event=prefetch_pending polls=" + probe.pendingPolls +
                                " elapsed_ms=" + VNMilliseconds(Time.realtimeSinceStartup - probe.startedAt));
                        yield return new WaitForSecondsRealtime(3f);
                        continue;
                    }

                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    {
                        probe.status = "ready";
                        probe.readyAt = Time.realtimeSinceStartup;
                        VNDiagnosticLog("stage=" + nextStage +
                            " event=prefetch_ready elapsed_ms=" +
                            VNMilliseconds(probe.readyAt - probe.startedAt) +
                            " pending_polls=" + probe.pendingPolls);
                        yield break;
                    }

                    probe.status = "failed";
                    VNDiagnosticLog("stage=" + nextStage +
                        " event=prefetch_failed http_status=" + req.responseCode +
                        " elapsed_ms=" + VNMilliseconds(Time.realtimeSinceStartup - probe.startedAt));
                    yield break;
                }
            }
            probe.status = "timeout";
            VNDiagnosticLog("stage=" + nextStage +
                " event=prefetch_timeout elapsed_ms=" +
                VNMilliseconds(Time.realtimeSinceStartup - probe.startedAt));
        }
    }
}
