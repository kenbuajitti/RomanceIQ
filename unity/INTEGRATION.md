# Unity integration: replace the analytics SDK with minimal Supabase milestones

1. **Backup** your Unity project and the original `RomanceIQAnalytics.cs`.
2. **Replace**, don't add a second copy: swap the existing `RomanceIQAnalytics.cs` with the file here. It keeps old public method names as no-op compatibility shims. Do not remove Unity Services packages if other features need them.
3. Remove the **analytics consent popup UI and its trigger code** from the menu. The new counter workflow should be described in a suitable privacy notice. If any old consent choice remains, this script respects `SetPlayerChoice(false)`, unlike the previous forced-true code.
4. On game initialization, configure the **public Edge Function URL** (not Supabase service key!):

   ```csharp
   RomanceIQ.RomanceIQAnalytics.Configure(
       "https://YOUR-PROJECT.supabase.co/functions/v1/romanceiq-milestone",
       "canonical-v2");
   ```

5. On a *new story* action, call `RomanceIQAnalytics.ResetForNewStory()`; don't call on resume. Keep the existing save/resume logic unchanged.
6. When the real player clicks a D1 option, **before navigation**, call:

   ```csharp
   RomanceIQ.RomanceIQAnalytics.GateChoiceSelected("D1", stableChoiceId);
   ```

   The semantic D1 choice IDs are `canon_help_with_boundaries`, `career_protect_time`, and `claire_work_together`—NOT the UI button indexes `0/1/2`.

7. Once the selected branch's first narrative passage has **actually rendered** (not merely fetched, pre-generated, or cached), call:

   ```csharp
   RomanceIQ.RomanceIQAnalytics.GateContinuationDisplayed("D1");
   ```

8. For future D2–D9, seed their approved stable choice IDs in SQL first and call the same two methods with the corresponding gate ID.
9. Watch Supabase counts. Repeated button clicks should record once, and repeated HTTP retries must not increment. A reload between selection and continuation can undercount `continued_count` because this pilot intentionally does not persist the receipt across reloads. Address this if it becomes material.

The script does **not** infer engagement from `StoryStarted`, `StageReached`, or the presence of cached nodes. Those old SDK methods are no-ops here. It also does not automatically discover which Unity script handles the choice buttons; those two explicit callbacks must be wired into the actual UI code.

**Note on privacy and abuse**: Per-choice UUIDs are short-lived deduplication tokens, not persistent player IDs. Supabase/its infrastructure may still process network metadata. The function is publicly callable and therefore vulnerable to synthetic clicks or high request volume. Review privacy disclosures and enable reasonable gateway rate limits before advertising broadly. No service credentials belong in a WebGL build.
