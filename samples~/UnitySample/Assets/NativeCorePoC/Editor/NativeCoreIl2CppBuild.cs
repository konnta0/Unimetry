using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.OSXStandalone;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unimetry.NativeCore.EditorTools
{
    /// <summary>
    /// Builds a macOS arm64 IL2CPP player that runs <see cref="NativeCorePlayerBench"/> and quits.
    /// </summary>
    public static class NativeCoreIl2CppBuild
    {
        private const string ReleaseOutputDirectory = "/tmp/unimetry-il2cpp";
        private const string DevelopmentOutputDirectory = "/tmp/unimetry-il2cpp-dev";
        private const string DevelopmentFlag = "-nativeCoreDevelopment";

        /// <summary>
        /// Builds the player to <c>/tmp/unimetry-il2cpp/UnitySample.app</c>, or to
        /// <c>/tmp/unimetry-il2cpp-dev/UnitySample.app</c> as a Development player when the
        /// <c>-nativeCoreDevelopment</c> argument is present. The Development player keeps the
        /// IL2CPP Release compiler configuration so the Profiler can report managed allocations.
        /// Invoke with <c>-executeMethod Unimetry.NativeCore.EditorTools.NativeCoreIl2CppBuild.Build</c>.
        /// </summary>
        public static void Build()
        {
            var developmentPlayer = Array.IndexOf(Environment.GetCommandLineArgs(), DevelopmentFlag) >= 0;
            var outputDirectory = developmentPlayer ? DevelopmentOutputDirectory : ReleaseOutputDirectory;
            var group = BuildTargetGroup.Standalone;
            var backend = PlayerSettings.GetScriptingBackend(group);
            var compiler = PlayerSettings.GetIl2CppCompilerConfiguration(group);
            var architecture = UserBuildSettings.architecture;
            var development = EditorUserBuildSettings.development;
            try
            {
                PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetIl2CppCompilerConfiguration(group, Il2CppCompilerConfiguration.Release);
                UserBuildSettings.architecture = MacOSArchitecture.ARM64;
                EditorUserBuildSettings.development = developmentPlayer;

                var scenePath = "Assets/NativeCorePoC/Player/NativeCoreBench.unity";
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var bench = new GameObject("bench");
                bench.AddComponent<NativeCorePlayerBench>();
                EditorSceneManager.SaveScene(scene, scenePath);

                var output = Path.Combine(outputDirectory, "UnitySample.app");
                if (Directory.Exists(output))
                {
                    Directory.Delete(output, true);
                }

                Directory.CreateDirectory(outputDirectory);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { scenePath },
                    locationPathName = output,
                    target = BuildTarget.StandaloneOSX,
                    targetGroup = group,
                    options = developmentPlayer ? BuildOptions.Development : BuildOptions.None,
                });
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException("IL2CPP player build failed: " + report.summary.result);
                }

                Debug.Log("IL2CPP bench player: " + output);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(group, backend);
                PlayerSettings.SetIl2CppCompilerConfiguration(group, compiler);
                UserBuildSettings.architecture = architecture;
                EditorUserBuildSettings.development = development;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            // The batch Editor can keep running after the build, so end it explicitly.
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }
    }
}
