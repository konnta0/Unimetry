using System;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Entry points that an optional benchmark assembly registers when it is part of the build. The
    /// ActivitySource comparison needs System.Diagnostics.DiagnosticSource, which Unity does not ship,
    /// so it lives outside the default sample and plugs in here.
    /// </summary>
    public static class NativeCoreHooks
    {
        /// <summary>Runs the ActivitySource comparison and returns its report. Null when it is not built in.</summary>
        public static Func<string> ActivityScenarios { get; set; }
    }
}
