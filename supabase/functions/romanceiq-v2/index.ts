import { createClient } from "npm:@supabase/supabase-js@2";

// Edge Function: romanceiq-v2. PUBLIC endpoint; no user account is required.
// Public callers NEVER receive the server-side service role key.
const VERSION = "lfn-rewrite-2026-11-25-v1";
const DB_URL = Deno.env.get("SUPABASE_URL") ?? "";
const SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "";
const supabase = DB_URL && SERVICE_ROLE_KEY
  ? createClient(DB_URL, SERVICE_ROLE_KEY, {auth: {persistSession: false}})
  : null;
const allowedOrigins = new Set((Deno.env.get("RI2_ALLOWED_ORIGINS") ?? "")
  .split(",").map(s => s.trim()).filter(Boolean));

function json(data: unknown, status: number, origin: string | null) {
  const headers: Record<string,string> = {
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "no-store",
    "Vary": "Origin",
  };
  if (origin && allowedOrigins.has(origin)) {
    headers["Access-Control-Allow-Origin"] = origin;
    headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
    headers["Access-Control-Allow-Headers"] = "Content-Type";
  }
  return new Response(JSON.stringify(data), {status, headers});
}
function bad(x: unknown): x is Record<string, unknown> {
  return typeof x !== "object" || x === null || Array.isArray(x);
}
function shortString(x: unknown, max=160): x is string {
  return typeof x === "string" && x.length > 0 && x.length <= max;
}
Deno.serve(async req => {
  const origin=req.headers.get("Origin");
  // Fail closed for browser requests until the developer configures the actual embed origin.
  if (origin && !allowedOrigins.has(origin)) return json({error:"origin_not_allowed"},403,null);
  if (req.method === "OPTIONS") {
    return new Response(null, {status:204,headers:{
      "Access-Control-Allow-Origin": origin ?? "",
      "Access-Control-Allow-Methods":"GET, POST, OPTIONS",
      "Access-Control-Allow-Headers":"Content-Type",
      "Access-Control-Max-Age":"300",
      "Vary":"Origin",
    }});
  }
  if (!supabase) return json({error:"server_not_configured"},503,origin);
  try {
    if(req.method==="GET") {
      const path=new URL(req.url).searchParams.get("path");
      if(!shortString(path)) return json({error:"invalid_path"},400,origin);
      const {data,error}=await supabase.from("ri2_story_nodes")
        .select("path_key,chapter_number,d1_choice_id,story_text,content_sha256,content_origin,was_prepopulated,route_memory")
        .eq("story_version",VERSION).eq("path_key",path).eq("release_status","approved")
        .maybeSingle();
      if(error) return json({error:"read_failed"},500,origin);
      if(!data) return json({error:"not_found"},404,origin);
      return json({version:VERSION,node:data},200,origin);
    }
    if(req.method==="POST") {
      const contentLength=Number(req.headers.get("content-length") ?? "0");
      if(contentLength>1200) return json({error:"payload_too_large"},413,origin);
      const raw=await req.text();
      if(raw.length>1200) return json({error:"payload_too_large"},413,origin);
      let p: unknown;
      try {p=JSON.parse(raw);} catch {return json({error:"bad_json"},400,origin);}
      if(bad(p)) return json({error:"bad_payload"},400,origin);
      const kind=p.kind;
      const metric_name=p.metric_name;
      const gate_id=p.gate_id;
      const choice_id=p.choice_id;
      if(kind==="milestone") {
        if(!shortString(metric_name,60)) return json({error:"invalid_milestone"},400,origin);
      } else if(kind==="choice_selected" || kind==="continued") {
        if(!shortString(gate_id,20) || !shortString(choice_id,100))
          return json({error:"invalid_choice"},400,origin);
      } else return json({error:"invalid_kind"},400,origin);
      // Anonymous callers cannot select arbitrary story versions or introduce new choices.
      const {data,error}=await supabase.rpc("ri2_count_event",{
        p_story_version:VERSION,p_kind:kind,
        p_metric_name:kind==="milestone"?metric_name:null,
        p_gate_id:kind==="milestone"?null:gate_id,
        p_choice_id:kind==="milestone"?null:choice_id
      });
      if(error) return json({error:"metric_failed"},500,origin);
      if(data!==true) return json({error:"metric_not_registered"},400,origin);
      return json({ok:true},200,origin);
    }
    return json({error:"method_not_allowed"},405,origin);
  } catch { return json({error:"unexpected_error"},500,origin); }
});
