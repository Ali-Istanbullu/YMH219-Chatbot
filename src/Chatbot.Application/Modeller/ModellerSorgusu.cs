using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Chatbot.Application.Modeller;

// Model listesi servisten alinir. Alinamazsa (internet yok, anahtar yok...) uygulama yine acilir: bilinen modeller
// gosterilir ve sebep uyari olarak doner (sohbet edilmeye calisilinca asil hata zaten gosterilecek).
public sealed record ModellerSorgusu : IRequest<ModelListesiDto>;

internal sealed class ModellerIsleyici(ILlmIstemcisi llm, ILogger<ModellerIsleyici> log)
    : IRequestHandler<ModellerSorgusu, ModelListesiDto>
{
    public async Task<ModelListesiDto> Handle(ModellerSorgusu sorgu, CancellationToken iptal)
    {
        try
        {
            IReadOnlyList<string> modeller = await llm.ModelleriGetirAsync(iptal);
            if (modeller.Count > 0)
            {
                return new ModelListesiDto(modeller, Varsayilan(modeller), null);
            }
            log.LogWarning("Servis bos model listesi dondurdu, yedek liste kullaniliyor");
        }
        catch (SohbetHatasi hata)
        {
            log.LogWarning(hata, "Model listesi alinamadi ({Tur}), yedek liste kullaniliyor", hata.Tur);
            return new ModelListesiDto(llm.YedekModeller, llm.VarsayilanModel, hata.Message);
        }
        return new ModelListesiDto(llm.YedekModeller, llm.VarsayilanModel, null);
    }

    // Varsayilan model listede yoksa (servis kaldirdiysa) ilk model.
    private string Varsayilan(IReadOnlyList<string> modeller) =>
        modeller.Contains(llm.VarsayilanModel) ? llm.VarsayilanModel : modeller[0];
}
