# RomanceIQ — Claire route Chapter 5 continuation test

**Purpose:** Determine whether Groq's `openai/gpt-oss-120b` can maintain Maya and Claire's *already established* friendship when writing the next chapter and introducing Eli.

This package is a **local editorial experiment**, not a Unity/Supabase patch. It does not call Supabase or modify any of the previous test files. It makes **one Groq generation request**, except for rate-limit retries.

## Setup on Windows

1. Extract the entire ZIP into a new folder, for example `C:\Users\ken_b\Repos\RomanceIQ\story\ClaireChapter5`.
2. Open **PowerShell** in that folder.
3. Install the official SDK if necessary: `python -m pip install --upgrade groq`.
4. Set your `GROQ_API_KEY` in **this PowerShell session** (do not paste it into code or chat). If you still have the same terminal from the previous run, the key may already be set.
5. Run:

   ```powershell
   python run_claire_chapter5.py
   ```

Or inspect the prompt **without an API call** first:

```powershell
python run_claire_chapter5.py --dry-run
```

The script writes:
- `claire_chapter5_prompt.txt`: full prompt for review.
- `claire_chapter5_oss.json`: generated story and performance metadata.
- `Groq_claire_chapter5.md`: prose-only file for easy reading.

Upload `claire_chapter5_oss.json` back to ChatGPT for an editorial comparison. It does **not** contain the API key.

## Source-of-truth files in the ZIP

- `canonical_chapters_1_to_3.md`: approved common opening.
- `GPT6_approved_chapter4.md`: approved Claire branch. **This is the actual immediate prior chapter**; the model sees it.
- `chapter5_scene_brief.md`: exact target for this test.
- `canonical_chapter5_reference_DO_NOT_PROMPT.md`: **authored canonical Noah-route Chapter 5**, held back for *later human review*. **Not** included in the model prompt. It is not the canon Claire-route Chapter 5, so don't expect identical wording or action.
- `REVIEW_SCORECARD.md`: dimensions for assessing continuity and quality.

## Safeguards and optional parameters

- Reads the Groq key from `GROQ_API_KEY` only. Never displays or saves it.
- If results already exist, **skips** rather than overwrites them. `--force` makes a timestamped backup before replacing.
- Automatically retries rate-limit HTTP 429 errors up to six times, respecting server wait times.
- Uses `reasoning_effort=low` by default, matching the previous Groq tests. Optional `--reasoning medium` or `--reasoning high` for a separate experiment; use `--force` if regenerating.
- Adds an automatic warning for out-of-target word counts or possible truncation, but **cannot evaluate literary quality or continuity automatically**.
- No Unity Analytics, Supabase tracking, or story cache changes are made by this script.
