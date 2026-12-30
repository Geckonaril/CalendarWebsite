using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Takvim.Api.Infrastructure;

/// <summary>
/// Framework'ün ürettiği İngilizce doğrulama mesajlarının Türkçeleri. Alan
/// kurallarının mesajları (başlık zorunludur gibi) sözleşme sınıflarındadır.
/// </summary>
public static class TurkishValidation
{
    /// <summary>Adres satırından okunan değerlerin tür hataları.</summary>
    public static void UseTurkish(this DefaultModelBindingMessageProvider messages)
    {
        messages.SetAttemptedValueIsInvalidAccessor((value, _) => $"'{value}' geçerli bir değer değil.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"'{value}' geçerli bir değer değil.");
        messages.SetUnknownValueIsInvalidAccessor(_ => "Değer geçersiz.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Değer geçersiz.");
        messages.SetValueIsInvalidAccessor(value => $"'{value}' geçerli bir değer değil.");
        messages.SetValueMustBeANumberAccessor(_ => "Bu alan sayı olmalıdır.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "Bu alan sayı olmalıdır.");
        messages.SetValueMustNotBeNullAccessor(_ => "Bu alan boş bırakılamaz.");
        messages.SetMissingBindRequiredValueAccessor(name => $"{name} zorunludur.");
        messages.SetMissingKeyOrValueAccessor(() => "Bu alan zorunludur.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi boş olamaz.");
    }

    /// <summary>
    /// 400 yanıtını hazırlar. JSON okunamadığında ModelState'e .NET tür adları
    /// içeren teknik mesajlar yazılır; onların yerine alanın adı ve anlaşılır
    /// bir mesaj döner.
    /// </summary>
    public static IActionResult CreateResponse(ActionContext context)
    {
        // İstek gövdesi okunamadıysa diğer hatalar bunun sonucudur
        var bodyErrors = context.ModelState
            .Where(x => x.Value?.ValidationState == ModelValidationState.Invalid &&
                (x.Key == "" || x.Key.StartsWith('$')))
            .ToList();

        var problem = bodyErrors.Count == 0
            ? new ValidationProblemDetails(context.ModelState)
            : new ValidationProblemDetails(bodyErrors
                .DistinctBy(x => FieldName(x.Key))
                .ToDictionary(x => FieldName(x.Key), x => new[] { BodyMessage(x) }));

        problem.Status = StatusCodes.Status400BadRequest;
        problem.Title = "Gönderilen bilgilerde hata var.";

        return new BadRequestObjectResult(problem);
    }

    private static string BodyMessage(KeyValuePair<string, ModelStateEntry?> error) =>
        error.Key == "" ? error.Value!.Errors[0].ErrorMessage
            : FieldName(error.Key) == "" ? "Gönderilen veri geçerli bir JSON değil."
                : "Bu alanın biçimi geçersiz.";

    /// <summary>"$.startAtUtc" → "StartAtUtc", "$.reminders[0]" → "Reminders"</summary>
    private static string FieldName(string path)
    {
        var name = path.TrimStart('$', '.').Split('.', '[')[0];
        return name.Length == 0 ? "" : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
