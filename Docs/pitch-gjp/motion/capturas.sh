#!/usr/bin/env bash
# Snapshots each motion graphic near its end into revision/<name>.png and builds 4-up review sheets.
# FFmpeg: the winget install on Bryan's PC if present, otherwise whatever ffmpeg is on PATH.
B="${LOCALAPPDATA:-}/Microsoft/WinGet/Packages/Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe/ffmpeg-9.1-full_build/bin"
if [ -x "$B/ffmpeg.exe" ]; then
  FF="$B/ffmpeg.exe"; export HYPERFRAMES_FFMPEG_PATH="$FF" HYPERFRAMES_FFPROBE_PATH="$B/ffprobe.exe"
else
  FF="$(command -v ffmpeg)" || { echo "ffmpeg not found: install it and put it on PATH"; exit 1; }
fi
mkdir -p revision
LIST="${@:-mg01_titulo:3 mg02_reglas:6.5 mg02b_diferencial:4 mg03_traccion:6.5 mg04a_mercado:7.5 mg04b_posicion:7.5 mg05a_cascada:6.5 mg05b_publisher:6.5 mg06_presupuesto:6.5 mg07_roadmap:8.5 mg08_equipo:6.5 mg09a_tarjeta:7.5 mg09b_contacto:4.5}"
names=()
for f in $LIST; do
  n=${f%%:*}; t=${f##*:}
  out=$(timeout 300 npx -y hyperframes@0.10.46 snapshot $n.html --at $t 2>&1 | grep "frame-00" | sed 's/^ *//' | head -1)
  if [ -f "$out" ]; then cp "$out" "revision/$n.png"; names+=("$n"); else echo "FAIL $n"; fi
done
cd revision; k=1
for ((i=0; i<${#names[@]}; i+=4)); do
  set -- "${names[@]:i:4}"; ins=""; c=0
  for n in "$@"; do ins="$ins -i $n.png"; c=$((c+1)); done
  while [ $c -lt 4 ]; do ins="$ins -f lavfi -i color=c=gray:s=1920x1080:d=1"; c=$((c+1)); done
  "$FF" -y -loglevel error $ins -frames:v 1 -filter_complex "[0][1][2][3]xstack=inputs=4:layout=0_0|w0_0|0_h0|w0_h0,scale=1920:-1" hoja$k.jpg
  echo "hoja$k: $*"; k=$((k+1))
done
