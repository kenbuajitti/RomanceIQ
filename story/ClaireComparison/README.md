# RomanceIQ — Claire branch model comparison

This package compares two models using **one scripted scene brief** after the reader selects `claire_work_together` at the end of Chapter 3.

**Included:** canonical Chapters 1–3 excerpt, the scene brief, a 768-word GPT-6 illustrative comparison scene, a Groq OSS120B runner with automatic 429 retries, and a blind evaluation scorecard. GPT-6 generated its sample here using the same scene plan and canon; it was not generated through the Groq runner and is not presented as an official benchmark.

## Windows PowerShell

1. Extract this ZIP into `C:\Users\ken_b\Repos\RomanceIQ\story\ClaireComparison` (or any folder you prefer).
2. Open PowerShell and go into that directory:

```powershell
cd C:\Users\ken_b\Repos\RomanceIQ\story\ClaireComparison
python -m pip install --upgrade groq
python run_claire_comparison.py --dry-run
```

3. If you have not set the Groq key in this PowerShell window, set it locally:

```powershell
$env:GROQ_API_KEY="gsk_your_actual_key_here"
```

4. Generate the **Groq** version, then prepare a blind comparison:

```powershell
python run_claire_comparison.py
python run_claire_comparison.py --blind
```

5. Read `blind_A.md` and `blind_B.md`. Score with `REVIEW_SCORECARD.md` **before** opening `blind_key.txt`. Upload `claire_oss_result.json` here for collaborative analysis.

## Files and preservation

- `scene_brief.md`: fixed beat-by-beat scene plan and continuity rules.
- `canonical_chapters_1_to_3.md`: opening from approved canonical v2, read by the runner.
- `GPT6_claire_scene.md`: GPT-6 reference sample, **not** provided to Groq in the prompt.
- `claire_oss_prompt.txt`: exact text sent to Groq (generated locally).
- `claire_oss_result.json`: actual Groq response and performance metadata (generated locally).
- `blind_A.md`, `blind_B.md`, `blind_key.txt`: created after generation.

The runner never connects to Unity or Supabase and never modifies your `stage2_actual_results.json` or `stage2_revised_results.json`. It skips a successful result on reruns unless you specify `--force`. Don't share the Groq key, and don't add secrets to your Git repository.

## What success would demonstrate

If both versions improve, scene planning likely matters more than adding constraints to an unplanned prompt. If GPT-6's scene is substantially stronger despite the same plan, model choice may matter for high-visibility story branches. Either way, evaluate human-facing prose before making technical engine changes.
