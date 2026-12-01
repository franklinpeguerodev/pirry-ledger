using System.Xml.Linq;

namespace PirryLedger.Core.Files.Tests;

public sealed class PruebasDeDependencias
{
    [Fact]
    public void FilesYBusinessSeConectanSoloPorContratos()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "pirry-ledger.slnx")))
            root = root.Parent ?? throw new InvalidOperationException("No se encontró la solución.");

        var source = Path.Combine(root.FullName, "Src");
        var files = Path.Combine(source, "Core", "PirryLedger.Core.Files");
        var business = Path.Combine(source, "Business");
        AssertBoundary(files, business);
        AssertBoundary(business, files);
    }

    private static void AssertBoundary(string module, string excludedModule)
    {
        var projects = Directory.GetFiles(module, "*.csproj", SearchOption.AllDirectories);
        Assert.NotEmpty(projects);
        foreach (var project in projects)
        {
            var pending = new Stack<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            pending.Push(project);
            while (pending.TryPop(out var path))
            {
                if (!visited.Add(path))
                    continue;

                var relative = Path.GetRelativePath(excludedModule, path);
                Assert.True(relative == ".." || relative.StartsWith($"..{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal), $"{project} alcanza {path}.");

                foreach (var item in XDocument.Load(path).Descendants("ProjectReference"))
                {
                    if (item.Attribute("Include") is not { } include)
                        continue;
                    var value = include.Value.Replace('\\', Path.DirectorySeparatorChar);
                    pending.Push(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, value)));
                }
            }
        }
    }
}
