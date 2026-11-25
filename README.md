# RomanceIQ rewrite — Supabase backend starter (Phase 1)

**Status: files generated locally; NOT executed against Supabase; NOT wired into Unity.**

**Version:** `lfn-rewrite-2026-11-25-v1`. This distinct version isolates the revised story from the current RomanceIQ cache and statistics. It doesn't delete or modify the legacy `story_nodes` or original analytics tables.

## Contents

- `sql/01_create_schema.sql`: additive tables, RLS, RPC; no destructive commands.
- `sql/02_seed_content.sql`: exact reviewed Chapters 1–5, route memory, zero-initialized D1 counters and milestone counters.
- `story/`: independently readable copied manuscripts; verify with `tests/validate_package.py`.
- `supabase/functions/romanceiq-v2/index.ts`: backend read endpoint and aggregate-only event endpoint.
- `unity/RomanceIQAggregateTracker.cs`: example Unity WebGL milestone reporter **separate from** your existing `RomanceIQAnalytics.cs` (does not disable it by itself).
- `sql/03_inspect_counters.sql`: read-only SQL reporting queries.
- `tests/validate_package.py`: integrity checks for story files and generated seed.

## Apply in order (review first; no access to your live project here)

1. Back up the Supabase project. Confirm that the new `ri2_*` table names do not conflict with existing app tables.
2. In the Supabase SQL Editor run **01_create_schema.sql**, then **02_seed_content.sql**. The seed is idempotent and will not reset nonzero counters on subsequent runs.
3. Verify `sql/03_inspect_counters.sql`: there should be **7 story nodes**, **3 D1 choice counters**, **8 milestone counters**, all counts zero.
4. Copy `supabase/functions/romanceiq-v2/index.ts` into your Supabase project, and configure the environment variable `RI2_ALLOWED_ORIGINS` with comma-separated **exact** origins for your itch.io WebGL embed and local test builds (e.g., your actual itch.io CDN origin, not just the game page URL). Origin is about browser CORS, **not authentication or rate limiting**.
5. Deploy the public Edge Function using the documented Supabase CLI command: `supabase functions deploy romanceiq-v2 --no-verify-jwt`. This endpoint is intentionally public so anonymous readers don't need accounts. Keep `SUPABASE_SERVICE_ROLE_KEY` or equivalent admin secrets **only in Edge Function environment**.
6. Test anonymous GET with `https://PROJECT.supabase.co/functions/v1/romanceiq-v2?path=opening`, then `?path=D1/career_protect_time/chapter-4`. The JSON contains `story_text` as Markdown; rendering and chapter/choice navigation still need Unity wiring.
7. Set up **two distinct builds**: a developer/test build with `enableCounters=false` and a production build with counters enabled. Only the production build should report real plays; disabling metrics in an editor/dev build does not identify you in a production WebGL build.
8. Wire choice-selected events to **explicit user clicks**, and continuation events only after the corresponding passage is actually shown. Do not emit them for pre-generation, cache hits, opening previews, or resume.
9. D2 alternative options are still editorially **provisional**, and there is no Chapter 6 yet. **Do not publish a D2 menu as live gameplay until its continuations exist.**

## API contract

- `GET ?path=opening` returns Ch1–3. `GET ?path=D1/<stable_choice_id>/chapter-4` or `chapter-5` returns approved content and route memory; no events are counted by GET.
- `POST {"kind":"milestone","metric_name":"d1_reached"}` increments the aggregate milestone counter.
- `POST {"kind":"choice_selected","gate_id":"D1","choice_id":"career_protect_time"}` increments that D1 option.
- `POST {"kind":"continued","gate_id":"D1","choice_id":"career_protect_time"}` increments continuation after display (never above selections).

No stable player IDs, analytic cookies, event receipts, names, IPs, or individual histories are stored in the `ri2_*` tables. **Counts are event totals, not unique readers**. With this strict privacy choice, retry deduplication, bot resistance, and perfect conversion accounting aren't possible without additional state. Cloud request logs may still contain technical metadata; keep a privacy notice and review applicable consent/opt-out obligations before launch.

### Story cache vs analytics

The path's `content_origin` is `canonical`, `gpt6_authored`, or future `gpt6_generated`; `was_prepopulated` is separately true/false. These describe how content came to exist. Creation never increments the count. A new GPT-6 path will be inserted with `was_prepopulated=false` only after it is complete and validated. This package deliberately **does not yet implement live GPT-6 generation** or touch the previous Groq generator.

### Technical limitations

- The original Unity scripts that own choice display/navigation have not been supplied here in full, so no production callbacks are patched automatically.
- The staging version must be independently tested before you swap your itch.io build. Existing saves and paths must not be silently migrated.
- The public event endpoint needs hosting-level abuse protection/rate limits; merely checking `Origin` is not sufficient. The server validates seeded paths and choices but cannot tell a human click from a scripted request.
- To preserve the strongest privacy guarantee, **we do not store an event-ID receipt**, so we don't retry failed event calls. This favors approximate rather than overstated precision.

## Quick local validation

In PowerShell, from the extracted package root:

```powershell
python tests/validate_package.py
```
