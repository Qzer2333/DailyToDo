using System.IO;
using System.Reflection;

namespace DailyToDo.Services;

/// <summary>Extracts the embedded HTML/CSS/JS UI to a cache folder so WebView2 can load it.</summary>
public static class WebAssetExtractor
{
    private const string Prefix = "DailyToDo.Web.";

    public static string EnsureExtracted()
    {
        var dir = Path.Combine(Path.GetTempPath(), "DailyToDo", "web");
        var asm = Assembly.GetExecutingAssembly();
        var names = asm.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).ToList();
        if (names.Count == 0)
            throw new InvalidOperationException("Web UI assets are missing from the assembly.");

        Directory.CreateDirectory(dir);
        foreach (var name in names)
        {
            var relPart = name.Substring(Prefix.Length);
            var extIdx = relPart.LastIndexOf('.');
            var rel = extIdx > 0
                ? relPart.Substring(0, extIdx).Replace('.', '/') + relPart.Substring(extIdx)
                : relPart;
            var target = Path.Combine(dir, rel);
            using var stream = asm.GetManifestResourceStream(name);
            if (stream == null) continue;
            using var file = File.Create(target);
            stream.CopyTo(file);
        }
        return dir;
    }
}

