using System;
using System.IO;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Runs <see cref="NativeCoreBench"/> once when a built player starts, then quits.
    /// </summary>
    public sealed class NativeCorePlayerBench : MonoBehaviour
    {
        private void Start()
        {
            var path = Path.Combine(Application.persistentDataPath, "native-core-bench.txt");
            var arguments = Environment.GetCommandLineArgs();
            for (var index = 0; index < arguments.Length - 1; index++)
            {
                if (arguments[index] == "--bench-out")
                {
                    path = arguments[index + 1];
                }
            }

            var modeIndex = Array.IndexOf(arguments, "--bench-mode");
            if (modeIndex >= 0 && modeIndex + 1 < arguments.Length && arguments[modeIndex + 1] == "otlp-protobuf")
            {
                var endpointIndex = Array.IndexOf(arguments, "--otlp-endpoint");
                if (endpointIndex < 0 || endpointIndex + 1 >= arguments.Length)
                    throw new ArgumentException("--otlp-endpoint is required for the HTTP smoke.");
                StartCoroutine(OtlpProtocolPlayerScenarios.Run(arguments[endpointIndex + 1], path));
                return;
            }

            try
            {
                var text = Run();
                File.WriteAllText(path, text);
                Debug.Log(text);
                Application.Quit(0);
            }
            catch (Exception exception)
            {
                File.WriteAllText(path, exception.ToString());
                Debug.LogException(exception);
                Application.Quit(1);
            }
        }

        private static string Run()
        {
            if (NativeCoreProbe.Version() != NativeCoreProbe.AbiVersion)
            {
                throw new InvalidOperationException("Unexpected native ABI " + NativeCoreProbe.Version());
            }

            if (NativeCoreProbe.Init() != NativeCoreProbe.Ok)
            {
                throw new InvalidOperationException("Native init failed.");
            }

            if (NativeCoreProbe.RegisterCounter("game.match.started", out var counterId) != NativeCoreProbe.Ok)
            {
                throw new InvalidOperationException("Counter registration failed.");
            }

            if (NativeCoreProbe.RegisterSpan("match.load", out var spanId) != NativeCoreProbe.Ok)
            {
                throw new InvalidOperationException("Span registration failed.");
            }

            var mode = "all";
            var arguments = Environment.GetCommandLineArgs();
            for (var index = 0; index < arguments.Length - 1; index++)
            {
                if (arguments[index] == "--bench-mode")
                {
                    mode = arguments[index + 1];
                }
            }

            if (mode == "scenarios")
            {
                return NativeCoreScenarios.Measure(counterId, spanId);
            }

            if (mode == "managed")
            {
                return NativeCoreManagedScenarios.Measure();
            }

            if (mode == "metric-handles")
            {
                return FixedMetricHandleScenarios.Measure();
            }

            if (mode == "activity")
            {
                if (NativeCoreHooks.ActivityScenarios == null)
                {
                    throw new InvalidOperationException("The ActivitySource scenarios are not in this build. Use native/core/bench/run-activity.sh.");
                }

                return NativeCoreHooks.ActivityScenarios();
            }

            if (mode == "phase2")
            {
                return NativeCorePhase2Scenarios.Measure();
            }

            if (mode == "phase5")
            {
                return NativeCorePhase5Scenarios.Measure();
            }

            if (mode == "memory")
            {
                return NativeCoreBench.Measure(counterId, spanId);
            }

            var phase1 = NativeCoreBench.Measure(counterId, spanId) + "\n" + NativeCoreScenarios.Measure(counterId, spanId);
            return phase1 + "\n" + NativeCorePhase2Scenarios.Measure() + "\n" + NativeCorePhase5Scenarios.Measure();
        }
    }
}
