using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace RomanceIQ
{
    [Serializable]
    internal sealed class RomanceV2Node
    {
        public string path_key;
        public int chapter_number;
        public string d1_choice_id;
        public string story_text;
        public string content_origin;
        public bool was_prepopulated;
    }

    [Serializable]
    internal sealed class RomanceV2Reply
    {
        public string version;
        public RomanceV2Node node;
        public string error;
    }

    [Serializable]
    internal sealed class RomanceV2CounterRequest
    {
        public string kind;
        public string metric_name;
        public string gate_id;
        public string choice_id;
    }

    // This is a local reading bookmark only; it is NEVER sent to Supabase.
    [Serializable]
    internal sealed class RomanceV2Bookmark
    {
        public string version;
        public int chapter = 1; // 1..6; Chapter 6 is a local editorial preview
        public string d1_choice_id = "";
        public string d2_choice_id = ""; // Empty until the reader chooses D2
        public bool at_d1;
        public bool selection_attempted;
        public bool continuation_attempted;
        public int milestones_attempted;
    }

    public sealed partial class RomanceIQController
    {
        // Preview OFF by default: existing project does not switch stories accidentally.
        [Header("Rewritten RomanceIQ v2 (preview)")]
        [SerializeField] bool v2EnablePreview = false;
        [SerializeField] string v2Endpoint = ""; // Copy the exact function URL from Supabase Overview
        [SerializeField] bool v2DeveloperTestMode = true;
        [SerializeField] bool v2EnableAggregateCounting = false;
        [SerializeField] bool v2ShowIllustrations = true; // Optional illustrated chapter scenes

        const string V2Version = "lfn-rewrite-2026-11-25-v1";
        const string V2BookmarkPrefix = "RomanceIQ.V2.Bookmark.";
        const string V2OptOutKey = "RomanceIQ.V2.AggregateOptOut";
        // IMPORTANT: this package includes unapproved local prose. Never send
        // counters from any build that contains this editorial Chapter 6 preview.
        const bool V2UnreleasedChapter6Preview = true;
        const int V2Started = 1;
        const int V2Chapter1 = 2;
        const int V2Chapter2 = 4;
        const int V2Chapter3 = 8;
        const int V2D1Reached = 16;
        const int V2Chapter4 = 32;
        const int V2Chapter5 = 64;
        const int V2D2Reached = 128;

        RomanceV2Bookmark v2Bookmark;
        string v2OpeningText;
        bool v2RequestBusy;
        int v2RequestSerial;

        string V2LocalSaveKey
        {
            get { return V2BookmarkPrefix + V2Version + (v2DeveloperTestMode ? ".test" : ".reader"); }
        }

        // Never report from Unity Editor, development builds, or a developer test session.
        // The release build must explicitly enable this switch before counters are live.
        bool V2MayCount
        {
            get { return !V2UnreleasedChapter6Preview && v2EnableAggregateCounting && !v2DeveloperTestMode &&
                !Application.isEditor && !Debug.isDebugBuild &&
                PlayerPrefs.GetInt(V2OptOutKey, 0) != 1; }
        }

        // V2 keeps the MENU caption on one line in 9:16 portrait mode.
        // The old MakeButton is designed for large story choices: its 18px
        // horizontal padding would leave too little room for a toolbar caption.
        // Give the V2 toolbar fixed, right-anchored button widths instead.
        // WebGL uses the existing native HTML fullscreen control so its button
        // can receive a trusted browser gesture; never show an inert Unity icon.
        Button v2FullscreenButton;

        void V2EnsureFullscreenButton()
        {
            if (home == null) return;
            RectTransform header = home.transform.parent as RectTransform;
            if (header == null) return;

            RectTransform menuRect = home.GetComponent<RectTransform>();
            SetBounds(menuRect,
                new Vector2(1f, .20f), new Vector2(1f, .80f),
                new Vector2(-106f, 0f), new Vector2(-14f, 0f));
            VerticalLayoutGroup menuLayout = home.GetComponent<VerticalLayoutGroup>();
            if (menuLayout != null)
            {
                menuLayout.padding = new RectOffset(2, 2, 0, 0);
                menuLayout.spacing = 0f;
            }
            TMP_Text menuText = home.GetComponentInChildren<TMP_Text>(true);
            if (menuText != null)
            {
                menuText.text = "MENU";
                menuText.alignment = TextAlignmentOptions.Center;
                menuText.enableAutoSizing = true;
                menuText.fontSize = 20f;
                menuText.fontSizeMin = 14f;
                menuText.fontSizeMax = 20f;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            // The existing WebGL HTML fullscreen button handles fullscreen.
            // Unity UI callbacks cannot reliably request browser fullscreen.
            return;
#else
            if (v2FullscreenButton != null) return;
            RectTransform rect = Panel("V2 fullscreen — expand icon", header, Color.white);
            SetBounds(rect,
                new Vector2(1f, .20f), new Vector2(1f, .80f),
                new Vector2(-169f, 0f), new Vector2(-115f, 0f));
            v2FullscreenButton = rect.gameObject.AddComponent<Button>();
            v2FullscreenButton.targetGraphic = rect.GetComponent<Image>();
            v2FullscreenButton.onClick.AddListener(V2ToggleFullscreen);

            // Draw the expand icon as eight ordinary UI Image bars. Unlike
            // glyphs or custom MaskableGraphic meshes, standard Image rectangles
            // render reliably with the project's existing Canvas setup.
            V2CreateFullscreenIcon(rect);
#endif
        }

        // Draw a standard four-corner maximize icon with built-in Unity Images.
        // Each corner is two small dark bars on the white toolbar button.
        // This avoids custom meshes, special font glyphs, sprites and imports.
        void V2CreateFullscreenIcon(RectTransform parent)
        {
            const float extent = 14f;       // outer corner distance from button center
            const float arm = 11f;          // length of each corner's L arms
            const float thickness = 4f;    // readable even in a scaled 9:16 view
            Color tint = new Color(.13f, .08f, .16f, 1f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    // Horizontal bar, reaching inward from each outside corner.
                    V2FullscreenIconBar(parent,
                        new Vector2(sx * (extent - arm * .5f), sy * extent),
                        new Vector2(arm, thickness), tint);
                    // Vertical bar, reaching inward from the same corner.
                    V2FullscreenIconBar(parent,
                        new Vector2(sx * extent, sy * (extent - arm * .5f)),
                        new Vector2(thickness, arm), tint);
                }
            }
        }

        RectTransform V2FullscreenIconBar(Transform parent, Vector2 center,
            Vector2 size, Color tint)
        {
            RectTransform bar = Panel("Fullscreen icon stroke", parent, tint);
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(.5f, .5f);
            bar.anchoredPosition = center;
            bar.sizeDelta = size;
            var image = bar.GetComponent<Image>();
            if (image != null) image.raycastTarget = false;
            return bar;
        }

        void V2ToggleFullscreen()
        {
#if UNITY_EDITOR
            // In the Unity Editor, maximize the Game view. Screen.fullScreen
            // does not turn the Editor's docked Game view into a full window.
            UnityEditor.EditorWindow view = UnityEditor.EditorWindow.mouseOverWindow;
            if (view == null || view.GetType().Name != "GameView")
                view = UnityEditor.EditorWindow.focusedWindow;
            if (view != null && view.GetType().Name == "GameView")
                view.maximized = !view.maximized;
            else
                Debug.LogWarning("[RomanceIQ V2] Focus the Game tab and press Shift+Space to maximize it.");
#elif UNITY_WEBGL
            // The WebGL wrapper's native fullscreen button handles this.
#else
            Screen.fullScreen = !Screen.fullScreen;
#endif
        }

        void BeginV2()
        {
            V2ResetPinnedArtwork();
            V2EnsureFullscreenButton();
            RomanceV2Bookmark saved = null;
            try
            {
                string data = PlayerPrefs.GetString(V2LocalSaveKey, "");
                if (!string.IsNullOrEmpty(data)) saved = JsonUtility.FromJson<RomanceV2Bookmark>(data);
            }
            catch { /* Invalid local bookmarks start a fresh run. */ }

            if (saved == null || saved.version != V2Version || saved.chapter < 1 || saved.chapter > 6 ||
                (saved.chapter >= 4 && !V2IsValidD1(saved.d1_choice_id)) ||
                (saved != null && !string.IsNullOrEmpty(saved.d2_choice_id) &&
                 !V2IsValidD2(saved.d2_choice_id)))
            {
                V2StartNew();
                return;
            }

            v2Bookmark = saved;
            V2ResetPinnedArtwork();
            ClearPage("THE LAST FIRST NIGHT  |  RESUME");
            home.gameObject.SetActive(true);
            Label(content, "Your story is saved on this device.", 31, ink);
            Label(content, saved.at_d1 ? "You are at the first important decision." :
                saved.chapter == 6 ? (string.IsNullOrEmpty(saved.d2_choice_id) ?
                    "You have reached decision D2." :
                    "Continue your Chapter 6 editorial preview.") :
                "Continue from Chapter " + saved.chapter + ".", 24, ink);
            MakeButton(content, "RESUME READING", V2ShowCurrent);
            MakeButton(content, "START A NEW STORY", V2StartNew);
            FinishPage();
        }

        void V2StartNew()
        {
            v2Bookmark = new RomanceV2Bookmark {version = V2Version};
            v2OpeningText = null;
            V2SaveBookmark();
            V2ShowCurrent();
        }

        void V2SaveBookmark()
        {
            if (v2Bookmark == null) return;
            PlayerPrefs.SetString(V2LocalSaveKey, JsonUtility.ToJson(v2Bookmark));
            PlayerPrefs.Save();
        }

        static bool V2IsValidD1(string id)
        {
            return id == "canon_help_with_boundaries" || id == "career_protect_time" ||
                id == "claire_work_together";
        }

        static bool V2IsValidD2(string id)
        {
            return id == "canon_cautious_eli_collaboration" ||
                id == "independent_projects_first" || id == "focus_on_marquee_people";
        }

        void V2ShowCurrent()
        {
            if (v2Bookmark == null) { V2StartNew(); return; }
            if (v2Bookmark.at_d1) { V2ShowD1(); return; }
            if (v2Bookmark.chapter == 6)
            {
                if (v2DeveloperTestMode && V2IsValidD2(v2Bookmark.d2_choice_id))
                    V2ShowLocalChapter6();
                else
                    V2ShowD2();
                return;
            }
            if (v2Bookmark.chapter <= 3 && !string.IsNullOrEmpty(v2OpeningText))
            {
                V2ShowChapter(V2OpeningChapter(v2OpeningText, v2Bookmark.chapter), v2Bookmark.chapter);
                return;
            }
            string path = v2Bookmark.chapter <= 3 ? "opening" :
                "D1/" + v2Bookmark.d1_choice_id + "/chapter-" + v2Bookmark.chapter;
            StartCoroutine(V2Fetch(path, v2Bookmark.chapter <= 3 ? 0 : v2Bookmark.chapter));
        }

        static string V2OpeningChapter(string opening, int chapter)
        {
            string heading = "## Chapter " + chapter + " ";
            int first = opening.IndexOf(heading, StringComparison.Ordinal);
            if (first < 0) return "";
            int next = opening.IndexOf("## Chapter " + (chapter + 1) + " ", first + heading.Length,
                StringComparison.Ordinal);
            return (next < 0 ? opening.Substring(first) : opening.Substring(first, next - first)).Trim();
        }

        IEnumerator V2Fetch(string path, int expectedChapter)
        {
            if (v2RequestBusy) yield break;
            if (string.IsNullOrWhiteSpace(v2Endpoint))
            {
                V2Error("Open the RomanceIQController Inspector and paste the exact " +
                    "romanceiq-v2 Edge Function URL into V2 Endpoint.");
                yield break;
            }
            Uri uri;
            if (!Uri.TryCreate(v2Endpoint.Trim(), UriKind.Absolute, out uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !uri.AbsolutePath.EndsWith("/romanceiq-v2", StringComparison.Ordinal))
            {
                V2Error("The v2 endpoint is invalid. Copy it from Supabase > " +
                    "Edge Functions > romanceiq-v2 > Overview, without a ?path suffix.");
                yield break;
            }

            int serial = ++v2RequestSerial;
            v2RequestBusy = true;
            V2ResetPinnedArtwork();
            ClearPage("THE LAST FIRST NIGHT  |  LOADING");
            home.gameObject.SetActive(true);
            Label(content, "Opening your next chapter…", 30, ink);
            Label(content, "Your place has been saved.", 23, teal);
            FinishPage();

            string requestUrl = v2Endpoint.TrimEnd('/') + "?path=" + UnityWebRequest.EscapeURL(path);
            using (var request = UnityWebRequest.Get(requestUrl))
            {
                request.timeout = 35;
                yield return request.SendWebRequest();
                if (serial != v2RequestSerial) yield break; // Reader returned to menu
                v2RequestBusy = false;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    V2Error("The chapter could not be loaded (HTTP " + request.responseCode +
                        "). Check the function URL, allowed origins and your connection.");
                    yield break;
                }
                RomanceV2Reply reply = null;
                try { reply = JsonUtility.FromJson<RomanceV2Reply>(request.downloadHandler.text); }
                catch { /* Handle below. */ }
                if (reply == null || reply.version != V2Version || reply.node == null ||
                    reply.node.path_key != path || reply.node.chapter_number != expectedChapter ||
                    string.IsNullOrWhiteSpace(reply.node.story_text))
                {
                    V2Error("The server returned an unexpected story version or chapter. " +
                        "No progress or counters were advanced.");
                    yield break;
                }
                if (expectedChapter == 0)
                {
                    v2OpeningText = reply.node.story_text;
                    string text = V2OpeningChapter(v2OpeningText, v2Bookmark.chapter);
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        V2Error("The server opening is missing a required chapter heading.");
                        yield break;
                    }
                    if (v2Bookmark.chapter == 1) V2Milestone(V2Started, "story_started");
                    V2ShowChapter(text, v2Bookmark.chapter);
                }
                else
                {
                    if (reply.node.d1_choice_id != v2Bookmark.d1_choice_id)
                    {
                        V2Error("The server returned a different D1 route. Your save was retained.");
                        yield break;
                    }
                    if (expectedChapter == 4 && !v2Bookmark.continuation_attempted)
                    {
                        v2Bookmark.continuation_attempted = true;
                        V2SaveBookmark();
                        if (V2MayCount) StartCoroutine(V2Report("continued", "", "D1", v2Bookmark.d1_choice_id));
                    }
                    V2ShowChapter(reply.node.story_text, expectedChapter);
                }
            }
        }

        void V2Error(string message)
        {
            V2ResetPinnedArtwork();
            ClearPage("THE LAST FIRST NIGHT  |  CONNECTION");
            home.gameObject.SetActive(true);
            Label(content, "Could not open the chapter", 31, ink);
            Label(content, message, 23, ink);
            MakeButton(content, "RETRY", V2ShowCurrent);
            MakeButton(content, "BACK TO MENU", ShowMenu);
            FinishPage();
        }

        // V2's illustration is a sibling of the scrolling page, not a child
        // of the ScrollRect content. This means the picture stays put while
        // the entire chapter and its choices can scroll independently.
        RectTransform v2PinnedArtwork;
        RectTransform v2EliTrigger;
        Coroutine v2PinnedUpdate;
        int v2PinnedChapter;
        bool v2EliArtworkVisible;
        float v2PinnedLastWidth = -1f;
        float v2PinnedLastHeight = -1f;

        void V2ResetPinnedArtwork()
        {
            if (v2PinnedUpdate != null)
            {
                StopCoroutine(v2PinnedUpdate);
                v2PinnedUpdate = null;
            }
            if (v2PinnedArtwork != null) v2PinnedArtwork.gameObject.SetActive(false);
            if (scroll != null)
            {
                RectTransform page = scroll.GetComponent<RectTransform>();
                if (page != null) page.offsetMax = new Vector2(-14f, -96f);
            }
            v2PinnedChapter = 0;
            v2EliTrigger = null;
            v2EliArtworkVisible = false;
            v2PinnedLastWidth = -1f;
            v2PinnedLastHeight = -1f;
        }

        void V2EnsurePinnedArtwork()
        {
            if (v2PinnedArtwork != null) return;
            if (frame == null || scroll == null) return;
            v2PinnedArtwork = Panel("V2 pinned illustrated scene", frame,
                new Color(.17f, .12f, .20f, 1f));
            v2PinnedArtwork.anchorMin = new Vector2(0f, 1f);
            v2PinnedArtwork.anchorMax = Vector2.one;
            v2PinnedArtwork.pivot = new Vector2(.5f, 1f);
            v2PinnedArtwork.gameObject.AddComponent<RectMask2D>();
            Image surface = v2PinnedArtwork.GetComponent<Image>();
            if (surface != null) surface.raycastTarget = false;
            v2PinnedArtwork.SetAsLastSibling();
        }

        void V2SizePinnedArtwork(bool force = false)
        {
            if (v2PinnedArtwork == null || !v2PinnedArtwork.gameObject.activeSelf ||
                frame == null || scroll == null) return;
            float width = frame.rect.width;
            float height = frame.rect.height;
            if (width < 10f || height < 10f) return;
            if (!force && Mathf.Abs(width - v2PinnedLastWidth) < 1f &&
                Mathf.Abs(height - v2PinnedLastHeight) < 1f) return;
            v2PinnedLastWidth = width;
            v2PinnedLastHeight = height;

            // Header: 96 px; footer: 104 px, as in RomanceIQController.BuildShell().
            // Within the available reading area, reserve about 36% for art on
            // desktop or 27% on a narrow/portrait display.
            float readingSpace = Mathf.Max(180f, height - 200f);
            bool compact = width < 700f || Screen.width < 700 || Screen.height > Screen.width * 1.25f;
            float fraction = compact ? .27f : .36f;
            float pictureHeight = Mathf.Clamp(readingSpace * fraction, 90f,
                Mathf.Min(260f, readingSpace * .48f));
            const float gap = 12f;

            v2PinnedArtwork.offsetMin = new Vector2(14f, -96f - pictureHeight);
            v2PinnedArtwork.offsetMax = new Vector2(-14f, -96f);
            RectTransform page = scroll.GetComponent<RectTransform>();
            if (page != null)
                page.offsetMax = new Vector2(-14f, -96f - pictureHeight - gap);
        }

        IEnumerator V2WatchPinnedArtwork()
        {
            while (v2PinnedArtwork != null && v2PinnedArtwork.gameObject.activeInHierarchy)
            {
                V2SizePinnedArtwork();
                // Chapter 5 introduces Eli some way into the narrative. Change
                // the fixed picture when that paragraph enters the text viewport.
                if (v2PinnedChapter == 5 && v2EliTrigger != null &&
                    v2EliTrigger.gameObject.activeInHierarchy && scroll != null &&
                    scroll.viewport != null)
                {
                    Bounds location = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        scroll.viewport, v2EliTrigger);
                    bool eliInStory = location.max.y >= scroll.viewport.rect.yMin;
                    if (eliInStory != v2EliArtworkVisible)
                    {
                        v2EliArtworkVisible = eliInStory;
                        if (eliInStory)
                            V2InsertIllustration("StreetNight", new[] { 0, 2 }, 2);
                        else
                            V2ChapterIllustration(5);
                    }
                }
                yield return null;
            }
            v2PinnedUpdate = null;
        }

        // Reuse the existing VisualNovel assets. The Cast atlas contains Maya,
        // Noah and Eli, but no Claire portrait; never mislabel another character.
        void V2ChapterIllustration(int chapter)
        {
            if (!v2ShowIllustrations) return;
            string backdrop = "Lobby";
            int[] castIndices = { 0 }; // Maya
            int focus = 0;
            if (chapter == 1)
            {
                backdrop = "LobbyEvening";
                castIndices = new[] { 0, 1 };
            }
            else if (chapter == 2)
            {
                backdrop = "LobbyMorning";
            }
            else if (chapter == 3)
            {
                castIndices = new[] { 0, 1 };
                focus = 1;
            }
            else if (chapter == 4)
            {
                backdrop = v2Bookmark != null &&
                    v2Bookmark.d1_choice_id == "career_protect_time" ? "LobbyMorning" : "Lobby";
                if (v2Bookmark != null && v2Bookmark.d1_choice_id == "canon_help_with_boundaries")
                    castIndices = new[] { 0, 1 };
            }
            else if (chapter == 5)
            {
                backdrop = "LobbyEvening";
                if (v2Bookmark != null && v2Bookmark.d1_choice_id == "canon_help_with_boundaries")
                    castIndices = new[] { 0, 1 };
            }
            else if (chapter == 6)
            {
                // Use existing approved art. The portrait atlas contains Maya,
                // Noah and Eli, but not Claire. Do not show Noah as Claire.
                if (v2Bookmark != null &&
                    v2Bookmark.d2_choice_id == "canon_cautious_eli_collaboration")
                {
                    backdrop = "StreetNight";
                    castIndices = new[] { 0, 2 }; // Maya and Eli
                    focus = 0;
                }
                else if (v2Bookmark != null &&
                    v2Bookmark.d1_choice_id == "canon_help_with_boundaries")
                {
                    backdrop = "Lobby";
                    castIndices = new[] { 0, 1 };
                }
                else
                {
                    backdrop = "LobbyMorning";
                    castIndices = new[] { 0 }; // Maya only
                }
            }
            V2InsertIllustration(backdrop, castIndices, focus);
        }

        static bool V2MentionsEli(string paragraph)
        {
            return paragraph.IndexOf("Eli Rivera", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void V2InsertIllustration(string backdropName, int[] castIndices, int focus)
        {
            if (!v2ShowIllustrations) return;
            V2EnsurePinnedArtwork();
            if (v2PinnedArtwork == null) return;
            v2PinnedArtwork.gameObject.SetActive(true);
            V2SizePinnedArtwork(true);

            Texture2D scene = Resources.Load<Texture2D>("RomanceIQ/VisualNovel/" + backdropName);
            if (scene == null) scene = Resources.Load<Texture2D>("RomanceIQ/VisualNovel/Lobby");
            Texture2D portraitAtlas = Resources.Load<Texture2D>("RomanceIQ/VisualNovel/Cast");
            // The pinned frame remains available if either illustration is missing.
            foreach (Transform child in v2PinnedArtwork)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }

            // Recreate the stage component on each visual change so the
            // original StageMotion layout cache cannot keep stale positions.
            RectTransform artworkStage = Rect("Scene composition", v2PinnedArtwork);
            Stretch(artworkStage);
            RectTransform scenery = Rect("Scene background", artworkStage);
            Stretch(scenery);
            RawImage background = scenery.gameObject.AddComponent<RawImage>();
            background.texture = scene;
            background.raycastTarget = false;

            // UV boundaries match the original portrait atlas in RomanceIQVisualNovel.cs.
            float[] edges = { 0f, 468f / 1535f, 1024f / 1535f, 1f };
            string[] names = { "Maya", "Noah", "Eli" };
            var figures = new List<RectTransform>();
            int highlightedSlot = 0;
            if (portraitAtlas != null)
            {
                foreach (int i in castIndices)
                {
                    if (i < 0 || i > 2) continue;
                    if (i == focus) highlightedSlot = figures.Count;
                    RectTransform rect = Rect(names[i] + " portrait", artworkStage);
                    rect.pivot = new Vector2(.5f, 0f);
                    RawImage figure = rect.gameObject.AddComponent<RawImage>();
                    figure.texture = portraitAtlas;
                    figure.uvRect = new Rect(edges[i], 0f, edges[i + 1] - edges[i], 1f);
                    figure.color = i == focus ? Color.white : new Color(.88f, .84f, .90f, 1f);
                    figure.raycastTarget = false;
                    figures.Add(rect);
                }
            }

            RomanceIQStageMotion stage = artworkStage.gameObject.AddComponent<RomanceIQStageMotion>();
            stage.Configure(null, background, figures.ToArray(), portraitAtlas,
                highlightedSlot, PlayerPrefs.GetInt(VNMotionKey, 1) == 1, true);
        }

        void V2ShowChapter(string raw, int chapter)
        {
            if (string.IsNullOrWhiteSpace(raw)) { V2Error("Chapter text is empty."); return; }
            V2ResetPinnedArtwork();
            ClearPage("THE LAST FIRST NIGHT  |  CHAPTER " + chapter + " OF 6");
            home.gameObject.SetActive(true);
            v2PinnedChapter = chapter;
            V2ChapterIllustration(chapter);
            Label(content, "THE LAST FIRST NIGHT", 19, teal);
            if (chapter == 6)
                Label(content, "EDITORIAL TEST — Chapter 6 is loaded from local Unity files, " +
                    "not published in Supabase. Statistics are disabled.", 18, teal);
            string[] paragraphs = raw.Replace("\r", "").Split(
                new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < paragraphs.Length; index++)
            {
                string paragraph = paragraphs[index].Trim();
                if (string.IsNullOrEmpty(paragraph)) continue;
                bool heading = paragraph.StartsWith("## ", StringComparison.Ordinal);
                if (heading) paragraph = paragraph.Substring(3).Trim();

                // Mark Eli's first introduction. The watcher switches the fixed
                // artwork when this paragraph enters the scrolling text viewport.
                bool eliIntroduction = !heading && chapter == 5 && index >= 6 &&
                    v2ShowIllustrations && v2EliTrigger == null && V2MentionsEli(paragraph);
                paragraph = paragraph.Replace("**", "").Replace("*", "");
                TMP_Text t = Label(content, paragraph, heading ? 33 : 24, heading ? teal : ink);
                t.enableAutoSizing = false;
                if (!heading) t.lineSpacing = 4;
                if (eliIntroduction) v2EliTrigger = t.rectTransform;
            }
            string button = chapter == 3 ? "CONTINUE TO YOUR FIRST DECISION" :
                chapter == 5 ? "CONTINUE TO DECISION D2" :
                chapter == 6 ? "FINISH CHAPTER 6 PREVIEW" :
                "CONTINUE TO CHAPTER " + (chapter + 1);
            MakeButton(content, button, V2FinishedChapter);
            Label(content, "Your reading progress is saved locally. Use MENU to leave and resume later.",
                18, teal);
            FinishPage();
            if (v2PinnedArtwork != null && v2PinnedArtwork.gameObject.activeSelf)
                v2PinnedUpdate = StartCoroutine(V2WatchPinnedArtwork());
        }

        void V2FinishedChapter()
        {
            if (v2Bookmark == null || v2Bookmark.chapter < 1 || v2Bookmark.chapter > 6) return;
            int chapter = v2Bookmark.chapter;
            if (chapter == 6)
            {
                // Chapter 7 is not ready: stop at a clear editorial boundary.
                V2ShowChapter6End();
                return;
            }
            if (chapter == 1) V2Milestone(V2Chapter1, "chapter_1_completed");
            if (chapter == 2) V2Milestone(V2Chapter2, "chapter_2_completed");
            if (chapter == 3) V2Milestone(V2Chapter3, "chapter_3_completed");
            if (chapter == 4) V2Milestone(V2Chapter4, "chapter_4_completed");
            if (chapter == 5) V2Milestone(V2Chapter5, "chapter_5_completed");
            if (chapter == 3)
            {
                v2Bookmark.at_d1 = true;
            }
            else
            {
                v2Bookmark.chapter = chapter + 1;
            }
            V2SaveBookmark();
            V2ShowCurrent();
        }

        void V2ShowD1()
        {
            V2ResetPinnedArtwork();
            V2Milestone(V2D1Reached, "d1_reached");
            ClearPage("THE LAST FIRST NIGHT  |  DECISION D1");
            home.gameObject.SetActive(true);
            Label(content, "What should Maya do next?", 34, ink);
            Label(content, "Choose how Maya spends her time after returning to Asheville. " +
                "Each choice leads to a different Chapter 4.", 24, ink);
            var options = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string,string>("canon_help_with_boundaries",
                    "Help Noah with the campaign, on clearly defined terms."),
                new KeyValuePair<string,string>("career_protect_time",
                    "Protect time to rebuild Maya's own design career, offering only limited help."),
                new KeyValuePair<string,string>("claire_work_together",
                    "Work with Claire and get to know her independently of Noah.")
            };
            // Display order is randomized; semantic IDs remain stable for Supabase.
            for (int i = options.Count - 1; i > 0; --i)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var temp = options[i]; options[i] = options[j]; options[j] = temp;
            }
            foreach (var option in options)
            {
                string id = option.Key;
                MakeButton(content, option.Value, () => V2ChooseD1(id));
            }
            FinishPage();
        }

        void V2ChooseD1(string id)
        {
            if (v2Bookmark == null || !v2Bookmark.at_d1 || !V2IsValidD1(id)) return;
            v2Bookmark.d1_choice_id = id;
            v2Bookmark.chapter = 4;
            v2Bookmark.at_d1 = false;
            V2SaveBookmark();
            V2ResetPinnedArtwork();
            ClearPage("THE LAST FIRST NIGHT  |  YOUR CHOICE");
            home.gameObject.SetActive(true);
            Label(content, "Preparing Chapter 4…", 30, ink);
            FinishPage();
            StartCoroutine(V2SelectThenLoad());
        }

        IEnumerator V2SelectThenLoad()
        {
            int navigationEpoch = v2RequestSerial;
            if (!v2Bookmark.selection_attempted)
            {
                v2Bookmark.selection_attempted = true;
                V2SaveBookmark();
                // The backend guards continued_count <= selected_count. Send sequentially.
                if (V2MayCount)
                    yield return StartCoroutine(V2Report("choice_selected", "", "D1", v2Bookmark.d1_choice_id));
            }
            // Do not reopen the story if MENU was clicked while the counter request ran.
            if (navigationEpoch != v2RequestSerial) yield break;
            if (v2Bookmark != null && v2Bookmark.chapter == 4) V2ShowCurrent();
        }

        // Editorial-only continuation: no Chap 6 prose is requested from
        // Supabase; the nine draft manuscripts live in Unity Resources.
        static string V2Chapter6AssetName(string d1, string d2)
        {
            string route;
            if (d1 == "canon_help_with_boundaries") route = "noah";
            else if (d1 == "career_protect_time") route = "career";
            else if (d1 == "claire_work_together") route = "claire";
            else return null;

            string direction;
            if (d2 == "canon_cautious_eli_collaboration") direction = "explore_eli";
            else if (d2 == "independent_projects_first") direction = "independent";
            else if (d2 == "focus_on_marquee_people") direction = "marquee_people";
            else return null;
            return route + "__" + direction;
        }

        void V2ShowD2()
        {
            V2ResetPinnedArtwork();
            // The test package suppresses all network counters, including this event.
            V2Milestone(V2D2Reached, "d2_reached");
            ClearPage("THE LAST FIRST NIGHT  |  DECISION D2 (EDITORIAL TEST)");
            home.gameObject.SetActive(true);
            Label(content, "How should Maya respond to Eli?", 33, ink);
            Label(content, "Each option leads to a different Chapter 6 based on " +
                "your earlier decision. These are local editorial drafts, " +
                "not yet released to Supabase.", 23, ink);
            if (!v2DeveloperTestMode)
            {
                Label(content, "Enable V2 Developer Test Mode in the Inspector to " +
                    "explore these unpublished chapters.", 22, teal);
                MakeButton(content, "RETURN TO MENU", ShowMenu);
                FinishPage();
                return;
            }
            var options = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("canon_cautious_eli_collaboration",
                    "Explore Eli's documentary, but ask about funding and editorial control first."),
                new KeyValuePair<string, string>("independent_projects_first",
                    "Prioritize Maya's own design work and decline Eli's invitation for now."),
                new KeyValuePair<string, string>("focus_on_marquee_people",
                    "Work directly with The Marquee's people rather than join Eli's film.")
            };
            // Match D1: shuffle presentation, but preserve stable semantic IDs.
            for (int i = options.Count - 1; i > 0; --i)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var temp = options[i]; options[i] = options[j]; options[j] = temp;
            }
            foreach (var option in options)
            {
                string id = option.Key;
                MakeButton(content, option.Value, () => V2ChooseD2(id));
            }
            MakeButton(content, "RETURN TO MENU", ShowMenu);
            FinishPage();
        }

        void V2ChooseD2(string id)
        {
            if (v2Bookmark == null || v2Bookmark.chapter != 6 ||
                !v2DeveloperTestMode || !V2IsValidD1(v2Bookmark.d1_choice_id) ||
                !V2IsValidD2(id)) return;
            // This is a local bookmark only; no D2 counter, generation, or
            // remote branch mutation occurs while drafts are under review.
            v2Bookmark.d2_choice_id = id;
            V2SaveBookmark();
            V2ShowLocalChapter6();
        }

        void V2ShowLocalChapter6()
        {
            if (v2Bookmark == null || !v2DeveloperTestMode ||
                v2Bookmark.chapter != 6) return;
            string name = V2Chapter6AssetName(v2Bookmark.d1_choice_id,
                v2Bookmark.d2_choice_id);
            if (string.IsNullOrEmpty(name))
            {
                v2Bookmark.d2_choice_id = "";
                V2SaveBookmark();
                V2ShowD2();
                return;
            }
            TextAsset asset = Resources.Load<TextAsset>("RomanceIQ/V2Chapter6Preview/" + name);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                V2ResetPinnedArtwork();
                ClearPage("THE LAST FIRST NIGHT  |  CHAPTER 6 MISSING");
                home.gameObject.SetActive(true);
                Label(content, "Chapter 6 local text was not found: " + name, 24, ink);
                Label(content, "Copy the nine .txt files from the patch into " +
                    "Assets/Resources/RomanceIQ/V2Chapter6Preview/", 22, ink);
                MakeButton(content, "RETRY", V2ShowLocalChapter6);
                MakeButton(content, "CHOOSE A DIFFERENT D2 OPTION", V2ClearD2Choice);
                FinishPage();
                return;
            }
            V2ShowChapter(asset.text, 6);
        }

        void V2ClearD2Choice()
        {
            if (v2Bookmark == null || v2Bookmark.chapter != 6) return;
            v2Bookmark.d2_choice_id = "";
            V2SaveBookmark();
            V2ShowD2();
        }

        void V2ShowChapter6End()
        {
            V2ResetPinnedArtwork();
            ClearPage("THE LAST FIRST NIGHT  |  END OF CHAPTER 6 PREVIEW");
            home.gameObject.SetActive(true);
            Label(content, "You've reached the end of Chapter 6.", 32, ink);
            Label(content, "Chapter 7 and decision D3 are not yet playable. " +
                "The nine Chapter 6 branches are available for editorial review only; " +
                "no game statistics were recorded.", 23, ink);
            MakeButton(content, "RE-READ CHAPTER 6", V2ShowLocalChapter6);
            MakeButton(content, "COMPARE ANOTHER D2 CHOICE", V2ClearD2Choice);
            MakeButton(content, "RETURN TO MENU", ShowMenu);
            FinishPage();
        }

        void V2Milestone(int bit, string metric)
        {
            if (v2Bookmark == null || (v2Bookmark.milestones_attempted & bit) != 0) return;
            v2Bookmark.milestones_attempted |= bit;
            V2SaveBookmark();
            // At-most-once attempt within this local bookmark; requests can be lost.
            if (V2MayCount) StartCoroutine(V2Report("milestone", metric, "", ""));
        }

        IEnumerator V2Report(string kind, string metric, string gate, string choice)
        {
            if (!V2MayCount) yield break;
            var payload = new RomanceV2CounterRequest
            {
                kind = kind, metric_name = metric, gate_id = gate, choice_id = choice
            };
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            using (var request = new UnityWebRequest(v2Endpoint.TrimEnd('/'), "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(bytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 18;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                    Debug.LogWarning("[RomanceIQ V2] Aggregate counter request was not confirmed. HTTP " +
                        request.responseCode);
            }
        }
    }

}
