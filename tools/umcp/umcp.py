#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
直连 unityMCP (mcp-for-unity) 的最小 Streamable HTTP 客户端。
用法:
  python umcp.py list                       # 列出工具
  python umcp.py schema <tool>              # 看某个工具的参数
  python umcp.py call <tool> '<json>'       # 调用工具
  python umcp.py call <tool> @file.json     # 从文件读参数
  python umcp.py instances                  # 列出 Unity 实例
"""
import json
import os
import sys
import tempfile
import urllib.request
import urllib.error

URL = os.environ.get("UMCP_URL", "http://127.0.0.1:8080/mcp")
# 会话 ID 放系统临时目录，不污染仓库
SESSION_FILE = os.path.join(tempfile.gettempdir(), "umcp_session_" + str(abs(hash(URL)) % 100000) + ".txt")
PROTOCOL = "2024-11-05"


def _post(payload, session_id=None, timeout=180):
    body = json.dumps(payload).encode("utf-8")
    headers = {
        "Content-Type": "application/json",
        "Accept": "application/json, text/event-stream",
    }
    if session_id:
        headers["Mcp-Session-Id"] = session_id
    req = urllib.request.Request(URL, data=body, headers=headers, method="POST")
    try:
        resp = urllib.request.urlopen(req, timeout=timeout)
    except urllib.error.HTTPError as e:
        raw = e.read().decode("utf-8", "replace")
        raise SystemExit("HTTP %s: %s" % (e.code, raw[:2000]))
    raw = resp.read().decode("utf-8", "replace")
    sid = resp.headers.get("Mcp-Session-Id")
    ctype = resp.headers.get("Content-Type", "")
    if "text/event-stream" in ctype:
        data = None
        for line in raw.splitlines():
            if line.startswith("data:"):
                chunk = line[5:].strip()
                if not chunk:
                    continue
                try:
                    obj = json.loads(chunk)
                except json.JSONDecodeError:
                    continue
                if isinstance(obj, dict) and ("result" in obj or "error" in obj):
                    data = obj
        if data is None:
            raise SystemExit("SSE 无可用数据: " + raw[:800])
        return data, sid
    try:
        return json.loads(raw), sid
    except json.JSONDecodeError:
        raise SystemExit("响应非 JSON: " + raw[:800])


def _load_session():
    try:
        with open(SESSION_FILE, "r", encoding="utf-8") as f:
            return f.read().strip() or None
    except OSError:
        return None


def _save_session(sid):
    if not sid:
        return
    with open(SESSION_FILE, "w", encoding="utf-8") as f:
        f.write(sid)


def _handshake():
    resp, sid = _post(
        {
            "jsonrpc": "2.0",
            "id": 1,
            "method": "initialize",
            "params": {
                "protocolVersion": PROTOCOL,
                "capabilities": {},
                "clientInfo": {"name": "workbuddy-direct", "version": "1.0"},
            },
        }
    )
    if "error" in resp:
        raise SystemExit("initialize 失败: " + json.dumps(resp["error"], ensure_ascii=False))
    _save_session(sid)
    # notifications/initialized
    try:
        _post({"jsonrpc": "2.0", "method": "notifications/initialized"}, sid)
    except SystemExit:
        pass
    return sid


def session():
    sid = _load_session()
    if sid:
        # 探活
        try:
            resp, _ = _post({"jsonrpc": "2.0", "id": 99, "method": "tools/list", "params": {}}, sid)
            if "result" in resp:
                return sid
        except SystemExit:
            pass
    return _handshake()


def rpc(method, params=None):
    sid = session()
    resp, _ = _post(
        {"jsonrpc": "2.0", "id": 2, "method": method, "params": params or {}}, sid
    )
    if "error" in resp:
        raise SystemExit("RPC 错误: " + json.dumps(resp["error"], ensure_ascii=False))
    return resp["result"]


def call(tool, args):
    return rpc("tools/call", {"name": tool, "arguments": args})


def _render(result):
    out = []
    for block in result.get("content", []):
        t = block.get("type")
        if t == "text":
            out.append(block.get("text", ""))
        elif t == "image":
            out.append("[image %s, %d bytes b64]" % (block.get("mimeType"), len(block.get("data", ""))))
        else:
            out.append("[%s] %s" % (t, json.dumps(block, ensure_ascii=False)[:400]))
    if result.get("isError"):
        out.insert(0, "!! isError=True")
    if "structuredContent" in result:
        out.append("structured: " + json.dumps(result["structuredContent"], ensure_ascii=False)[:2000])
    return "\n".join(out) if out else json.dumps(result, ensure_ascii=False)


def main():
    argv = sys.argv[1:]
    if not argv or argv[0] in ("-h", "--help", "help"):
        print(__doc__)
        return
    cmd = argv[0]

    if cmd == "list":
        tools = rpc("tools/list").get("tools", [])
        print("共 %d 个工具" % len(tools))
        for t in tools:
            desc = (t.get("description") or "").strip().splitlines()
            head = desc[0] if desc else ""
            print("  %-40s %s" % (t["name"], head[:100]))
        return

    if cmd == "schema":
        name = argv[1]
        tools = rpc("tools/list").get("tools", [])
        for t in tools:
            if t["name"] == name:
                print(json.dumps(t, ensure_ascii=False, indent=2))
                return
        raise SystemExit("找不到工具: " + name)

    if cmd == "instances":
        res = rpc("resources/read", {"uri": "mcpforunity://instances"})
        print(_render(res))
        return

    if cmd == "call":
        name = argv[1]
        raw = argv[2] if len(argv) > 2 else "{}"
        if raw.startswith("@"):
            with open(raw[1:], "r", encoding="utf-8") as f:
                args = json.load(f)
        else:
            args = json.loads(raw)
        print(_render(call(name, args)))
        return

    if cmd == "raw":
        method = argv[1]
        params = json.loads(argv[2]) if len(argv) > 2 else {}
        print(json.dumps(rpc(method, params), ensure_ascii=False, indent=2))
        return

    raise SystemExit("未知命令: " + cmd)


if __name__ == "__main__":
    main()
