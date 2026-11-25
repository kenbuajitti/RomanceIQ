#!/usr/bin/env python3
"""Offline prompt preparation or real Groq OSS120B Stage-2 branch evaluation.

Place the canonical-v2 manuscript in this script's directory (see README).
No key is needed for --dry-run. Real calls require GROQ_API_KEY in the environment.

  python run_stage2_groq_retry.py --dry-run
  python run_stage2_groq_retry.py --phase first
  python run_stage2_groq_retry.py --phase bridge

This is an editorial test, not a deployed game server or an automatic quality judge.
"""
import argparse
import json
import os
import re
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent
MODEL = 'openai/gpt-oss-120b'
URL = 'https://api.groq.com/openai/v1/chat/completions'
STORY = ROOT / 'The_Last_First_Night_Canonical_Condensed_v2.md'
SPEC = ROOT / 'D1_stage2.json'
OUT = ROOT / 'stage2_actual_results.json'
PROMPTS = ROOT / 'stage2_prompts.json'

def wc(s):
    return len(re.findall(r"\b[\w’'-]+\b", s))

def prompt(phase, choice, opening, earlier=''):
    state = choice['effects']
    content = (
      "You are drafting a scene for The Last First Night, an interactive romance.\n"
      "Write finished story prose only. Third-person limited on Maya, past tense, understated humor, distinctive dialogue, concrete gestures, romantic subtext. Avoid generic emotional exposition.\n"
      "All established relationships have boundaries: Daniel is still Maya's boyfriend, Noah is still with Claire. Don't make Claire a villain; respect Maya's independence.\n"
      "Do not prematurely reveal the missing $4,000, Eli's financing, the electrical emergency, a breakup, a kiss, or future plot turns.\n"
      "Do NOT include menus, headings, choices, commentary, state summaries, or JSON.\n"
      "The branch should preserve its own choices and logically lead toward a possible decision about documentary filmmaker Eli near the end of Chapter 5.\n"
      f"The semantic choice ID is {choice['id']}. This is not a ranking: {choice['direction']}\n"
      f"Story-state intended metric changes (PRIVATE, never show them in text): {json.dumps(state)}\n"
      f"SHARED NARRATIVE OPENING (Chapters 1–3, authoritative):\n<opening>\n{opening}\n</opening>\n"
    )
    if phase == 'first':
        return content + "TASK: Write a fresh 500–700 word Chapter 4 continuation immediately after Chapter 3 ends. Make the decision visibly consequential in action; develop a small scene with a satisfying change. Do not resolve the central plot."
    return content + (
        f"EARLIER BRANCH CHAPTER 4 (must respect every established fact):\n<branch>\n{earlier}\n</branch>\n"
        "TASK: Write a 500–700 word Chapter 5 bridge. Preserve that particular branch's commitments. Bring Eli naturally into the story by the end and finish BEFORE Maya decides whether and how to collaborate with him. No preemptive answer to D2. The Marquee campaign moves forward without Maya having been magically made its manager."
    )

def _retry_delay(error, attempt):
    """Use Groq's Retry-After header or its human-readable wait suggestion."""
    response = getattr(error, 'response', None)
    headers = getattr(response, 'headers', {}) if response is not None else {}
    header = headers.get('retry-after') if headers is not None else None
    if header:
        try:
            return min(120.0, max(2.0, float(header) + 2.0))
        except ValueError:
            pass
    message = str(error)
    match = re.search(r"try again in\s+([0-9]+(?:\.[0-9]+)?)\s*s", message, re.I)
    if match:
        return min(120.0, max(2.0, float(match.group(1)) + 2.0))
    return min(120.0, 20.0 * 2 ** attempt)


def call_model(p, key):
    """Groq SDK with controlled TPM rate-limit retries; no key written to disk."""
    try:
        from groq import Groq, APIStatusError, APIConnectionError
    except ImportError as e:
        raise SystemExit('Groq SDK is missing. Install it with: python -m pip install --upgrade groq') from e

    start = time.perf_counter()
    max_rate_limit_retries = 6
    with Groq(api_key=key, timeout=120.0, max_retries=0) as client:
        for attempt in range(max_rate_limit_retries + 1):
            try:
                out = client.chat.completions.create(
                    model=MODEL,
                    messages=[{'role': 'user', 'content': p}],
                    temperature=0.7,
                    top_p=0.95,
                    max_completion_tokens=3200,
                    reasoning_effort='low',
                    reasoning_format='hidden',
                )
                break
            except APIStatusError as e:
                if e.status_code != 429:
                    raise RuntimeError(f'Groq HTTP {e.status_code}: {str(e)[:600]}') from e
                if 'tokens per day' in str(e).lower() or ' tpd' in str(e).lower():
                    raise RuntimeError('Groq daily token limit reached; retry after the daily reset or check your plan.') from e
                if attempt == max_rate_limit_retries:
                    raise RuntimeError('Groq rate-limited too many times; your successful outputs were already saved, so rerun later to resume.') from e
                delay = _retry_delay(e, attempt)
                print(f'Groq token-per-minute limit reached (HTTP 429). '
                      f'Waiting {delay:.1f}s before retry {attempt + 1}/{max_rate_limit_retries}...', flush=True)
                time.sleep(delay)
            except APIConnectionError as e:
                raise RuntimeError(f'Groq connection failed: {str(e)[:600]}') from e

    usage = out.usage.to_dict() if out.usage is not None else {}
    return {
        'text': (out.choices[0].message.content or '').strip(),
        'model': out.model or MODEL,
        'seconds': round(time.perf_counter() - start, 2),
        'usage': usage,
    }

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--dry-run',action='store_true',help='Write prompts only; no API call')
    ap.add_argument('--phase',choices=('first','bridge'),default='first')
    args=ap.parse_args()
    if not STORY.exists():
        raise SystemExit('Missing story: copy The_Last_First_Night_Canonical_Condensed_v2.md into the story/ directory')
    novel=STORY.read_text(encoding='utf-8')
    opening=novel.split('## Chapter 4 —',1)[0].strip()
    assert 'But she wanted to find out.' in opening and '## Chapter 3' in opening
    spec=json.loads(SPEC.read_text(encoding='utf-8'))
    choices=[c for c in spec['choices'] if c['source']=='generated']
    prior=json.loads(OUT.read_text(encoding='utf-8')) if OUT.exists() else {}
    calls={}
    for c in choices:
        earlier=prior.get('first',{}).get(c['id'],{}).get('text','')
        if args.phase=='bridge' and not earlier:
            raise SystemExit(f"Missing first-stage result for {c['id']}; run --phase first first")
        calls[c['id']]=prompt(args.phase,c,opening,earlier)
    PROMPTS.write_text(json.dumps({'phase':args.phase,'model':MODEL,'prompts':calls},indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    print('Saved',PROMPTS)
    if args.dry_run:
        return
    key=os.environ.get('GROQ_API_KEY','')
    if not key:
        raise SystemExit('Set GROQ_API_KEY in your environment. Do not paste it into the script.')
    prior.setdefault(args.phase,{})
    for c in choices:
        if c['id'] in prior[args.phase]:
            print('Already generated; skip',c['id'])
            continue
        print('Generating',args.phase,c['id'],flush=True)
        result=call_model(calls[c['id']],key)
        result['word_count']=wc(result['text'])
        result['word_count_review_needed']=not 450 <= result['word_count'] <= 750
        result['human_review']='PENDING — not automatically passed'
        prior[args.phase][c['id']]=result
        OUT.write_text(json.dumps(prior,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
        print(result['word_count'],'words,',result['seconds'],'s')
    print('Results saved:', OUT)

if __name__=='__main__':
    main()
