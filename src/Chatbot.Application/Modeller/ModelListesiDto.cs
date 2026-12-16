namespace Chatbot.Application.Modeller;

// Secilebilecek modeller. Yedek = servisten alinamadi, bilinen modeller gosteriliyor (Uyari'da sebep).
public sealed record ModelListesiDto(IReadOnlyList<string> Modeller, string Varsayilan, string? Uyari);
