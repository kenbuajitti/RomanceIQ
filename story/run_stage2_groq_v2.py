#!/usr/bin/env python3
"""RomanceIQ Stage 2: controlled second-pass Chapter 4 Groq experiment.

Keeps original stage2_actual_results.json untouched, generates to
stage2_revised_results.json, and uses the same OSS120B model and D1 choice IDs.

Requires next to this file:
  The_Last_First_Night_Canonical_Condensed_v2.md
  D1_stage2.json

Usage:
  python run_stage2_groq_v2.py --dry-run
  python run_stage2_groq_v2.py

Groq Python SDK required for live requests: python -m pip install --upgrade groq
Set GROQ_API_KEY as an environment variable; never put it in this script.
"""
import argparse
import json
import os
import re
import time
from pathlib import Path

BASE = Path(__file__).resolve().parent
STORY_PATH = BASE / 'The_Last_First_Night_Canonical_Condensed_v2.md'
SPEC_PATH = BASE / 'D1_stage2.json'
OUT_PATH = BASE / 'stage2_revised_results.json'
PROMPTS_PATH = BASE / 'stage2_revised_prompts.json'
ORIGINAL_PATH = BASE / 'stage2_actual_results.json'
MODEL = 'openai/gpt-oss-120b'


def word_count(text):
    return len(re.findall(r"\b[\w’'-]+\b", text))


COMMON = """You are writing finished prose for an interactive contemporary romance, The Last First Night.
The player has chosen ONE deliberate emotional direction at the end of Chapter 3.
Your job is to make that choice cause an observable change in action, relationship dynamics, and the ending of the scene.

STYLE: Write third-person limited through Maya, past tense; dialogue with distinct voices, teasing with an edge, concrete behavior, emotional subtext, and a short dramatic arc. Match the restraint and conversational wit of the canonical opening. This is literary scene writing, not a screenplay or a synopsis. Show emotions in what people risk saying and doing, not in narrator interpretations. No headings, menus, choice prompts, commentary, JSON, or private metrics.

LENGTH: Aim for 650–750 words; acceptable 600–800. Write ONE focused Chapter 4 scene taking place about two days after the end of Chapter 3. Avoid introductory recaps. Reach a satisfying but OPEN emotional turn, not a moral-of-the-story conclusion. Allocate at least a third of the scene to character dialogue, but keep natural action and setting.

STORY FACTS (nonnegotiable):
- Maya Chen, 25, is an experienced graphic designer recently laid off in Atlanta; she is temporarily staying at her parents' house in Asheville and contemplating independent work. She is NOT a spreadsheet analyst. She is still Daniel's girlfriend (he is in Atlanta).
- Maya and Noah Bennett were close in high school, had a near-kiss three years ago, and have already reunited in Chapter 2. They spar with affectionate wit but have unresolved history. Noah manages The Marquee, an aging Art Deco cinema/live venue. The projector is in an upstairs projection booth, not on the stage.
- Claire is already Noah's girlfriend of about 18 months. Maya and Claire ALREADY MET in Chapter 3, shook hands, joked, discussed the upcoming banner, and spoke briefly about Claire's younger brother receiving treatment in Durham. Never introduce them to one another again or portray Claire as an obstacle/villain. Noah and Claire's relationship is serious and intact.
- The Marquee is struggling with attendance, repairs and redevelopment pressure. Maya said she could look at campaign materials, but explicitly did NOT commit to running the campaign. She may come to Saturday's screening; she has not promised.
- At end of Chapter 3 Maya was outside The Marquee sketching its faded sign, feeling the first spark of professional inspiration since her dismissal. She does NOT have an unexplained key to the building or access to someone else's private papers.
- Nobody knows anything about Noah's later $4,000 restricted-funds diversion. Do not mention, hint at, or foreshadow that reveal, Eli's undisclosed financing, an electrical emergency, a breakup, or a kiss. Keep the established couples' boundaries intact.

QUALITY GUARDRAILS:
- The effect of the player's choice MUST NOT be undone by automatically making Maya the full-time campaign designer/manager.
- No unexplained objects or abilities (keys, folders appearing at home, on-phone laptop, projector on stage, etc.).
- Avoid sentimental metaphors about the cinema's heartbeat, pulse, soul, rebirth, lights staying on, and repeated dust/silhouette imagery. Avoid lofty speeches about saving the place.
- Do not recap the lesson or end with abstract lines about hope, futures, promises, or canvases.
- Make the other characters emotionally independent. They can politely disagree, misunderstand, or surprise Maya.

Below are the authoritative first three chapters. The bullet list above summarizes facts you must obey; the opening supplies voices, timing, and emotional context.
<canonical-opening>
{opening}
</canonical-opening>

DECISION SELECTED: {choice_id}
INTENDED READER-FACING DIRECTION: {direction}
HIDDEN STORY-STATE DELTAS (do not include in prose): {effects}

{branch_instructions}

Write ONLY the final Chapter 4 scene. Before answering, silently verify: 600–800 words, no continuity contradictions, and a distinctly different emotional consequence from the other available D1 paths. Do not write that verification.
"""

CAREER = """CAREER-PATH SPECIFIC REQUIREMENTS:
- Maya protects a specific block of time to pursue paid independent design work. This MUST visibly cost her availability to Noah. Put an actual opportunity or scheduled pitch in conflict with a concrete campaign request.
- Stage a meaningful exchange with Noah: she sets her limit without apologizing for needing a career. Noah is not controlling or cruel; his disappointment is understandable because the cinema needs help. Their familiar banter should complicate rather than erase the tension.
- Maya does NOT lead the campaign, provide a complete banner mock-up, acquire an office at The Marquee, or immediately reverse her chosen priority. She can offer a very small, clearly bounded favor after her own work, or point him to another volunteer.
- End on a specific, slightly uncomfortable action or line: Noah finds another way forward, and Maya accepts a small emotional distance as the cost of her autonomy. No cinematic closure or status summary.
- Keep Claire present in the world without making this a Claire-centered scene. Do not introduce Eli yet.
"""

CLAIRE = """CLAIRE-FRIENDSHIP-PATH SPECIFIC REQUIREMENTS:
- Maya deliberately seeks Claire out at The Marquee to work with HER, not to gain access to Noah; they already know one another. There is a simple practical reason (patron stories / banner preparation) for being together.
- Use the shared task only as the occasion for real dialogue. The relationship should change through mutual curiosity, humor, and a specific disagreement or vulnerability. No extended technical discussion of banner fonts, trim, color gradients, QR codes, file formats, or printing schedules.
- Claire has her own opinions and obligations, not just a girlfriend role. Her brother's treatment is known in general terms; do not invent detailed diagnoses or new disclosures. Let Claire offer Maya an insight, and Maya offer Claire something beyond free labor.
- Noah can appear briefly, but he MUST NOT introduce Maya to Claire or dominate their conversation. An ordinary affectionate moment between Noah and Claire makes Maya confront an uncomfortable truth: she likes Claire and cannot treat her as merely a romantic complication.
- End with a concrete invitation, exchange, or unfinished conversation that Maya values, coupled with a real cost to her private fantasy about Noah. This is a friendship branch, not a second campaign-management branch.
- Do not introduce Eli yet.
"""


def make_prompt(choice, opening):
    if choice['id'] == 'career_protect_time':
        branch = CAREER
    elif choice['id'] == 'claire_work_together':
        branch = CLAIRE
    else:
        raise ValueError(f"Unexpected generated choice: {choice['id']}")
    return COMMON.format(
        opening=opening,
        choice_id=choice['id'],
        direction=choice['direction'],
        effects=json.dumps(choice['effects'], ensure_ascii=False, sort_keys=True),
        branch_instructions=branch,
    )


def retry_seconds(error, attempt):
    response = getattr(error, 'response', None)
    headers = getattr(response, 'headers', {}) if response is not None else {}
    val = headers.get('retry-after') if headers is not None else None
    if val is not None:
        try:
            return max(2.0, min(180.0, float(val) + 2))
        except ValueError:
            pass
    m = re.search(r'try again in\s+([0-9]+(?:\.[0-9]+)?)\s*s', str(error), re.I)
    if m:
        return max(2.0, min(180.0, float(m.group(1)) + 3))
    return min(180.0, 20.0 * 2 ** attempt)


def call_groq(prompt_text, api_key):
    try:
        from groq import Groq, APIStatusError, APIConnectionError
    except ImportError as exc:
        raise SystemExit('Please run: python -m pip install --upgrade groq') from exc
    start = time.perf_counter()
    # SDK automatic retries disabled so we can honor the provider's TPM wait time.
    with Groq(api_key=api_key, timeout=120.0, max_retries=0) as client:
        for attempt in range(7):
            try:
                answer = client.chat.completions.create(
                    model=MODEL,
                    messages=[{'role': 'user', 'content': prompt_text}],
                    temperature=0.7,
                    top_p=0.95,
                    # Less permissive than the old 3200 but enough for 600-800 words.
                    max_completion_tokens=1800,
                    reasoning_effort='low',
                    reasoning_format='hidden',
                )
                break
            except APIStatusError as exc:
                if exc.status_code != 429:
                    raise RuntimeError(f'Groq HTTP {exc.status_code}: {str(exc)[:500]}') from exc
                low = str(exc).lower()
                if 'tokens per day' in low or ' tpd' in low:
                    raise RuntimeError('Groq daily token limit reached. Try again after reset.') from exc
                if attempt >= 6:
                    raise RuntimeError('Too many 429 retries. Successful branches are saved; rerun to resume.') from exc
                pause = retry_seconds(exc, attempt)
                print(f'Groq TPM limit reached; waiting {pause:.1f}s before retry {attempt + 1}/6', flush=True)
                time.sleep(pause)
            except APIConnectionError as exc:
                raise RuntimeError(f'Groq connection error: {str(exc)[:500]}') from exc
    chosen = answer.choices[0]
    usage = answer.usage.to_dict() if answer.usage else {}
    result = {
        'text': (chosen.message.content or '').strip(),
        'model': answer.model or MODEL,
        'seconds': round(time.perf_counter() - start, 2),
        'usage': usage,
        'finish_reason': chosen.finish_reason,
        'human_review': 'PENDING — not automatically passed',
    }
    result['word_count'] = word_count(result['text'])
    result['word_count_review_needed'] = not 600 <= result['word_count'] <= 800
    result['possible_truncation'] = result['finish_reason'] == 'length'
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dry-run', action='store_true', help='Prepare revised prompts without contacting Groq')
    args = parser.parse_args()

    if not STORY_PATH.is_file() or not SPEC_PATH.is_file():
        raise SystemExit('Place this script beside the existing canonical-v2 manuscript and D1_stage2.json in your story folder.')
    novel = STORY_PATH.read_text(encoding='utf-8')
    if '## Chapter 4 —' not in novel:
        raise SystemExit('Canonical document must include Chapter 4 heading.')
    opening = novel.split('## Chapter 4 —', 1)[0].strip()
    if 'But she wanted to find out.' not in opening:
        raise SystemExit('Unexpected Chapter 3 ending: verify canonical-v2 manuscript.')
    spec = json.loads(SPEC_PATH.read_text(encoding='utf-8'))
    if spec.get('gate_id') != 'D1':
        raise SystemExit('This runner expects D1_stage2.json.')
    choices = [c for c in spec['choices'] if c['source'] == 'generated']
    expected = {'career_protect_time', 'claire_work_together'}
    if {c['id'] for c in choices} != expected:
        raise SystemExit('Unexpected choice IDs. Check your D1_stage2.json.')

    prompts = {choice['id']: make_prompt(choice, opening) for choice in choices}
    PROMPTS_PATH.write_text(json.dumps({
        'experiment': 'stage2-revised-v2', 'phase': 'first', 'model': MODEL, 'prompts': prompts,
    }, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Saved revised prompts:', PROMPTS_PATH)
    if args.dry_run:
        for choice in choices:
            print(f"  {choice['id']}: {word_count(prompts[choice['id']])} prompt words")
        return

    api_key = os.environ.get('GROQ_API_KEY')
    if not api_key:
        raise SystemExit('GROQ_API_KEY is not set in this PowerShell session. Do not share your key.')
    previous = json.loads(OUT_PATH.read_text(encoding='utf-8')) if OUT_PATH.exists() else {}
    previous.setdefault('first', {})
    old = json.loads(ORIGINAL_PATH.read_text(encoding='utf-8')) if ORIGINAL_PATH.exists() else {}

    for choice in choices:
        choice_id = choice['id']
        if choice_id in previous['first']:
            print('Previously generated revised scene; skip', choice_id)
            continue
        print('Generating revised Chapter 4:', choice_id, flush=True)
        result = call_groq(prompts[choice_id], api_key)
        previous['first'][choice_id] = result
        # Save each success immediately so a later 429/error cannot destroy it.
        OUT_PATH.write_text(json.dumps(previous, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        prior = old.get('first', {}).get(choice_id, {})
        prior_count = prior.get('word_count', '?')
        print(f"  Old: {prior_count} words | New: {result['word_count']} words | {result['seconds']}s | finish={result['finish_reason']}", flush=True)
        if result['word_count_review_needed'] or result['possible_truncation']:
            print('  REVIEW WARNING: length out of target or model stopped at token limit', flush=True)
    print('Saved revised results:', OUT_PATH)
    print('Original results were NOT changed:', ORIGINAL_PATH)


if __name__ == '__main__':
    main()
