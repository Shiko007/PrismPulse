#!/bin/zsh
# Builds the game for iPhone and iPad with Unity and Xcode. Usage: ./build-ios.sh [device id]
# With a device id it also installs and opens the game there. Close the project in the Unity Editor first.
# UNSIGNED=1 only checks that it compiles, without signing.
set -euo pipefail
cd "${0:A:h}"
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
unity=/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity
mkdir -p Build
$unity -batchmode -quit -projectPath "$PWD" -buildTarget iOS -executeMethod PrismPulse.App.Editor.IosBuild.Device -logFile Build/unity-ios.log \
  || { grep -E "error CS|Exception|Error building" Build/unity-ios.log | sort -u | head; exit 1; }
signing=(-allowProvisioningUpdates CODE_SIGN_STYLE=Automatic)
[[ -n ${UNSIGNED:-} ]] && signing=(CODE_SIGNING_ALLOWED=NO)
# CocoaPods adds a workspace when the Firebase plugins, which are not in git, are present.
project=(-project Build/iOS/Unity-iPhone.xcodeproj)
[[ -d Build/iOS/Unity-iPhone.xcworkspace ]] && project=(-workspace Build/iOS/Unity-iPhone.xcworkspace)
xcodebuild $project -scheme Unity-iPhone -configuration Release \
  -destination "generic/platform=iOS" -derivedDataPath Build/iOS-derived $signing build > Build/xcode-ios.log 2>&1 \
  || { grep "error:" Build/xcode-ios.log | sort -u | head; exit 1; }
app=Build/iOS-derived/Build/Products/Release-iphoneos/PrismPulse.app
du -sh $app
[[ -z ${1:-} ]] && exit
xcrun devicectl device install app --device $1 $app
xcrun devicectl device process launch --device $1 com.sandybytes.PrismPulse
