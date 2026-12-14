using System.Reflection;

namespace Maroon1.Persistence;

public sealed class EmbeddedSqlScriptProvider(Assembly? assembly = null) : ISqlScriptProvider
{
    public const string ResourcePrefix = "Maroon1.Persistence.Scripts.";

    private readonly Assembly _assembly = assembly ?? typeof(EmbeddedSqlScriptProvider).Assembly;

    public IReadOnlyList<SqlScript> GetScripts()
    {
        var names = _assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                        && n.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        var scripts = new List<SqlScript>(names.Length);
        foreach (var resourceName in names)
        {
            using var stream = _assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded SQL resource '{resourceName}' was not found.");
            using var reader = new StreamReader(stream);
            var fileName = resourceName[ResourcePrefix.Length..];
            scripts.Add(new SqlScript(fileName, reader.ReadToEnd()));
        }

        return scripts;
    }
}
