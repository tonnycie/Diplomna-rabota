namespace Pero.Application.Email;

/// <summary>Готово за опашката писмо: вид, заглавие и двете тела.</summary>
public record EmailContent(string Kind, string Subject, string HtmlBody, string TextBody);
