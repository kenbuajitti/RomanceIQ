-- RomanceIQ rewrite v1. SAFE/ADDITIVE: new ri2_* tables only. No DROP, DELETE or TRUNCATE.
-- Review before running in the Supabase SQL editor; then apply 02_seed_content.sql.
BEGIN;
CREATE TABLE IF NOT EXISTS public.ri2_story_versions (
  story_version text PRIMARY KEY,
  story_id text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CHECK (length(story_version) BETWEEN 5 AND 100)
);
CREATE TABLE IF NOT EXISTS public.ri2_story_nodes (
  story_version text NOT NULL REFERENCES public.ri2_story_versions(story_version),
  path_key text NOT NULL,
  chapter_number smallint NOT NULL CHECK(chapter_number BETWEEN 0 AND 16),
  d1_choice_id text,
  story_text text NOT NULL,
  content_sha256 char(64) NOT NULL,
  content_origin text NOT NULL CHECK(content_origin IN ('canonical','gpt6_authored','gpt6_generated')),
  was_prepopulated boolean NOT NULL DEFAULT false,
  release_status text NOT NULL DEFAULT 'draft' CHECK(release_status IN ('draft','approved')),
  route_memory jsonb NOT NULL DEFAULT '{}'::jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (story_version,path_key),
  CHECK (length(path_key) BETWEEN 1 AND 160),
  CHECK (length(story_text)>40)
);
CREATE TABLE IF NOT EXISTS public.ri2_choice_counts (
  story_version text NOT NULL REFERENCES public.ri2_story_versions(story_version),
  gate_id text NOT NULL,
  choice_id text NOT NULL,
  selected_count bigint NOT NULL DEFAULT 0 CHECK(selected_count>=0),
  continued_count bigint NOT NULL DEFAULT 0 CHECK(continued_count>=0),
  PRIMARY KEY(story_version,gate_id,choice_id)
);
CREATE TABLE IF NOT EXISTS public.ri2_milestone_counts (
  story_version text NOT NULL REFERENCES public.ri2_story_versions(story_version),
  metric_name text NOT NULL CHECK(metric_name IN (
    'story_started','chapter_1_completed','chapter_2_completed',
    'chapter_3_completed','d1_reached','chapter_4_completed',
    'chapter_5_completed','d2_reached')),
  event_count bigint NOT NULL DEFAULT 0 CHECK(event_count>=0),
  PRIMARY KEY(story_version,metric_name)
);

-- All app-level writes and reads go through an Edge Function with server-only credentials.
ALTER TABLE public.ri2_story_versions ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.ri2_story_nodes ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.ri2_choice_counts ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.ri2_milestone_counts ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON TABLE public.ri2_story_versions FROM PUBLIC,anon,authenticated;
REVOKE ALL ON TABLE public.ri2_story_nodes FROM PUBLIC,anon,authenticated;
REVOKE ALL ON TABLE public.ri2_choice_counts FROM PUBLIC,anon,authenticated;
REVOKE ALL ON TABLE public.ri2_milestone_counts FROM PUBLIC,anon,authenticated;

-- Aggregate only. This intentionally does NOT create any user/event ID or event history.
-- Counters are approximate: retries and replays can create duplicate observations.
CREATE OR REPLACE FUNCTION public.ri2_count_event(
  p_story_version text,
  p_kind text,
  p_metric_name text DEFAULT NULL,
  p_gate_id text DEFAULT NULL,
  p_choice_id text DEFAULT NULL
)
RETURNS boolean
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE affected integer;
BEGIN
  IF p_story_version IS NULL OR p_kind IS NULL THEN
    RAISE EXCEPTION 'missing arguments';
  END IF;
  IF p_kind='milestone' THEN
    UPDATE public.ri2_milestone_counts
      SET event_count=event_count+1
      WHERE story_version=p_story_version AND metric_name=p_metric_name;
  ELSIF p_kind='choice_selected' THEN
    UPDATE public.ri2_choice_counts
      SET selected_count=selected_count+1
      WHERE story_version=p_story_version AND gate_id=p_gate_id AND choice_id=p_choice_id;
  ELSIF p_kind='continued' THEN
    -- Guard against out-of-order or accidental continuation events.
    -- This does not guarantee perfect deduplication, since no IDs are stored.
    UPDATE public.ri2_choice_counts
      SET continued_count=continued_count+1
      WHERE story_version=p_story_version AND gate_id=p_gate_id
        AND choice_id=p_choice_id AND continued_count<selected_count;
  ELSE
    RAISE EXCEPTION 'invalid event kind';
  END IF;
  GET DIAGNOSTICS affected=ROW_COUNT;
  RETURN affected=1;
END;
$$;
REVOKE ALL ON FUNCTION public.ri2_count_event(text,text,text,text,text)
  FROM PUBLIC,anon,authenticated;
GRANT EXECUTE ON FUNCTION public.ri2_count_event(text,text,text,text,text)
  TO service_role;
COMMIT;
