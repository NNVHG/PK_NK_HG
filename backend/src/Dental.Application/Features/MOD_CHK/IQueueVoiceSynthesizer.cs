namespace Dental.Application.Features.MOD_CHK;

public interface IQueueVoiceSynthesizer
{
    Task<byte[]?> SynthesizeAsync(string announcement, TimeSpan remaining, CancellationToken ct);
}
