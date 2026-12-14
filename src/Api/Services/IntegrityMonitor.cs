using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;

namespace ZeroTrust.Api.Services;

/// <summary>
/// Arka planda belirli araliklarla (varsayilan 30 sn) tum kayitlari zincirle karsilastirir.
/// Kimse sayfayi acmasa da veri manipulasyonu tespit edilir ve denetim izine yazilir (FR04).
/// </summary>
public class IntegrityMonitor : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<IntegrityMonitor> _logger;
    private readonly TimeSpan _interval;

    public IntegrityMonitor(
        IServiceScopeFactory scopes,
        IConfiguration config,
        ILogger<IntegrityMonitor> logger)
    {
        _scopes = scopes;
        _logger = logger;
        _interval = TimeSpan.FromSeconds(Math.Max(5, config.GetValue("Monitor:IntervalSeconds", 30)));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // uygulama kapaniyor
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var integrity = scope.ServiceProvider.GetRequiredService<IntegrityService>();

            var kayitlar = await db.Kayitlar.AsNoTracking().ToListAsync(ct);
            if (kayitlar.Count == 0)
            {
                return;
            }

            var durumlar = await integrity.VerifyAllAsync(kayitlar);
            await integrity.RecordIncidentsAsync(kayitlar, durumlar, "sistem (arka plan)");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Zincir kapali olabilir; izleyici durmaz, bir sonraki turda tekrar dener
            _logger.LogWarning(ex, "Arka plan butunluk taramasi tamamlanamadi.");
        }
    }
}