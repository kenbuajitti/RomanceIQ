-- READ ONLY: Run after testing in Unity Editor or a DEVELOPMENT_BUILD.
-- Expected: all selection and milestone totals remain 0 if no public readers
-- have been deliberately enabled for this version.
SELECT 'choices' AS category,
       COALESCE(SUM(selected_count),0) AS selected,
       COALESCE(SUM(continued_count),0) AS continued
FROM public.ri2_choice_counts
WHERE story_version='lfn-rewrite-2026-11-25-v1';

SELECT metric_name, event_count
FROM public.ri2_milestone_counts
WHERE story_version='lfn-rewrite-2026-11-25-v1'
ORDER BY metric_name;
