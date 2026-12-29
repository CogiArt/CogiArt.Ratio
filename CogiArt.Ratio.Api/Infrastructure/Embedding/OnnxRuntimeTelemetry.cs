// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// Sets ONNX Runtime's variable that switches its telemetry off. On Linux it is off with it as ONNX Runtime documents it (not
/// verified by Ratio with a capture): it has to be set before the runtime initialises, and on Unix .NET keeps its own copy of the
/// environment, so the C library is told as well. The Windows libraries of 1.31.0 do not read the variable; there the runtime
/// writes events to Windows event tracing.
/// </summary>
public static class OnnxRuntimeTelemetry
{
    public const string Variable = "ORT_DISABLE_TELEMETRY";
    public const string Disabled = "1";
    private const int Overwrite = 1;

    public static void Disable()
    {
        Environment.SetEnvironmentVariable(Variable, Disabled);
        if (!OperatingSystem.IsWindows() && SetUnixVariable(Variable, Disabled, Overwrite) != 0)
        {
            throw new InvalidOperationException("The telemetry of ONNX Runtime could not be switched off.");
        }
    }

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int SetUnixVariable(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, int overwrite);
}
