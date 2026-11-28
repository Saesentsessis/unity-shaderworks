#!/usr/bin/env bash
# Release IL2CPP ARM64 Android players with and without each device filter matcher; prints their sizes.
# Usage: PROJECT=<unity project> SCENE=<scene path in it> [UNITY=<Unity.exe>] [WORK=<dir>] [JOBS="Minimal:none ..."] dm_sizes.sh
# Copy the benchmark sources into the project first (README.md). Backs up and restores the project's ProjectSettings.
set -u
HERE=$(cd "$(dirname "$0")" && pwd)
P=${PROJECT:?set PROJECT to the Unity project folder}; SCENE=${SCENE:?set SCENE, for example Assets/Scenes/Benchmark.unity}
U=${UNITY:-"/c/Program Files/Unity/Hub/Editor/6000.7.0b4/Editor/Unity.exe"}
S=${WORK:-$HERE/.work}; mkdir -p "$S"; W=$(cygpath -m "$S")
OUT=$P/Builds/DeviceMatching; mkdir -p "$OUT"
[ -f "$P/Temp/UnityLockfile" ] && { echo LOCKED; exit 1; }
rm -rf "$S/backup" && mkdir -p "$S/backup" && cp -r "$P/ProjectSettings" "$S/backup/"
for job in ${JOBS:-Minimal:none Minimal:wildcard Minimal:regex Minimal:both High:none High:wildcard High:regex}; do
	level=${job%%:*}; variant=${job##*:}
	"$U" -batchmode -nographics -projectPath "$(cygpath -m "$P")" -buildTarget Android \
		-executeMethod DeviceMatchingTools.BuildSizeVariantFromCommandLine -matcherVariant $variant -matcherStripping $level \
		-matcherScene "$SCENE" -matcherOut "$(cygpath -m "$OUT")/${level}_${variant}.apk" -logFile "$W/sizes_${level}_${variant}.log" > /dev/null
	echo "$level $variant exit $?"
	grep -h "error CS\|\[DeviceMatch\] size build" "$S/sizes_${level}_${variant}.log" | sort -u | head -5
	cp -r "$S/backup/ProjectSettings/." "$P/ProjectSettings/"
done
python -I "$(cygpath -w "$HERE/dm_apk_sizes.py")" "$(cygpath -w "$OUT")"
