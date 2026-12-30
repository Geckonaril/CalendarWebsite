using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace Takvim.Web.Infrastructure;

/// <summary>
/// JavaScript modüllerinin sürümlü adresleri (ui.js → ui.bv58ofs1vx.js).
///
/// Modüller birbirini sürümsüz adla çağırır; import map bu adları tarayıcıda
/// sürümlü adrese çevirir. Dosya değişince adresi de değiştiği için eski
/// dosyanın önbellekten gelmesi mümkün değildir.
/// </summary>
public static class ScriptModules
{
    public record Module(string Path, string Url);

    /// <summary>folder içindeki modüller, ör. "js/calendar/".</summary>
    public static List<Module> GetScriptModules(this HttpContext context, string folder)
    {
        var assets = context.GetEndpoint()?.Metadata.GetMetadata<ResourceAssetCollection>();

        return (assets ?? ResourceAssetCollection.Empty)
            .Select(asset => new Module(
                asset.Properties?.FirstOrDefault(p => p.Name == "label")?.Value ?? "",
                "/" + asset.Url))
            .Where(m => m.Path.StartsWith(folder) && m.Path.EndsWith(".js"))
            .Select(m => m with { Path = "/" + m.Path })
            .ToList();
    }

    public static string ToImportMap(this IEnumerable<Module> modules) =>
        JsonSerializer.Serialize(new
        {
            imports = modules.ToDictionary(m => m.Path, m => m.Url)
        });
}
