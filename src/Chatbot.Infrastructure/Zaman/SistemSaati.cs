using Chatbot.Application.Ortak;

namespace Chatbot.Infrastructure.Zaman;

internal sealed class SistemSaati : ISaat
{
    public DateTimeOffset Simdi => DateTimeOffset.Now;
}
