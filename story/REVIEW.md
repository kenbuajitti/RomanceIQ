# Stage 2 — branch quality acceptance test

The authored canonical path starts with D1 option `canon_help_with_boundaries` and continues into Chapters 4–5 of the v2 novel. **Do not regenerate or overwrite it.**

Generate alternate Chapter 4 scenes for `career_protect_time` and `claire_work_together` using `run_stage2_groq.py`. Generate their separate Chapter 5 bridges using `--phase bridge`. Review each branch against the actual authored canonical prose.

Rubric, scored 1–5 by a human reader: (a) dialogue, (b) character fidelity, (c) attraction / relationship nuance, (d) continuity, (e) prose/pacing. Pass target: at least 20/25, **no critical story contradiction**, plus evidence that the decision actually changed Maya's actions. Scores are subjective, not model benchmarks.

Before moving to the second gate, verify that the career branch respects Maya's protected work time, and the Claire branch gives Claire genuine agency rather than reducing her to Noah's girlfriend. Both should introduce Eli plausibly without disclosing the film's conflicts yet.

Result status is **not tested** until the runner is called with the user's Groq API key and the resulting prose has been assessed. Neither this package nor its sample/initial prompts establishes OSS120B quality.

For playtesting, cache the two accepted scenes so early transitions are immediate. Randomize *visible* D1 option order once per playthrough and preserve stable semantic IDs; don't change internal IDs or path keys when shuffling.
