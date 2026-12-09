"""One agent player: Claude (Messages API through the LiteLLM proxy, official SDK) with only the four stand tools
(look, play, note, finish) — the same handlers the MCP server `playtest` serves. No files, no shell, no web, no
CLAUDE.md: the system prompt is the persona from .claude/agents/playtest-<persona>.md and the player gets only its
session id. Used because `claude -p` child processes cannot sign in from this desktop session.

Old tool results (pictures included) are cleared server-side once the context grows (context editing); the player's
own notes are already on disk, so nothing is lost.

  python Tools/playtest/player.py --session round-1-novice --persona novice"""
import argparse
import json
import os
import sys
import time

import anthropic

sys.path.insert(0, os.path.dirname(__file__))
import mcp_server  # noqa: E402
import stand  # noqa: E402
from launch import persona_prompt  # noqa: E402

MODEL = "claude-opus-5-5"

TOOLS = [{"name": t["name"], "description": t["description"], "input_schema": t["inputSchema"]} for t in mcp_server.TOOLS]


def to_blocks(content):
    out = []
    for c in content:
        if c["type"] == "text":
            out.append({"type": "text", "text": c["text"]})
        elif c["type"] == "image":
            out.append({"type": "image", "source": {"type": "base64", "media_type": c["mimeType"], "data": c["data"]}})
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--session", required=True)
    ap.add_argument("--persona", required=True)
    ap.add_argument("--max-steps", type=int, default=1200)
    ap.add_argument("--effort", default="low")
    a = ap.parse_args()
    s = stand.session(a.session)
    system, _ = persona_prompt(a.persona)
    client = anthropic.Anthropic(base_url=os.environ["LITELLM_BASE_URL"].rstrip("/"), api_key=os.environ["LITELLM_API_KEY"],
                                 max_retries=6, timeout=600)
    msgs = [{"role": "user", "content": f"Твоя игровая сессия: {a.session}. Начинай."}]
    usage = {"input": 0, "output": 0, "cache_read": 0, "cache_write": 0, "requests": 0, "cleared": 0}
    log = open(os.path.join(s["dir"], "player_transcript.jsonl"), "a", encoding="utf-8")
    t0 = time.time()
    finished = False
    nudges = 0
    for step in range(a.max_steps):
        try:
            r = client.beta.messages.create(
                model=MODEL, max_tokens=16000, system=[{"type": "text", "text": system}], tools=TOOLS, messages=msgs,
                output_config={"effort": a.effort}, cache_control={"type": "ephemeral"},
                betas=["context-management-2025-06-27"],
                context_management={"edits": [{"type": "clear_tool_uses_20250919",
                                               "trigger": {"type": "input_tokens", "value": 90000},
                                               "keep": {"type": "tool_uses", "value": 8},
                                               "clear_at_least": {"type": "input_tokens", "value": 30000}}]})
        except anthropic.APIError as e:
            log.write(json.dumps({"error": str(e)[:500]}, ensure_ascii=False) + "\n")
            break
        u = r.usage
        usage["requests"] += 1
        usage["input"] += u.input_tokens or 0
        usage["output"] += u.output_tokens or 0
        usage["cache_read"] += u.cache_read_input_tokens or 0
        usage["cache_write"] += u.cache_creation_input_tokens or 0
        cm = getattr(r, "context_management", None)
        if cm and cm.applied_edits:
            usage["cleared"] += 1
        texts = [b.text for b in r.content if b.type == "text"]
        calls = [b for b in r.content if b.type == "tool_use"]
        log.write(json.dumps({"step": step, "stop": r.stop_reason, "text": texts,
                              "calls": [{"name": b.name, "input": b.input} for b in calls],
                              "in": u.input_tokens, "cache_read": u.cache_read_input_tokens, "out": u.output_tokens},
                             ensure_ascii=False) + "\n")
        log.flush()
        msgs.append({"role": "assistant", "content": r.content})
        if r.stop_reason == "refusal":
            break
        if not calls:
            if finished or nudges >= 3:
                break
            nudges += 1
            msgs.append({"role": "user", "content": "Продолжай игру через инструменты. Если игра сказала, что сессия окончена, вызови finish с отчётом."})
            continue
        results = []
        for b in calls:
            h = mcp_server.HANDLERS.get(b.name)
            try:
                content = to_blocks(h(dict(b.input, session=a.session))) if h else [{"type": "text", "text": "нет такого инструмента"}]
                results.append({"type": "tool_result", "tool_use_id": b.id, "content": content})
            except Exception as e:
                results.append({"type": "tool_result", "tool_use_id": b.id, "content": f"ошибка: {e}", "is_error": True})
            if b.name == "finish":
                finished = True
        msgs.append({"role": "user", "content": results})
        if finished and r.stop_reason != "tool_use":
            break
    usage["wall_s"] = round(time.time() - t0)
    usage["finished"] = finished
    # Opus 5.5 rates: $4 / $20 per MTok, cache writes x1.25, cache reads $0.20
    usage["cost_usd"] = round((usage["input"] * 4 + usage["cache_write"] * 5 + usage["cache_read"] * 0.2 + usage["output"] * 20) / 1e6, 2)
    with open(os.path.join(s["dir"], "player_usage.json"), "w") as f:
        json.dump(usage, f, indent=1)
    print(json.dumps(usage))


if __name__ == "__main__":
    main()
