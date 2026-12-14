namespace Maroon1.Persistence;

public interface ISqlScriptProvider
{
    IReadOnlyList<SqlScript> GetScripts();
}
