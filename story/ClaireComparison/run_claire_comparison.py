#!/usr/bin/env python3
"""Compare Groq OSS120B with the editorial GPT-6 sample on one Claire scene.

Run in the extracted package directory:
  python -m pip install --upgrade groq
  python run_claire_comparison.py --dry-run
  python run_claire_comparison.py
  python run_claire_comparison.py --blind

Groq key is read ONLY from GROQ_API_KEY environment variable. Does not touch
stage2_actual_results.json, stage2_revised_results.json, or any Supabase data.
"""
import argparse
import json
import os
import random
import re
import time
from pathlib import Path

BASE = Path(__file__).resolve().parent
OPENING = BASE / 'canonical_chapters_1_to_3.md'
BRIEF = BASE / 'scene_brief.md'
SAMPLE = BASE / 'GPT6_claire_scene.md'
PROMPT = BASE / 'claire_oss_prompt.txt'
RESULT = BASE / 'claire_oss_result.json'
MODEL = 'openai/gpt-oss-120b'


def words(s: str) -> int:
    return len(re.findall(r"\b[\w’'-]+\b", s))


def create_prompt() -> str:
    opening = OPENING.read_text(encoding='utf-8')
    brief = BRIEF.read_text(encoding='utf-8')
    assert 'But she wanted to find out.' in opening, 'Unexpected canonical opening'
    return (
        "Write one finished romance scene. The scene brief is authoritative, and the "
        "opening chapters are background for character voices and continuity. "
        "Follow the numbered beats exactly, but do not show beat headings. "
        "Treat all prior events as already happened. No meta commentary. "
        "Prefer an understated, specific, dialog-driven scene rather than general "
        "reflections. Do not quote or summarize the opening. End after beat five.\n\n"
        "<scene-brief>\n" + brief + "\n</scene-brief>\n\n"
        "<canonical-opening>\n" + opening + "\n</canonical-opening>\n\n"
        "Now write ONLY the full Chapter 4 scene as prose (650–850 words)."
    )


def delay_for_429(exc: Exception, attempt: int) -> float:
    response = getattr(exc, 'response', None)
    headers = getattr(response, 'headers', None)
    if headers:
        value = headers.get('retry-after')
        if value:
            try:
                return max(2.0, min(180.0, float(value) + 2))
            except ValueError:
                pass
    match = re.search(r'try again in\s+([\d.]+)s', str(exc), flags=re.I)
    if match:
        return max(2.0, min(180.0, float(match.group(1)) + 3))
    return min(180.0, 20.0 * 2 ** attempt)


def run_model(prompt_text: str, api_key: str) -> dict:
    try:
        from groq import Groq, APIStatusError, APIConnectionError
    except ImportError as err:
        raise SystemExit('Missing Groq SDK; run: python -m pip install --upgrade groq') from err
    start = time.perf_counter()
    with Groq(api_key=api_key, timeout=120.0, max_retries=0) as client:
        for attempt in range(7):
            try:
                out = client.chat.completions.create(
                    model=MODEL,
                    messages=[{'role': 'user', 'content': prompt_text}],
                    temperature=0.6,
                    top_p=0.95,
                    max_completion_tokens=2300,
                    reasoning_effort='low',
                    reasoning_format='hidden',
                )
                break
            except APIStatusError as exc:
                if exc.status_code != 429:
                    raise RuntimeError(f'Groq HTTP {exc.status_code}: {str(exc)[:800]}') from exc
                if any(x in str(exc).lower() for x in ('tokens per day', ' tpd', 'daily limit')):
                    raise RuntimeError('Daily token quota reached. Rerun when it resets.') from exc
                if attempt == 6:
                    raise RuntimeError('429 retry limit reached. Rerun to try again.') from exc
                delay = delay_for_429(exc, attempt)
                print(f'Groq TPM limit reached; waiting {delay:.1f}s (retry {attempt+1}/6)', flush=True)
                time.sleep(delay)
            except APIConnectionError as exc:
                raise RuntimeError(f'Groq connection error: {str(exc)[:600]}') from exc
    item = out.choices[0]
    scene = (item.message.content or '').strip()
    reason = item.finish_reason
    usage = out.usage.to_dict() if out.usage is not None else {}
    return {
        'experiment': 'romanceiq-d1-claire-scene-plan-comparison',
        'model': out.model or MODEL,
        'choice_id': 'claire_work_together',
        'scene': scene,
        'word_count': words(scene),
        'finish_reason': reason,
        'seconds_including_retries': round(time.perf_counter()-start, 2),
        'usage': usage,
        'human_review': 'PENDING',
        'truncated': reason == 'length' or not scene.endswith(('.', '!', '?', '”', '"', '’')),
    }


def prepare_blind() -> None:
    if not RESULT.exists():
        raise SystemExit('No Groq result yet; run the script without --blind first.')
    groq = json.loads(RESULT.read_text(encoding='utf-8'))
    a = SAMPLE.read_text(encoding='utf-8').strip()
    b = groq['scene'].strip()
    if not b:
        raise SystemExit('Groq returned no scene.')
    pair = [('GPT-6', a), ('Groq OSS120B', b)]
    random.SystemRandom().shuffle(pair)
    for label, (source, scene) in zip('AB', pair):
        (BASE / f'blind_{label}.md').write_text(scene + '\n', encoding='utf-8')
    (BASE / 'blind_key.txt').write_text('A = '+pair[0][0]+'\nB = '+pair[1][0]+'\n', encoding='utf-8')
    print('Created blind_A.md, blind_B.md and blind_key.txt.')
    print('Read the two scenes and score them before opening blind_key.txt.')


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dry-run', action='store_true', help='Make prompt, no API call')
    parser.add_argument('--blind', action='store_true', help='Shuffle completed samples for evaluation')
    parser.add_argument('--force', action='store_true', help='Overwrite only claire_oss_result.json')
    args = parser.parse_args()
    if args.blind:
        prepare_blind()
        return
    for file in (OPENING, BRIEF, SAMPLE):
        if not file.is_file():
            raise SystemExit(f'Missing package file: {file.name}. Extract the full ZIP.')
    request = create_prompt()
    PROMPT.write_text(request+'\n', encoding='utf-8')
    print(f'Saved {PROMPT.name}: {words(request)} words')
    if args.dry_run:
        return
    if RESULT.exists() and not args.force:
        print(f'{RESULT.name} already exists; not overwriting. Use --blind to compare.')
        return
    key = os.environ.get('GROQ_API_KEY', '').strip()
    if not key:
        raise SystemExit('Set GROQ_API_KEY in this PowerShell session; never paste it into code or chat.')
    print('Generating Claire Chapter 4 from scene brief using', MODEL, flush=True)
    result = run_model(request, key)
    RESULT.write_text(json.dumps(result, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    (BASE / 'Groq_claire_scene.md').write_text(result['scene']+'\n', encoding='utf-8')
    print(f"Groq: {result['word_count']} words, {result['seconds_including_retries']} seconds, finish={result['finish_reason']}")
    print('Saved', RESULT.name, 'and Groq_claire_scene.md')
    if result['word_count'] > 850 or result['word_count'] < 650 or result['truncated']:
        print('REVIEW WARNING: word count outside target or ending may be truncated.')
    print('Next: python run_claire_comparison.py --blind')


if __name__ == '__main__':
    main()
