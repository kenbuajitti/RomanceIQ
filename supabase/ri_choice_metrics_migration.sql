-- RomanceIQ Stage 2: anonymous per-choice milestone counts, v1.
-- Non-destructive: does not modify the existing story_nodes cache or other games.
-- Only a service-role Edge Function may invoke the recorder; do NOT expose service keys in Unity.
BEGIN;

CREATE TABLE IF NOT EXISTS public.ri_gate_choice_counts (
  story_version text NOT NULL,
  gate_id text NOT NULL,
  choice_id text NOT NULL,
  selected_count bigint NOT NULL DEFAULT 0 CHECK (selected_count >= 0),
  continued_count bigint NOT NULL DEFAULT 0 CHECK (continued_count >= 0),
  PRIMARY KEY (story_version, gate_id, choice_id),
  CHECK (length(story_version) BETWEEN 1 AND 80),
  CHECK (length(gate_id) BETWEEN 1 AND 60),
  CHECK (length(choice_id) BETWEEN 1 AND 100)
);

-- A fresh random UUID for each actual player selection, not a device or user ID.
-- Used only to avoid double-counting retries and to link the selected/continued milestones.
CREATE TABLE IF NOT EXISTS public.ri_choice_receipts (
  event_id uuid PRIMARY KEY,
  story_version text NOT NULL,
  gate_id text NOT NULL,
  choice_id text NOT NULL,
  selected_at timestamptz NOT NULL DEFAULT now(),
  continued_at timestamptz,
  FOREIGN KEY (story_version, gate_id, choice_id)
    REFERENCES public.ri_gate_choice_counts (story_version, gate_id, choice_id)
);
CREATE INDEX IF NOT EXISTS ri_choice_receipts_selected_at_idx
  ON public.ri_choice_receipts (selected_at);

-- D1 choices from Canonical Decision Gates v2. Add future gates only after editorial review.
INSERT INTO public.ri_gate_choice_counts (story_version, gate_id, choice_id) VALUES
  ('canonical-v2', 'D1', 'canon_help_with_boundaries'),
  ('canonical-v2', 'D1', 'career_protect_time'),
  ('canonical-v2', 'D1', 'claire_work_together')
ON CONFLICT DO NOTHING;

ALTER TABLE public.ri_gate_choice_counts ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.ri_choice_receipts ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON TABLE public.ri_gate_choice_counts FROM PUBLIC, anon, authenticated;
REVOKE ALL ON TABLE public.ri_choice_receipts FROM PUBLIC, anon, authenticated;

-- PostgreSQL transaction makes receipt and tally increments atomic.
-- Return {ok:true,counted:false} for an exact retry rather than recording twice.
CREATE OR REPLACE FUNCTION public.ri_record_choice_milestone(
  p_event_id uuid,
  p_story_version text,
  p_gate_id text,
  p_choice_id text,
  p_action text
)
RETURNS jsonb
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = ''
AS $$
DECLARE
  v_affected integer := 0;
BEGIN
  IF p_event_id IS NULL OR p_story_version IS NULL OR p_gate_id IS NULL
      OR p_choice_id IS NULL OR p_action IS NULL OR p_action NOT IN ('selected','continued') THEN
    RAISE EXCEPTION 'invalid_milestone_arguments';
  END IF;

  -- Reject unknown or unseeded choices before either action.
  IF NOT EXISTS (
    SELECT 1 FROM public.ri_gate_choice_counts
    WHERE story_version = p_story_version AND gate_id = p_gate_id AND choice_id = p_choice_id
  ) THEN
    RAISE EXCEPTION 'unknown_story_gate_choice';
  END IF;

  IF p_action = 'selected' THEN
    INSERT INTO public.ri_choice_receipts (event_id,story_version,gate_id,choice_id)
    VALUES (p_event_id,p_story_version,p_gate_id,p_choice_id)
    ON CONFLICT (event_id) DO NOTHING;
    GET DIAGNOSTICS v_affected = ROW_COUNT;
    IF v_affected = 1 THEN
      UPDATE public.ri_gate_choice_counts SET selected_count = selected_count + 1
      WHERE story_version = p_story_version AND gate_id = p_gate_id AND choice_id = p_choice_id;
    ELSIF NOT EXISTS (
      SELECT 1 FROM public.ri_choice_receipts
      WHERE event_id = p_event_id AND story_version = p_story_version
        AND gate_id = p_gate_id AND choice_id = p_choice_id
    ) THEN
      RAISE EXCEPTION 'receipt_id_reused_for_another_choice';
    END IF;
  ELSE
    UPDATE public.ri_choice_receipts
    SET continued_at = now()
    WHERE event_id = p_event_id AND story_version = p_story_version
      AND gate_id = p_gate_id AND choice_id = p_choice_id
      AND continued_at IS NULL;
    GET DIAGNOSTICS v_affected = ROW_COUNT;
    IF v_affected = 1 THEN
      UPDATE public.ri_gate_choice_counts SET continued_count = continued_count + 1
      WHERE story_version = p_story_version AND gate_id = p_gate_id AND choice_id = p_choice_id;
    ELSIF NOT EXISTS (
      SELECT 1 FROM public.ri_choice_receipts
      WHERE event_id = p_event_id AND story_version = p_story_version
        AND gate_id = p_gate_id AND choice_id = p_choice_id
    ) THEN
      RAISE EXCEPTION 'no_matching_selection';
    END IF;
  END IF;

  RETURN pg_catalog.jsonb_build_object('ok',true,'counted',(v_affected = 1));
END;
$$;

REVOKE ALL ON FUNCTION public.ri_record_choice_milestone(uuid,text,text,text,text)
  FROM PUBLIC, anon, authenticated;
GRANT EXECUTE ON FUNCTION public.ri_record_choice_milestone(uuid,text,text,text,text)
  TO service_role;
COMMIT;

-- Admin-only viewing query (run in Supabase SQL Editor):
-- SELECT story_version,gate_id,choice_id,selected_count,continued_count,
--        ROUND(100.0*continued_count/NULLIF(selected_count,0),1) AS continued_pct
-- FROM public.ri_gate_choice_counts ORDER BY story_version,gate_id,choice_id;
--
-- Optional receipt retention cleanup: removing records older than 30 days limits
-- pseudonymous event data, but retries after removal can be counted again.
-- DELETE FROM public.ri_choice_receipts WHERE selected_at < now() - interval '30 days';
-- Prefer to schedule reviewed retention rather than run this blindly.
