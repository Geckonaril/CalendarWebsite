namespace Takvim.Web.Services;

public static class DisplayName
{
    /// <summary>Adın baş harfleri; resim yerine gösterilir.</summary>
    public static string GetInitials(string name) => string.Concat(name
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2)
        .Select(x => char.ToUpper(x[0])));
}
