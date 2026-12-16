namespace Chatbot.Domain.Sohbetler;

// Sohbetteki tek bir mesaj. Degismez (record): olusturulduktan sonra metni degistirilemez.
public sealed record Mesaj(MesajRolu Rol, string Metin, DateTimeOffset Zaman);
