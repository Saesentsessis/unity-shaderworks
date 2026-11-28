#!/usr/bin/env bash
# Runs the matcher benchmark player (already installed) on one phone, up to ROUNDS times; prints the [DeviceMatch] lines.
# Usage: ANDROID_SERIAL=<serial> [PKG=<application id>] [WORK=<dir>] dm_phone.sh <label> [rounds]
# Install the "both" player first (adb install -r Builds/DeviceMatching/Minimal_both.apk) and check that nothing covers it.
set -u
ADB="/c/Program Files/Unity/Hub/Editor/6000.7.0b4/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"
PKG=${PKG:-com.saesentsessis.devicematching}
S=${WORK:-$(cd "$(dirname "$0")" && pwd)/.work}; mkdir -p "$S"
LABEL=$1; ROUNDS=${2:-3}
ACTIVITY=$("$ADB" shell cmd package resolve-activity --brief -c android.intent.category.LAUNCHER "$PKG" | tail -n 1 | tr -d '\r')
for round in $(seq 1 $ROUNDS); do
	"$ADB" shell am force-stop "$PKG"
	"$ADB" logcat -c
	"$ADB" shell "am start -n $ACTIVITY -e unity '-fulumaMatcherBenchmark'" > /dev/null
	for i in $(seq 1 60); do
		sleep 1
		"$ADB" logcat -d -s Unity | grep -q "\[DeviceMatch\] done" && break
	done
	"$ADB" logcat -d -s Unity > "$S/dm_${LABEL}_r$round.log"
	"$ADB" shell am force-stop "$PKG"
	echo "== $LABEL round $round (${i} s)"
	grep "\[DeviceMatch\]" "$S/dm_${LABEL}_r$round.log" | sed 's/.*\[DeviceMatch\] //' | tr -d '\r'
done
