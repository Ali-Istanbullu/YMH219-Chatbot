namespace Chatbot.UnitTests.Sahteler;

// Her test icin bos bir klasor; test bitince silinir.
internal sealed class GeciciKlasor : IDisposable
{
    public string Yol { get; } = Path.Combine(Path.GetTempPath(), "chatbot-test-" + Guid.NewGuid().ToString("N"));

    public GeciciKlasor() => Directory.CreateDirectory(Yol);

    public void Dispose()
    {
        if (Directory.Exists(Yol))
        {
            Directory.Delete(Yol, recursive: true);
        }
    }
}
