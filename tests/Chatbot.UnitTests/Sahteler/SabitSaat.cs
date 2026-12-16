using Chatbot.Application.Ortak;

namespace Chatbot.UnitTests.Sahteler;

internal sealed class SabitSaat : ISaat
{
    public DateTimeOffset Simdi { get; set; } = new(2026, 12, 16, 10, 0, 0, TimeSpan.FromHours(3));

    public void Ilerlet(TimeSpan sure) => Simdi += sure;
}
