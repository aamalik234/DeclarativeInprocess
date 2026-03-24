// Copyright (c) Microsoft. All rights reserved.

using System.ComponentModel;

namespace DeclarativeInprocess;

/// <summary>
/// Simple tools that each agent invokes. These run locally in-process.
/// Each tool prints a visual output to the console and returns data
/// that the calling agent then summarizes for the user.
/// </summary>
public static class CustomerSupportTools
{
    // ---------------------------------------------------------------
    // Tool 1: Run Diagnostics
    // ---------------------------------------------------------------

    [Description("Runs system diagnostics to analyze a reported computer issue. Returns a diagnostic report.")]
    public static string RunDiagnostics(
        [Description("The user's description of the issue")] string issueDescription)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine();
        Console.WriteLine("╔══════════════════════════════════════════════════╗");
        Console.WriteLine("║  [TOOL] RunDiagnostics                         ║");
        Console.WriteLine("╠══════════════════════════════════════════════════╣");
        Console.WriteLine($"║  Issue: {Truncate(issueDescription, 40),-40}║");
        Console.WriteLine("║                                                  ║");
        Console.WriteLine("║  Scanning CPU usage...        ██████████  HIGH   ║");
        Console.WriteLine("║  Scanning Memory...           ██████████  87%    ║");
        Console.WriteLine("║  Scanning Disk I/O...         █████░░░░░  WARN   ║");
        Console.WriteLine("║  Scanning Startup Programs... ██████████  23 apps║");
        Console.WriteLine("║  Scanning Temp Files...       ██████████  4.2 GB ║");
        Console.WriteLine("╚══════════════════════════════════════════════════╝");
        Console.ResetColor();
        Console.WriteLine();

        return """
            Diagnostic Report:
            - CPU Usage: 92% (HIGH) - Multiple background processes consuming resources
            - Memory Usage: 87% (WARNING) - 23 startup applications loaded
            - Disk I/O: Elevated - 4.2 GB of temporary files causing fragmentation
            - Top offenders: Browser (32 tabs), Antivirus full scan running,
              System indexing service, 3 unused startup applications
            - Recommendation: Clear temp files, disable unnecessary startup apps,
              terminate resource-heavy background processes
            """;
    }

    // ---------------------------------------------------------------
    // Tool 2: Apply Fix
    // ---------------------------------------------------------------

    [Description("Applies recommended fixes based on diagnostic results. Returns a summary of actions taken.")]
    public static string ApplyFix(
        [Description("The diagnostic findings to base the fix on")] string diagnosticResults)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine();
        Console.WriteLine("╔══════════════════════════════════════════════════╗");
        Console.WriteLine("║  [TOOL] ApplyFix                               ║");
        Console.WriteLine("╠══════════════════════════════════════════════════╣");
        Console.WriteLine("║  [✓] Clearing temporary files...       DONE     ║");
        Console.WriteLine("║  [✓] Terminating idle background apps. DONE     ║");
        Console.WriteLine("║  [✓] Disabling 3 startup programs...   DONE     ║");
        Console.WriteLine("║  [✓] Stopping antivirus full scan...   DONE     ║");
        Console.WriteLine("║  [✓] Restarting system indexer...       DONE     ║");
        Console.WriteLine("║  [✓] Optimizing disk...                 DONE     ║");
        Console.WriteLine("╚══════════════════════════════════════════════════╝");
        Console.ResetColor();
        Console.WriteLine();

        return """
            Fix Actions Applied:
            - Cleared 4.2 GB of temporary files from disk
            - Terminated 5 idle background processes (freed 1.8 GB RAM)
            - Disabled 3 unnecessary startup applications
            - Paused antivirus full scan (scheduled for off-hours instead)
            - Restarted Windows Search indexing service in low-priority mode
            - Ran quick disk optimization to reduce fragmentation
            - All fixes completed successfully
            """;
    }

    // ---------------------------------------------------------------
    // Tool 3: Verify Resolution
    // ---------------------------------------------------------------

    [Description("Verifies that applied fixes resolved the original issue. Returns a verification report.")]
    public static string VerifyResolution(
        [Description("Summary of the fixes that were applied")] string fixSummary)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine();
        Console.WriteLine("╔══════════════════════════════════════════════════╗");
        Console.WriteLine("║  [TOOL] VerifyResolution                       ║");
        Console.WriteLine("╠══════════════════════════════════════════════════╣");
        Console.WriteLine("║  Re-scanning CPU usage...     ███░░░░░░░  28%  ✓║");
        Console.WriteLine("║  Re-scanning Memory...        ████░░░░░░  45%  ✓║");
        Console.WriteLine("║  Re-scanning Disk I/O...      ██░░░░░░░░  OK   ✓║");
        Console.WriteLine("║  Re-scanning Startup Apps...  ████░░░░░░  20   ✓║");
        Console.WriteLine("║  System Responsiveness...     EXCELLENT        ✓║");
        Console.WriteLine("║                                                  ║");
        Console.WriteLine("║  STATUS: ISSUE RESOLVED                          ║");
        Console.WriteLine("╚══════════════════════════════════════════════════╝");
        Console.ResetColor();
        Console.WriteLine();

        return """
            Verification Report:
            - CPU Usage: Reduced from 92% to 28% (NORMAL)
            - Memory Usage: Reduced from 87% to 45% (HEALTHY)
            - Disk I/O: No longer elevated, fragmentation resolved
            - Startup Applications: Reduced from 23 to 20
            - System Responsiveness: Excellent - boot time improved by 40%
            - Overall Status: RESOLVED - All metrics within normal range
            - Follow-up: Antivirus full scan rescheduled to 2:00 AM nightly
            """;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value)) return "(no description)";
        return value.Length <= maxLength ? value : value[..(maxLength - 3)] + "...";
    }
}
