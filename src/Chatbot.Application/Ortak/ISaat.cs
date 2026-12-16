namespace Chatbot.Application.Ortak;

// Simdiki zaman. Testlerde sabit bir saat verilebilsin diye arayuz.
public interface ISaat
{
    DateTimeOffset Simdi { get; }
}
