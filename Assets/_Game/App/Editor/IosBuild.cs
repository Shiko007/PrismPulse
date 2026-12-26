using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace PrismPulse.App.Editor
{
    /// <summary>Creates the Xcode projects. Used by build-ios.sh and build-sim.sh.</summary>
    public static class IosBuild
    {
        public static void Device() => Build(iOSSdkVersion.DeviceSDK, "Build/iOS");
        public static void Simulator() => Build(iOSSdkVersion.SimulatorSDK, "Build/iOS-sim");

        private static void Build(iOSSdkVersion sdk, string folder)
        {
            var before = PlayerSettings.iOS.sdkVersion;
            var architecture = PlayerSettings.iOS.simulatorSdkArchitecture;
            PlayerSettings.iOS.sdkVersion = sdk;
            PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { SceneSetup.ScenePath },
                    locationPathName = folder,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS
                });
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("iOS build: " + report.summary.result);
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = before;
                PlayerSettings.iOS.simulatorSdkArchitecture = architecture;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
