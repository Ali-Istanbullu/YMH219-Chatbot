namespace Chatbot.Application.Sohbetler;

// Arayuze giden sohbet bilgileri (Domain nesneleri arayuze cikmaz).
public sealed record SohbetOzetiDto(Guid Id, string Baslik, DateTimeOffset GuncellemeZamani);

public sealed record MesajDto(bool KullaniciMi, string Metin, DateTimeOffset Zaman);

public sealed record SohbetDto(Guid Id, string Baslik, string SistemTalimati, string Model, IReadOnlyList<MesajDto> Mesajlar);
