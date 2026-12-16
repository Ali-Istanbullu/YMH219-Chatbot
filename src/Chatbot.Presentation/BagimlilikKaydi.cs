using Microsoft.Extensions.DependencyInjection;

namespace Chatbot.Presentation;

// Sunum katmani servisleri. Gorunumun (formun) kaydi WinForms'un Program.cs'inde yapilir.
public static class BagimlilikKaydi
{
    public static IServiceCollection SunumKatmaniniEkle(this IServiceCollection servisler)
    {
        servisler.AddSingleton<AnaSunucu>();
        return servisler;
    }
}
