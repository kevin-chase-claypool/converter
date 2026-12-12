using System.IO;
using System.Text.Json;

namespace ConverterV2.Tests;

internal static class FixturePaths
{
    public static string Directory =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures");

    public static string Svg(string fileName)
    {
        return Path.Combine(Directory, fileName);
    }

    public static JsonDocument ReadPythonBaseline()
    {
        return JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Directory, "python-svg-baseline.json")));
    }
}
