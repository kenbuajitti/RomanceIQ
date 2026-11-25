-- Read-only. Run from SQL Editor after seeding.
SELECT story_version, count(*) AS approved_nodes,
       count(*) FILTER(WHERE was_prepopulated) AS prepopulated_nodes
FROM public.ri2_story_nodes WHERE story_version='lfn-rewrite-2026-11-25-v1'
GROUP BY story_version;

SELECT gate_id, choice_id, selected_count, continued_count,
       CASE WHEN selected_count=0 THEN NULL ELSE ROUND(100.0*continued_count/selected_count,1) END AS continued_pct
FROM public.ri2_choice_counts WHERE story_version='lfn-rewrite-2026-11-25-v1'
ORDER BY gate_id,choice_id;

SELECT metric_name,event_count FROM public.ri2_milestone_counts
WHERE story_version='lfn-rewrite-2026-11-25-v1' ORDER BY metric_name;

SELECT path_key,chapter_number,content_origin,was_prepopulated,release_status,substring(content_sha256,1,12) AS hash_prefix
FROM public.ri2_story_nodes WHERE story_version='lfn-rewrite-2026-11-25-v1' ORDER BY chapter_number,path_key;
