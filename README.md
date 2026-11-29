# RomanceIQ V2 — Decision D2 and Chapter 6 (local editorial test)

This package adds **playable D2 choices and all nine locally stored Chapter 6 drafts** to the current pinned-illustration V2 reader, based on the user's latest working fullscreen-icon patch. **No Supabase or SQL modifications are required.** Chapters 1–5 still load from your existing `romanceiq-v2` function; Chapter 6 is served from the bundled local `.txt` assets. No OpenAI requests are made.

## Editorial status / safeguards

- The original Noah → Explore Eli Chapter 6 is the previously canonical manuscript, copied verbatim. The other eight are **unapproved editorial drafts**. This is not a public-release package.
- All Supabase aggregate counter calls are **hard-disabled in this test package**, even if someone accidentally enables the Inspector counting option or switches developer-test mode. No D2 counter registration is needed.
- Selecting D2 stores the selected stable ID only in a **local Unity PlayerPrefs bookmark**; nothing is posted to Supabase. The new field is backward-compatible with existing V2 bookmarks.
- The original 3-function/old RomanceIQ backend remains untouched. The revised `romanceiq-v2` endpoint remains unchanged.
- Chapter 6 stops at a clear review boundary; Chapter 7 / D3 are not implemented.

## Installation (Unity 6)

1. **Exit Play mode and back up your working project and current `RomanceIQV2.cs`.**
2. Extract this ZIP. Copy the entire enclosed `Assets` folder **into the ROOT of your Unity project** (where `Assets` already exists). Allow only the existing `Assets/Scripts/RomanceIQ/RomanceIQV2.cs` file to be replaced. The nine new `.txt` assets go in `Assets/Resources/RomanceIQ/V2Chapter6Preview/`.
3. **Do not leave duplicate `RomanceIQV2.cs` scripts** anywhere inside `Assets`.
4. Allow Unity to recompile. In the `RomanceIQ` Inspector keep **V2 Enable Preview ON**, **V2 Developer Test Mode ON**, **V2 Enable Aggregate Counting OFF** and **V2 Endpoint** set to your already working Supabase `romanceiq-v2` URL.
5. Press Play. Use your existing saved V2 run and finish Chapter 5, or choose **START A NEW STORY** to replay from the opening. At D2 pick any of three choices and read Chapter 6.
6. After the Chapter 6 ending, use **COMPARE ANOTHER D2 CHOICE** to replay the same D1 route with another D2 option. For other D1 routes, start a new story.

## What to expect

- The fixed portrait and scrolling text layout remains unchanged, including 9:16 portrait mode and the working four-corner fullscreen icon.
- D2 choice captions appear after Chapter 5; route-specific Chapter 6 prose follows from local assets.
- The chapter-6 page displays **EDITORIAL TEST**, and the end page does not offer an unimplemented Chapter 7.
- Maya/Noah/Eli visuals reuse the existing asset atlas. Claire does not yet have a matching portrait, so no incorrect character is substituted.
- Unity save/resume remembers the D1 + D2 choices without altering the original game save data.

## Verify without side effects

1. Confirm the new D2 page offers exactly three options.
2. Read one branch of Chapter 6 and use MENU → PLAY → RESUME to confirm the same chapter opens.
3. Compare a second D2 choice; confirm the title/text changes.
4. Repeat with other D1 routes as desired.
5. Confirm Inspector counting remains OFF. No SQL action should be performed.

**Important:** Do not deploy this ZIP to itch.io or a store. Review the eight new drafts and approve the D2 choice wording first; then we can seed approved Chapter 6 nodes in Supabase, update the server contract and re-enable a hardened aggregate counter strategy.

The patch was statically verified but cannot be compiled or run inside this workspace's Unity Editor. Restore your backed-up `RomanceIQV2.cs` if Unity reports compilation errors.
