#!/bin/zsh
# Builds the game for the iOS Simulator with Unity and Xcode, then installs and opens it there.
# Usage: ./build-sim.sh [simulator id]. Without an id it only builds. Close the project in the Unity Editor first.
set -euo pipefail
cd "${0:A:h}"
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
unity=/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity
mkdir -p Build
$unity -batchmode -quit -projectPath "$PWD" -buildTarget iOS -executeMethod PrismPulse.App.Editor.IosBuild.Simulator -logFile Build/unity-sim.log \
  || { grep -E "error CS|Exception|Error building" Build/unity-sim.log | sort -u | head; exit 1; }
# CocoaPods adds a workspace when the Firebase plugins, which are not in git, are present.
project=(-project Build/iOS-sim/Unity-iPhone.xcodeproj)
[[ -d Build/iOS-sim/Unity-iPhone.xcworkspace ]] && project=(-workspace Build/iOS-sim/Unity-iPhone.xcworkspace)
xcodebuild $project -scheme Unity-iPhone -configuration Release -sdk iphonesimulator \
  -destination "generic/platform=iOS Simulator" -derivedDataPath Build/iOS-sim-derived ARCHS=arm64 CODE_SIGNING_ALLOWED=NO build > Build/xcode-sim.log 2>&1 \
  || { grep "error:" Build/xcode-sim.log | sort -u | head; exit 1; }
app=Build/iOS-sim-derived/Build/Products/Release-iphonesimulator/PrismPulse.app
du -sh $app
[[ -z ${1:-} ]] && exit
xcrun simctl boot $1 2>/dev/null || true
xcrun simctl bootstatus $1 -b > /dev/null
xcrun simctl install $1 $app
xcrun simctl launch $1 com.sandybytes.PrismPulse
