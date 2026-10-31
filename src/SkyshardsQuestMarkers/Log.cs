namespace SkyshardsQuestMarkers;

/// <summary>Console output with a consistent, grep-friendly prefix per severity.</summary>
internal static class Log
{
    public static void Step(string message) => Console.WriteLine($"\n== {message}");

    public static void Info(string message) => Console.WriteLine($"   {message}");

    public static void Ok(string message) => Console.WriteLine($"[OK] {message}");

    public static void Warn(string message) => Console.WriteLine($"[!!] {message}");

    public static void Error(string message) => Console.Error.WriteLine($"[KO] {message}");
}
