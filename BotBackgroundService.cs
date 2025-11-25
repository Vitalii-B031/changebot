using System;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Types.Enums;


public class BotBackgroundService : IHostedService
{
    private readonly MessageHandler _messageHandler;
    private readonly TelegramBotClient _bot;
    private readonly ILogger<BotBackgroundService> _logger;

    public BotBackgroundService(ILogger<BotBackgroundService> logger,string token,  MessageHandler messageHandler)
    {
        if (string.IsNullOrEmpty(token))
        {
            throw new ArgumentNullException(nameof(token), "Бот токен имеет нулевое значение");
        }
        _logger = logger;
        _bot = new TelegramBotClient(token);
        _messageHandler = messageHandler;
    }
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Запускаем прием сообщений от Telegram...");

        await _bot.SetMyCommandsAsync(new[]
        {
            new BotCommand {Command = "start", Description = "Начать сначала / показать курсы"},
        }, cancellationToken: cancellationToken);

        _bot.StartReceiving(_messageHandler.HandleUpdateAsync, _messageHandler.HandleErrorAsync, new ReceiverOptions{AllowedUpdates = Array.Empty<UpdateType>()}, cancellationToken);
        return;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Останавливаем прием сообщений");
        return Task.CompletedTask;
    }
} 