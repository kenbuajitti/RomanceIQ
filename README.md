# RomanceIQ V2 — Fixed illustration, independently scrolling prose (test patch v1)

This is a replacement for the **most recent V2 fullscreen + illustrated** reader script. It preserves the revised Supabase story, bookmarks, menu, FULLSCREEN control, pre-existing artwork, and the development-only/no-count settings. It changes **only** `RomanceIQV2.cs`.

## Installation

1. **Stop** Unity Play mode and save a backup of the currently working `RomanceIQV2.cs` (or create a Git commit).
2. Extract this ZIP and copy `Assets/Scripts/RomanceIQ/RomanceIQV2.cs` to the same location in the Unity project, replacing the existing file. Do **not** add a second copy.
3. Let Unity recompile. In the `RomanceIQController` Inspector leave `V2 Enable Preview`, `V2 Developer Test Mode`, `V2 Show Illustrations` checked, and `V2 Enable Aggregate Counting` **unchecked**.
4. Press Unity Play, then click PLAY. If your test bookmark already exists, use RESUME READING or START A NEW STORY.

## Expected behavior

- **Top of the reading area**: a fixed illustration, showing your existing backgrounds and Maya/Noah/Eli portraits. About 36% of the available reader area on desktop, 27% on narrow/portrait displays, with a 260px maximum.
- **Below the illustration**: all the chapter text scrolls inside the cream reading area; the picture no longer scrolls offscreen.
- **Chapter 5**: the pinned illustration switches to Maya + Eli when the paragraph introducing him scrolls into view, then switches back if the reader scrolls above his introduction. No new art is needed.
- **Decision pages and loading screens**: the artwork hides and the full-height reading area returns, so long choices are never crowded by a fixed picture.
- **FULLSCREEN**: works as in the previous patch (maximizes the Game view in the Unity Editor; WebGL relies on the native HTML fullscreen button). The MENU button remains.

## Boundaries

- This patch does not change the original `romanceiq-story` function or any older V1 scripts.
- It does not change database tables, content, security settings, counters, or saved V2 bookmarks.
- Keep aggregate counting off during testing. D2 remains preview-only until Chapter 6 is implemented.
- No new character art is provided: Claire does not appear in the existing Maya/Noah/Eli atlas.

## Test checklist

1. Start Chapter 1 and scroll down through several pages. Confirm the illustration stays in the same place while prose moves.
2. Click FULLSCREEN in the Unity Editor and confirm both art and text resize; click again to restore. (Or use Shift+Space over Game view.)
3. Check Chapter 2 and Chapter 3. Confirm the bottom chapter transition buttons are reachable by scrolling.
4. Make a D1 choice, check Chapters 4 and 5, and verify the pinned art changes when Eli is introduced in Chapter 5.
5. Click MENU, then PLAY > RESUME; check your chapter bookmark is still retained.
6. Check the Console for compile or runtime errors, particularly on WebGL. This patch has been statically inspected but **not compiled inside Unity**.
