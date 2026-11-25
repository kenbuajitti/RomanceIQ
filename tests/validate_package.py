from pathlib import Path
import hashlib,json
ROOT=Path(__file__).resolve().parents[1]
manifest=json.loads((ROOT/'story/manifest.json').read_text(encoding='utf-8'))
seed=(ROOT/'sql/02_seed_content.sql').read_text(encoding='utf-8')
assert len(manifest['nodes'])==7
for row in manifest['nodes']:
    path=ROOT/'story'/('opening_chapters_1_to_3.md' if row['chapter']==0 else f"{row['route']}/chapter_{row['chapter']}.md")
    data=path.read_bytes()
    assert hashlib.sha256(data).hexdigest()==row['sha256'],path
    assert row['path_key'] in seed
    assert row['sha256'] in seed
assert 'ON CONFLICT DO NOTHING' in seed
schema=(ROOT/'sql/01_create_schema.sql').read_text()
sql_statements = '\n'.join(line for line in schema.splitlines() if not line.lstrip().startswith('--')).upper()
assert not any(word in sql_statements for word in ['DROP TABLE','TRUNCATE','DELETE FROM'])
assert 'CREATE TABLE IF NOT EXISTS public.ri2_choice_counts' in schema
assert 'ENABLE ROW LEVEL SECURITY' in schema
print('PASS: 7 story nodes verified, safe additive schema, original approved texts and hashes preserved')
