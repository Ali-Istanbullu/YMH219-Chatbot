using Chatbot.Domain.Sohbetler;

namespace Chatbot.Application.Llm;

// Modele giden istek: hangi model, botun rolu (bos olabilir) ve baglam (gecmis + yeni soru, en sondaki kullanicinin).
public sealed record LlmIstegi(string Model, string SistemTalimati, IReadOnlyList<Mesaj> Mesajlar);
