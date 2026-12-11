using System.Globalization;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using Dental.Application.Features.MOD_CHK;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Dental.Infrastructure.Features.MOD_CHK;

public sealed class ViettelQueueVoice(
    IHttpClientFactory clients,
    IConfiguration configuration,
    ILogger<ViettelQueueVoice>? logger = null) : IQueueVoiceSynthesizer, IDisposable
{
    public const string ClientName = nameof(ViettelQueueVoice);
    private const int MaxAudioBytes = 256 * 1024;
    private static readonly Uri ProviderEndpoint = new("https://viettelai.vn/tts/speech_synthesis");
    private static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(8);

    private readonly FixedWindowRateLimiter _providerLimit = new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = 60,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true
    });

    public async Task<byte[]?> SynthesizeAsync(string announcement, TimeSpan remaining, CancellationToken ct)
    {
        var token = configuration["ViettelTts:Token"]?.Trim();
        if (string.IsNullOrEmpty(token) || remaining <= TimeSpan.Zero)
            return null;

        using var lease = _providerLimit.AttemptAcquire();
        if (!lease.IsAcquired)
            return null;

        var voice = configuration["ViettelTts:Voice"]?.Trim();
        var speedText = configuration["ViettelTts:Speed"];
        var speed = double.TryParse(speedText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && parsed is >= 0.8 and <= 1.2 ? parsed : 0.95;
        var configuredTimeout = ResolveRequestTimeout(configuration);
        var effectiveTimeout = remaining < configuredTimeout ? remaining : configuredTimeout;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(effectiveTimeout);
        using var request = new HttpRequestMessage(HttpMethod.Post, ProviderEndpoint);
        request.Content = JsonContent.Create(new
        {
            text = announcement,
            voice = string.IsNullOrEmpty(voice) ? "hcm-diemmy" : voice,
            speed,
            tts_return_option = 3,
            token,
            without_filter = false
        });
        request.Headers.Accept.ParseAdd("*/*");

        try
        {
            using var client = clients.CreateClient(ClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger?.LogWarning("Viettel TTS failed with HTTP status {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            if (response.Content.Headers.ContentLength is < 4 or > MaxAudioBytes)
            {
                logger?.LogWarning("Viettel TTS returned unexpected Content-Length ({ContentLength}).", response.Content.Headers.ContentLength);
                return null;
            }

            await using var audio = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var result = new MemoryStream();
            var buffer = new byte[8192];

            while (true)
            {
                var count = await audio.ReadAsync(buffer, deadline.Token);
                if (count == 0)
                    break;
                if (result.Length + count > MaxAudioBytes)
                {
                    logger?.LogWarning("Viettel TTS response exceeded maximum audio size.");
                    return null;
                }
                result.Write(buffer, 0, count);
            }

            if (!LooksLikeMp3(result.GetBuffer().AsSpan(0, (int)result.Length)))
            {
                logger?.LogWarning("Viettel TTS returned non-MP3 payload (Length={Length}).", result.Length);
                return null;
            }

            return result.ToArray();
        }
        catch (HttpRequestException ex)
        {
            logger?.LogWarning("Viettel TTS HTTP error ({StatusCode}).", ex.StatusCode.HasValue ? (int)ex.StatusCode.Value : 0);
            return null;
        }
        catch (IOException ex)
        {
            logger?.LogWarning("Viettel TTS IO error ({ExceptionType}).", ex.GetType().Name);
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger?.LogWarning("Viettel TTS timed out after {TimeoutMs} ms.", (int)effectiveTimeout.TotalMilliseconds);
            return null;
        }
    }

    private static TimeSpan ResolveRequestTimeout(IConfiguration configuration)
    {
        var raw = configuration["ViettelTts:TimeoutSeconds"];
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds is >= 0.05 and <= 12
            ? TimeSpan.FromSeconds(seconds)
            : DefaultRequestTimeout;
    }

    private static bool LooksLikeMp3(ReadOnlySpan<byte> bytes)
        => (bytes.Length >= 10 && bytes.StartsWith("ID3"u8)) ||
            (bytes.Length >= 4 && bytes[0] == 0xff && (bytes[1] & 0xe0) == 0xe0);

    public void Dispose() => _providerLimit.Dispose();
}
