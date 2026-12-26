using System.Threading.Channels;
using Dental.Application.Features.MOD_AUTH;
using Microsoft.Extensions.Hosting;

namespace Dental.Infrastructure.Services;

public sealed class PatientActivationDelivery(IPatientActivationSms sms, IPatientActivationProofs proofs, ILocalDevelopmentOtpAccess? developmentOtp = null)
    : BackgroundService, IPatientActivationDelivery
{
    private readonly Channel<ActivationDispatch> queue = Channel.CreateBounded<ActivationDispatch>(new BoundedChannelOptions(64) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    public bool IsConfigured => sms.IsConfigured || ShowDevelopmentCode;
    public bool ShowDevelopmentCode => developmentOtp?.IsAllowed == true && !sms.IsConfigured;
    public bool CanFallbackToDevelopmentCode => developmentOtp?.IsAllowed == true && sms.IsConfigured;
    public async Task<bool> TrySendDirectAsync(ActivationDispatch dispatch, CancellationToken ct)
    {
        if (!proofs.IsCurrent(dispatch.Phone, dispatch.ChallengeId)) return false;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            return await sms.SendAsync(dispatch.Phone, dispatch.Code, timeoutCts.Token);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }
    public bool Enqueue(ActivationDispatch dispatch) => queue.Writer.TryWrite(dispatch);
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in queue.Reader.ReadAllAsync(stoppingToken))
        {
            if (!proofs.IsCurrent(item.Phone, item.ChallengeId)) continue;
            try { if (!await sms.SendAsync(item.Phone, item.Code, stoppingToken)) proofs.Revoke(item.Phone, item.ChallengeId); }
            catch (Exception) when (!stoppingToken.IsCancellationRequested) { proofs.Revoke(item.Phone, item.ChallengeId); }
        }
    }
}
