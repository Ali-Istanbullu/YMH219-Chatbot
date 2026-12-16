using System.Text.Json.Serialization;
using Chatbot.Application.Llm;
using Chatbot.Domain.Sohbetler;

namespace Chatbot.Infrastructure.Gemini;

// generateContent / streamGenerateContent istek govdesi (alan adlari Google API'sindeki gibi, camelCase).
//   { "systemInstruction": { "parts": [ { "text": "..." } ] },
//     "contents": [ { "role": "user" | "model", "parts": [ { "text": "..." } ] }, ... ] }
internal sealed record GeminiIstekGovdesi(
    [property: JsonPropertyName("systemInstruction")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    GeminiIcerik? SistemTalimati,
    [property: JsonPropertyName("contents")] IReadOnlyList<GeminiIcerik> Icerikler)
{
    public static GeminiIstekGovdesi Olustur(LlmIstegi istek) => new(
        string.IsNullOrWhiteSpace(istek.SistemTalimati) ? null : new GeminiIcerik(null, [new GeminiParca(istek.SistemTalimati)]),
        istek.Mesajlar.Select(m => new GeminiIcerik(m.Rol == MesajRolu.Kullanici ? "user" : "model", [new GeminiParca(m.Metin)]))
            .ToList());
}

internal sealed record GeminiIcerik(
    [property: JsonPropertyName("role")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Rol,
    [property: JsonPropertyName("parts")] IReadOnlyList<GeminiParca> Parcalar);

internal sealed record GeminiParca([property: JsonPropertyName("text")] string Metin);
