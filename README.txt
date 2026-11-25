RomanceIQ transition timing diagnostics (second experiment)
============================================================
PURPOSE
See whether stages 13, 17 and 21 are slow because generation was unfinished,
versus delays between receiving a prefetched scene and showing it.

IMPORTANT: This is an ADD-ON to the earlier pre-generation test; it does not
remove or redo that patch. No Supabase database, API, analytics schema or
story-generation changes are made.

INSTALL
1. Commit or back up the current working Unity project.
2. Replace (overwrite) the OLD file:
     Assets/Scripts/RomanceIQ/RomanceIQPrefetch.cs
   with the NEW version from this archive.
3. Copy apply_diagnostics.py to your Unity project root, then run:
     python apply_diagnostics.py
   (On Windows, `py apply_diagnostics.py` is also common.)
   The script checks both insertion points and saves a backup before editing.
4. Alternatively, make TWO manual insertions in
   Assets/Scripts/RomanceIQ/RomanceIQOnline.cs:
     a) Add VNDiagnosticForegroundStart(); as the FIRST statement inside
        IEnumerator VNLoadOnlineStory() { ... }
     b) Add VNDiagnosticForegroundDone(); immediately AFTER ShowVNNode();
        and BEFORE the existing VNStartPrefetch(nodeId, path, received.choices);
   Do NOT add new VNStartPrefetch() calls or modify other online loading logic.
5. Build WebGL and deploy to itch.io. Open browser Developer Tools > Console,
   enable Info messages, and filter for: [RomanceIQ Perf]
   The new Unity Inspector switch vnLogPrefetchDiagnostics should be enabled.

HOW TO READ THE LOGS
  stage=13 event=prefetch_start
      The client requested one possible stage-13 continuation in background.
  stage=13 event=prefetch_ready elapsed_ms=... pending_polls=...
      The backend returned HTTP 200 for the background request; it is ready.
  stage=13 event=foreground_start prefetch_at_choice=ready|running|none|...
      What the client knew about the selected path at the moment of selection.
  stage=13 event=foreground_visible total_ms=... prefetch_at_choice=...
      Total elapsed from entering foreground loading coroutine until rendering.
  stage=13 event=prefetch_pending polls=... elapsed_ms=...
      The server has returned 202 at least once; generation is not yet ready.

STAGE NUMBERS
The diagnostic uses StageReached semantics: stage = completed choices + 1.
The prefetch dispatch line names both the displayed stage and upcoming stage.
No choice contents, path contents or story text are written to diagnostic logs.

INTERPRETATION
 - prefetch_at_choice=ready, but foreground total_ms high:
     The prefetch was successful; inspect foreground HTTP/polling, UI
     transition, and server cache retrieval rather than generation.
 - prefetch_at_choice=running or none:
     The next scene was not observed ready when the player selected the choice.
     Slowdown can be generation, request concurrency, or request errors.
 - prefetch_ready takes a long time at 13/17/21:
     Investigate server generator prompts/context, queued work, and model time.
 - Repeated prefetch_failed or prefetch_timeout:
     Check Edge Function logs, request limits and generation statuses.

LIMITATIONS
 - This measures client-observed events. It cannot measure internal LLM
   latency or verify the foreground HTTP response's cached=true without
   a separate code change to VNLoadOnlineStory or matching Supabase logs.
 - It does not remove the existing deliberate minimum loading delay.
 - Prefetch still starts up to 3 requests per branching stage and can
   increase AI API usage compared to generating only the chosen path.
 - Not tested in the user's Unity editor (source file not attached).

ROLLBACK
  Restore Assets/Scripts/RomanceIQ/RomanceIQOnline.cs from the
  .before-diagnostics.bak file made by the installer script (or remove
  the two diagnostic method calls you added manually).
  Restore the old RomanceIQPrefetch.cs from the earlier test ZIP.
