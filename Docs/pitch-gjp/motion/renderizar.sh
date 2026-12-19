#!/usr/bin/env bash
# Renders every motion graphic to renders/<name>.mp4 and joins them into renders/reel_motion.mp4.
set -u
# FFmpeg: the winget install on Bryan's PC if present, otherwise whatever ffmpeg is on PATH.
B="${LOCALAPPDATA:-}/Microsoft/WinGet/Packages/Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe/ffmpeg-9.1-full_build/bin"
if [ -x "$B/ffmpeg.exe" ]; then
  FF="$B/ffmpeg.exe"; export HYPERFRAMES_FFMPEG_PATH="$FF" HYPERFRAMES_FFPROBE_PATH="$B/ffprobe.exe"
else
  FF="$(command -v ffmpeg)" || { echo "ffmpeg not found: install it and put it on PATH"; exit 1; }
fi
mkdir -p renders
: > renders/lista.txt
for f in mg*.html; do
  n="${f%.html}"
  npx -y hyperframes@0.10.46 render --composition "$f" --output "renders/$n.mp4" --quality looks > "renders/$n.log" 2>&1 \
    && echo "ok $n" || echo "FAIL $n (ver renders/$n.log)"
  echo "file '$n.mp4'" >> renders/lista.txt
done
"$FF" -y -loglevel error -f concat -safe 0 -i renders/lista.txt -c copy renders/reel_motion.mp4 && echo "reel ok"
