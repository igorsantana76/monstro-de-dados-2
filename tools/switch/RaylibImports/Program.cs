using System.Reflection;
using System.Runtime.InteropServices;

// Lists the native methods Raylib-cs calls, so the Switch runner can resolve each one in dl_shim.
var assembly = Assembly.LoadFrom(args[0]);
foreach (Type type in assembly.GetTypes().OrderBy(t => t.FullName))
{
    foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
    {
        DllImportAttribute? import = method.GetCustomAttribute<DllImportAttribute>();
        if (import is null) continue;
        Console.WriteLine($"IMPORT\t{import.Value}\t{import.EntryPoint ?? method.Name}\t{type.FullName}\t{method.Name}");
    }
}
