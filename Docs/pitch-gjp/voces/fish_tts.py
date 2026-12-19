"""Fish Audio helper for the GJ+ pitch voices.

Usage:
  python fish_tts.py voices [query]        # list popular Spanish voices
  python fish_tts.py say <voice_id> <out.mp3> "<text>"
  python fish_tts.py batch lines.json       # generate every line in the file

The API key is read from FISH_AUDIO_API_KEY or from %USERPROFILE%/.fishaudio/key.
It is never printed.
"""
import json
import os
import sys
import urllib.parse
import urllib.request

API = "https://api.fish.audio"
TTS_MODEL = os.environ.get("FISH_TTS_MODEL", "s2.1-pro-free")


def api_key():
    key = os.environ.get("FISH_AUDIO_API_KEY")
    if not key:
        path = os.path.join(os.path.expanduser("~"), ".fishaudio", "key")
        if os.path.exists(path):
            with open(path, encoding="utf-8-sig") as f:
                key = f.read().strip()
    if not key:
        sys.exit("No Fish Audio key: set FISH_AUDIO_API_KEY or create ~/.fishaudio/key")
    return key


def request(method, path, body=None, headers=None):
    h = {"Authorization": "Bearer " + api_key()}
    h.update(headers or {})
    data = None
    if body is not None:
        data = json.dumps(body).encode("utf-8")
        h["Content-Type"] = "application/json"
    req = urllib.request.Request(API + path, data=data, headers=h, method=method)
    try:
        with urllib.request.urlopen(req, timeout=120) as r:
            return r.read()
    except urllib.error.HTTPError as e:
        sys.exit(f"HTTP {e.code}: {e.read()[:500].decode('utf-8', 'replace')}")


def voices(query=""):
    params = {"language": "es", "page_size": 30, "sort_by": "task_count"}
    if query:
        params["title"] = query
    data = json.loads(request("GET", "/model?" + urllib.parse.urlencode(params)))
    for m in data.get("items", []):
        print(f"{m.get('_id')}  | {m.get('title')} | uses={m.get('task_count')} | {', '.join(m.get('tags') or [])}")


def say(voice_id, out, text):
    body = {"text": text, "reference_id": voice_id, "format": "mp3", "mp3_bitrate": 192,
            "normalize": True, "latency": "normal"}
    audio = request("POST", "/v1/tts", body, {"model": TTS_MODEL})
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, "wb") as f:
        f.write(audio)
    print(f"ok  {out}  ({len(audio) // 1024} KB)")


def batch(path):
    with open(path, encoding="utf-8") as f:
        spec = json.load(f)
    base = os.path.dirname(os.path.abspath(path))
    for line in spec["lines"]:
        voice = spec["voices"][line["voice"]]
        say(voice, os.path.join(base, spec.get("out_dir", "es"), line["id"] + ".mp3"), line["text"])


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else ""
    if cmd == "voices":
        voices(sys.argv[2] if len(sys.argv) > 2 else "")
    elif cmd == "say" and len(sys.argv) == 5:
        say(sys.argv[2], sys.argv[3], sys.argv[4])
    elif cmd == "batch" and len(sys.argv) == 3:
        batch(sys.argv[2])
    else:
        print(__doc__)
