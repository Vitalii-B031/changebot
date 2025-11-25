using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public class RateCacheService: IHostedService, IDisposable
{
    private readonly ILogger<RateCacheService> _logger;
    private readonly CurrencyService _currencyService;
    private readonly ConcurrentDictionary<string, decimal> _cachedRates = new ConcurrentDictionary<string, decimal>();
    private Timer? _timer;
    private const int UpdateIntervalHours =3;

    public RateCacheService(ILogger<RateCacheService> logger, CurrencyService currencyService)
    {
        _logger = logger;
        _currencyService=currencyService;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Сервис кеширования курсов запущен.");
        _timer = new Timer(DoWork, null, TimeSpan.Zero, TimeSpan.FromHours(UpdateIntervalHours));
        return Task.CompletedTask;
    }
    private void DoWork(object? state)
    {
        _ = UpdateRatesAsync();
    }

    private async Task UpdateRatesAsync()
    {
        _logger.LogInformation("Начинаем обновление курсов валют");
        try
        {
            var newRates = await _currencyService.GetExchangeRatesAsync("RUB", new[]{"THB","USD"});
            if (newRates.Count > 0)
            {
                _cachedRates.Clear();
                foreach (var rate in newRates)
                {
                    _cachedRates.TryAdd(rate.Key, rate.Value);
                }
                _logger.LogInformation("Курсы валют успешно обновлены. Следующее обновление через {Internal} часа(ов)", UpdateIntervalHours);
            }
            else
            {
                _logger.LogWarning("Не удалось получить новые курсы валю. Кэш не обновлен.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при обновлении курсов валют.");
        }
    }
    public decimal GetRate(string currencyCode)
    {
        if (_cachedRates.TryGetValue(currencyCode, out decimal rate))
        {
            return rate;
        }
        _logger.LogWarning("Курс для валюты {CurrencyCode} не найден в кеше. Вщзвращаем 0.", currencyCode);
        return 0m;
    }
     public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Сервис кеширования курсов остановлен.");
        _timer?.Change(Timeout.Infinite, 0); // Отключаем таймер
        return Task.CompletedTask;
    }
    public void Dispose()
    {
         _timer?.Dispose();
    }
}