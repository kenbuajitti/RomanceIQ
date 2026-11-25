// Public, no-login Edge endpoint for minimal RomanceIQ analytics.
// Deploy with verify_jwt=false only for this function. Treat as ABUSE-PRONE public endpoint:
// add platform / gateway rate limiting before broad traffic. No credentials are sent by Unity.
// SUPABASE_SERVICE_ROLE_KEY is server-side only.
import { createClient } from 'npm:@supabase/supabase-js@2';

const supabaseUrl = Deno.env.get('SUPABASE_URL') || '';
const serviceKey = Deno.env.get('SUPABASE_SERVICE_ROLE_KEY') || '';
const db = createClient(supabaseUrl, serviceKey, {
  auth: { persistSession: false, autoRefreshToken: false },
});
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i;
const NAME = /^[a-zA-Z0-9_-]{1,100}$/;
// A public response deliberately has NO participant or story identifiers.
const cors: Record<string,string> = {
  'access-control-allow-origin': '*',
  'access-control-allow-methods': 'POST, OPTIONS',
  'access-control-allow-headers': 'content-type',
  'content-type': 'application/json',
  'cache-control': 'no-store',
};
function respond(status: number, body: Record<string,unknown>) {
  return new Response(JSON.stringify(body), {status, headers:cors});
}

Deno.serve(async (req: Request) => {
  if (req.method === 'OPTIONS') return new Response(null, {status:204, headers:cors});
  if (req.method !== 'POST') return respond(405,{ok:false,error:'method_not_allowed'});
  if (!serviceKey || !supabaseUrl) return respond(503,{ok:false,error:'not_configured'});
  if (Number(req.headers.get('content-length') || 0) > 1200)
    return respond(413,{ok:false,error:'body_too_large'});

  let body: Record<string,unknown>;
  try {
    const raw = await req.text();
    if (raw.length > 1200) return respond(413,{ok:false,error:'body_too_large'});
    body = JSON.parse(raw);
    if (!body || Array.isArray(body) || typeof body !== 'object') throw new Error('shape');
  } catch {
    return respond(400,{ok:false,error:'invalid_json'});
  }
  const {event_id, story_version, gate_id, choice_id, action} = body;
  if (typeof event_id !== 'string' || !UUID.test(event_id)
      || typeof story_version !== 'string' || !NAME.test(story_version)
      || typeof gate_id !== 'string' || !NAME.test(gate_id)
      || typeof choice_id !== 'string' || !NAME.test(choice_id)
      || !['selected','continued'].includes(String(action))) {
    return respond(400,{ok:false,error:'invalid_fields'});
  }
  try {
    const {data,error} = await db.rpc('ri_record_choice_milestone', {
      p_event_id: event_id,
      p_story_version: story_version,
      p_gate_id: gate_id,
      p_choice_id: choice_id,
      p_action: action,
    });
    if (error) {
      // No raw payload or request headers in logs; don't reveal DB internals to callers.
      console.warn('ri_milestone_db_error', error.code || 'unknown');
      return respond(400,{ok:false,error:'milestone_rejected'});
    }
    return respond(200,{ok:true,counted:Boolean(data?.counted)});
  } catch {
    return respond(503,{ok:false,error:'temporarily_unavailable'});
  }
});
