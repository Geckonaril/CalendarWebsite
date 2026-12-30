namespace Takvim.Web.Models;

/// <summary>RequestId, sorunun günlükte bulunmasını sağlar.</summary>
public record ErrorPage(string Title, string Message, string? RequestId = null);
