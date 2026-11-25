#!/usr/bin/env python3
"""Generate a Chapter 5 continuation of the *approved GPT-6 Chapter 4* Claire route.

Run from the extracted package folder:
  python -m pip install --upgrade groq
  python run_claire_chapter5.py --dry-run   # no API call
  python run_claire_chapter5.py             # one Groq call, retries 429

Reads GROQ_API_KEY only from the environment; never writes or displays it.
Does not deploy anything, change Supabase, or modify earlier Stage-2 results.
"""
import argparse
import hashlib
import json
import os
import re
import shutil
import time
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parent
OPENING = ROOT / "canonical_chapters_1_to_3.md"
CHAPTER4 = ROOT / "GPT6_approved_chapter4.md"
SCENE_BRIEF = ROOT / "chapter5_scene_brief.md"
PROMPT_OUT = ROOT / "claire_chapter5_prompt.txt"
RESULT_OUT = ROOT / "claire_chapter5_oss.json"
PROSE_OUT = ROOT / "Groq_claire_chapter5.md"
MODEL = "openai/gpt-oss-120b"


def word_count(value: str) -> int:
    return len(re.findall(r"\b[\w’'-]+\b", value))


def read_inputs():
    for p in (OPENING, CHAPTER4, SCENE_BRIEF):
        if not p.is_file():
            raise SystemExit(f"Missing {p.name}. Extract the whole ZIP to one folder.")
    opening = OPENING.read_text(encoding="utf-8").strip()
    chapter4 = CHAPTER4.read_text(encoding="utf-8").strip()
    brief = SCENE_BRIEF.read_text(encoding="utf-8").strip()
    assert "But she wanted to find out." in opening, "Unexpected Chapter 3 ending."
    assert "Coffee with Claire, 11:30." in chapter4, "Wrong Chapter 4 reference."
    assert "Eli Rivera" in brief, "Missing Chapter 5 Eli scene plan."
    return opening, chapter4, brief


def make_prompt(opening: str, chapter4: str, brief: str) -> str:
    return (
        "Write the NEXT chapter of an understated contemporary romance in third-person "
        "limited past tense from Maya Chen's viewpoint. Do not repeat previous scenes. "
        "The supplied Chapter 4 is the *actual* immediately preceding history of this route; "
        "treat it as fixed and continue its relationships and events faithfully. "
        "The earlier canonical Chapters 1-3 establish the world and voice. "
        "Obey the beat-by-beat Chapter 5 brief but make dialogue and reactions feel spontaneous. "
        "Show Claire and Maya behaving like new friends; do not substitute another campaign planning meeting. "
        "When Eli enters, use what Maya learned from Claire to influence what she asks him. "
        "End BEFORE Maya accepts or declines Eli's editing-room invitation. "
        "Aim for 800-1,050 words, and use a complete final sentence. "
        "Output finished prose only: no headings, labels, beat numbers, notes, or choices.\n\n"
        "<chapter-5-brief>\n" + brief + "\n</chapter-5-brief>\n\n"
        "<canonical-chapters-1-to-3>\n" + opening + "\n</canonical-chapters-1-to-3>\n\n"
        "<approved-chapter-4-this-exact-route>\n" + chapter4 + "\n</approved-chapter-4-this-exact-route>\n\n"
        "Now write only Chapter 5 as a continuation of that exact route."
    )


def wait_seconds(error: Exception, attempt: int) -> float:
    response = getattr(error, "response", None)
    headers = getattr(response, "headers", None)
    if headers:
        raw = headers.get("retry-after")
        if raw:
            try:
                return max(2, min(180, float(raw) + 3))
            except ValueError:
                pass
    found = re.search(r"try again in\s+([0-9.]+)s", str(error), flags=re.I)
    if found:
        return max(2, min(180, float(found.group(1)) + 3))
    return min(180, 20 * (2 ** attempt))


def ask_groq(text: str, key: str, reasoning: str) -> dict:
    try:
        from groq import Groq, APIStatusError, APIConnectionError
    except ImportError as exc:
        raise SystemExit("Missing Groq SDK. Run: python -m pip install --upgrade groq") from exc

    started = time.perf_counter()
    with Groq(api_key=key, timeout=120.0, max_retries=0) as client:
        for attempt in range(7):
            try:
                out = client.chat.completions.create(
                    model=MODEL,
                    messages=[{"role": "user", "content": text}],
                    temperature=0.65,
                    top_p=0.95,
                    max_completion_tokens=2400,
                    reasoning_effort=reasoning,
                    reasoning_format="hidden",
                )
                break
            except APIStatusError as exc:
                if exc.status_code != 429:
                    raise RuntimeError(f"Groq HTTP {exc.status_code}: {str(exc)[:500]}") from exc
                message = str(exc).lower()
                if "tokens per day" in message or "daily limit" in message or " tpd" in message:
                    raise RuntimeError("Daily Groq limit reached; try again after quota resets.") from exc
                if attempt >= 6:
                    raise RuntimeError("Too many rate-limit retries; rerun later.") from exc
                delay = wait_seconds(exc, attempt)
                print(f"Groq TPM limit: retrying after {delay:.1f}s (attempt {attempt + 1}/6)", flush=True)
                time.sleep(delay)
            except APIConnectionError as exc:
                raise RuntimeError(f"Groq connection error: {str(exc)[:500]}") from exc

    choice = out.choices[0]
    passage = (choice.message.content or "").strip()
    if not passage:
        raise RuntimeError("Groq returned empty prose; nothing saved.")
    finish = str(choice.finish_reason or "unknown")
    warnings = []
    if not (800 <= word_count(passage) <= 1050):
        warnings.append("Outside requested 800-1050 word range")
    if finish == "length":
        warnings.append("Stopped at token limit; ending may be incomplete")
    if not passage.endswith((".", "?", "!", '”', '"', '’')):
        warnings.append("Ending may be incomplete; read final sentence")
    if re.search(r"\bchapter\s+[34]\b|\b(?:the player|the choice|the branch)\b", passage, flags=re.I):
        warnings.append("Possible leaked editorial or game terminology")
    # These are only cheap, non-authoritative checks; the human editorial review is required.
    return {
        "experiment": "romanceiq-d1-claire-ch5-continuity",
        "route": "claire_work_together",
        "model": out.model or MODEL,
        "reasoning_effort": reasoning,
        "source_chapter4_sha256": hashlib.sha256(CHAPTER4.read_bytes()).hexdigest(),
        "scene": passage,
        "word_count": word_count(passage),
        "finish_reason": finish,
        "seconds_including_retries": round(time.perf_counter() - started, 2),
        "usage": out.usage.to_dict() if out.usage is not None else {},
        "automatic_warnings": warnings,
        "human_review": "PENDING",
        "deployment_status": "NOT_DEPLOYED",
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dry-run", action="store_true", help="Write prompt only, do not call Groq")
    parser.add_argument("--force", action="store_true", help="Backup and regenerate this Chapter 5 result")
    parser.add_argument("--reasoning", choices=("low", "medium", "high"), default="low",
                        help="Model reasoning effort (default: low, matching earlier tests)")
    args = parser.parse_args()
    opening, ch4, brief = read_inputs()
    prompt = make_prompt(opening, ch4, brief)
    PROMPT_OUT.write_text(prompt + "\n", encoding="utf-8")
    print(f"Prepared {PROMPT_OUT.name} ({word_count(prompt)} words)")
    if args.dry_run:
        print("Dry run complete; no Groq request made.")
        return

    if RESULT_OUT.exists() and not args.force:
        print(f"Already exists: {RESULT_OUT.name}. Not overwritten. Use --force to back up and regenerate.")
        return
    key = os.environ.get("GROQ_API_KEY", "").strip()
    if not key:
        raise SystemExit("GROQ_API_KEY is not set in this PowerShell session. Do not paste it here.")
    print(f"Generating Claire-route Chapter 5 with {MODEL} (reasoning={args.reasoning})", flush=True)
    result = ask_groq(prompt, key, args.reasoning)
    if args.force:
        stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
        for path in (RESULT_OUT, PROSE_OUT):
            if path.exists():
                backup = path.with_name(f"{path.stem}.backup-{stamp}{path.suffix}")
                shutil.copy2(path, backup)
                print(f"Backed up {path.name} -> {backup.name}")

    RESULT_OUT.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    PROSE_OUT.write_text(result["scene"] + "\n", encoding="utf-8")
    print(f"Saved {RESULT_OUT.name} and {PROSE_OUT.name}")
    print(f"{result['word_count']} words | {result['seconds_including_retries']}s | finish={result['finish_reason']}")
    for warning in result["automatic_warnings"]:
        print("REVIEW WARNING:", warning)
    print("Please upload claire_chapter5_oss.json for literary review.")


if __name__ == "__main__":
    main()
