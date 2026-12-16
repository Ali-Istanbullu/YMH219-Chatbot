using Chatbot.Application.Anahtar;

namespace Chatbot.UnitTests.Sahteler;

internal sealed class SahteAnahtarKasasi : IAnahtarKasasi
{
    public string? Anahtar { get; set; }

    public Task<string?> OkuAsync(CancellationToken iptal) => Task.FromResult(Anahtar);

    public Task KaydetAsync(string anahtar, CancellationToken iptal)
    {
        Anahtar = anahtar;
        return Task.CompletedTask;
    }
}
