# Manual test checklist

[ ] Editor compiles with no errors after replacing (not duplicating) the files.
[ ] PLAY opens rewritten Chapters 1–3 from `romanceiq-v2`.
[ ] Scroll to bottom of Chapter 1 and press CONTINUE; same for Chapter 2/3.
[ ] D1 offers exactly 3 choices, in varying order between fresh runs.
[ ] Each D1 option fetches its own `chapter-4`, followed by its own `chapter-5`.
[ ] A network error shows RETRY without advancing milestones or rewriting the chosen route.
[ ] MENU then PLAY -> RESUME preserves chapter and selected D1 choice.
[ ] After Chapter 5, only an explicit D2 PREVIEW appears: no fake working options.
[ ] PRIVACY shows opt-out and local-save explanation; no Unity Analytics popup.
[ ] Unity Editor and development builds do not send POST counters.
[ ] Supabase zero-count verification still shows zeros after your test plays.
[ ] Original live itch.io game still runs untouched (do not deploy a build yet).
[ ] Check Unity WebGL browser console for CORS and mixed-content errors.

## Limitations to confirm before public release

- No complete Chapter 6/D2 implementation yet.
- A versioned cached story is separate from the existing `romanceiq-story` flow.
- Current server-side counters are aggregate and approximate; they need abuse controls.
- Test-mode exclusion is a build/client precaution, not a server-authenticated developer identity.
- `RomanceIQV2.cs` has not been compiled in a Unity editor here.
