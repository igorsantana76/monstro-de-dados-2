using System.Reflection;

namespace Game.Engine;

/// <summary>The version and commit stamped on every build: vX.Y.Z-commit5 or vX.Y.Z-qa-commit5.</summary>
public static class BuildStamp
{
    public static string Version { get; } = Read();

    private static string Read()
    {
        try
        {
            string? value = typeof(BuildStamp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            return string.IsNullOrWhiteSpace(value) ? "dev" : value;
        }
        catch (Exception) { return "dev"; }
    }
}
