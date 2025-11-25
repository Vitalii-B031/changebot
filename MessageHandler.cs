using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent; 
using Telegram.Bot.Types.ReplyMarkups;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

public class MessageHandler
{
    private readonly ILogger<MessageHandler> _logger;
    private readonly ConcurrentDictionary<long, UserState> _userStates = new ConcurrentDictionary<long, UserState>();
    private readonly RateCacheService _rateCacheService;
    private readonly BotConfiguration _botConfiguration;


    public MessageHandler(
    ILogger<MessageHandler> logger,
    RateCacheService rateCacheService,
    BotConfiguration botConfiguration)
{
    _logger = logger;
    _rateCacheService = rateCacheService;
    _botConfiguration = botConfiguration;
}

public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
{
    _logger.LogInformation("Получено обновление типа: {UpdateType}", update.Type);
    if (update.Message is not { } message || message.Text is not { } messageText)
    {
        _logger.LogInformation("Получено не текстовое сообщение. Игнорируем.");
        return;
    }
    _logger.LogInformation("Сообщение: '{MessageText}' из чата {ChatId}", messageText, message.Chat.Id);
    long chatId = message.Chat.Id;

    if (messageText.StartsWith("/start"))
    {
        _userStates[chatId]= new UserState {Step = ConversationStep.None};

        decimal rubToThbRate = _rateCacheService.GetRate("THB");
        decimal thbToRubRate = 0;

        if (rubToThbRate > 0)
        {
            thbToRubRate = 1/rubToThbRate;
        }
        string ratesText;

        if (rubToThbRate > 0 && thbToRubRate > 0)
        {
            decimal displayRubToThb = rubToThbRate / RateCalculator.ProfitMargin;
            decimal displayThbToRub = thbToRubRate;
   
            ratesText = $"Текущий курс:\n" +
                        $"1 RUB → {Math.Round(displayRubToThb, 4)} THB\n" +
                        $"1 THB → {Math.Round(displayThbToRub, 4)} RUB\n\n";
        }
        else
        {
            ratesText = "Не удалось получить актуальные курсы. Попробуйте позже.\n\n";
        } 

            var replyKeyboardMarkup = new ReplyKeyboardMarkup(
                new KeyboardButton[][]
                {
                    new KeyboardButton[]{"RUB → THB", "THB → RUB"}
                })
            {
                ResizeKeyboard = true
            };
            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: ratesText + "Привет! Выбери направление обмена:",
                replyMarkup: replyKeyboardMarkup,
                cancellationToken: cancellationToken
            );
            return;
        }

        if (messageText == "RUB → THB")
        {
            var userState = _userStates.GetOrAdd(chatId,new UserState());
            userState.Step = ConversationStep.AwaitingAmount;
            userState.ExchangeDirection = "RUB → THB";

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: "Вы выбрали обмен RUB на THB. Введите сумму в RUB:",
                cancellationToken: cancellationToken
            );
            return;
        }

        if (messageText == "THB → RUB")
        {
            var userState = _userStates.GetOrAdd(chatId,new UserState());
            userState.Step = ConversationStep.AwaitingAmount;
            userState.ExchangeDirection = "THB → RUB";

            await botClient.SendTextMessageAsync(
                chatId: chatId,
                text: "Вы выбрали обмен THB на RUB. Введите сумму в THB:",
                cancellationToken: cancellationToken
            );
            return;
        }

        if (_userStates.TryGetValue(chatId, out var state) && state.Step != ConversationStep.None)
        {
            if (state.Step == ConversationStep.AwaitingAmount)
            {
                if (decimal.TryParse(messageText, out decimal amount) && amount > 0)
                {
                    decimal finalAmount = 0;
                    string resultText = "";

                    state.Amount = amount;
                    if (state.ExchangeDirection == "RUB → THB")
                    {
                        decimal rate = _rateCacheService.GetRate("THB");
                        if (rate > 0)
                        {
                            finalAmount = amount * rate / RateCalculator.ProfitMargin;
                            resultText = $"Вы получите: {Math.Round(finalAmount, 2)} THB.";
                        }
                        
                    }
                    else if (state.ExchangeDirection == "THB → RUB")
                    {
                        decimal rubToThbRate = _rateCacheService.GetRate("THB");
                        if (rubToThbRate > 0)
                        {
                            decimal thbToRubRate = 1/rubToThbRate;
                            finalAmount = amount * thbToRubRate;
                            resultText = $"Вы получите: {Math.Round(finalAmount, 2)} RUB.";
                        }
                            
                    }
                    if (finalAmount > 0)
                    {
                        state.Step = ConversationStep.AwaitingConfirmation;

                        var confirmationKeyboard = new ReplyKeyboardMarkup(new[]
                        {
                           new KeyboardButton ("✅ Меняю"),
                           new KeyboardButton("❌ Отмена")
                        }){ResizeKeyboard = true};

                        await botClient.SendTextMessageAsync(
                        chatId: chatId,
                        text: $"{resultText}\n\nПодтверждаете обмен?",
                        replyMarkup: confirmationKeyboard,
                        cancellationToken: cancellationToken);
                    }
                    else
                    {
                        _userStates.TryRemove(chatId, out _);
                        await botClient.SendTextMessageAsync(chatId: chatId, text: "Не удалось получить курс. Попробуйте позже.",
                        cancellationToken: cancellationToken);
                    }
                }
                else
                {
                    await botClient.SendTextMessageAsync(chatId: chatId, text: "Пожалуйста, введите корректную сумму.",
                    cancellationToken: cancellationToken);
                }
                return;
            }
            if (state.Step == ConversationStep.AwaitingConfirmation)
            {
                var user = update.Message.From;
                string userInfo = "Пользователь без имени"; // Запасной вариант, если user будет null
                long userId = 0;
    
                if (user != null)
                {
                    userInfo = user.Username != null ? $"@{user.Username}" : $"{user.FirstName} {user.LastName}";
                    userId = user.Id;
                }
   
                string direction = state.ExchangeDirection == "RUB → THB" ? "RUB на THB" : "THB на RUB";
   
                string adminMessage = $"Новая заявка на обмен!\n" +
                                    $"Пользователь: {userInfo} (ID: {userId})\n" +
                                    $"Направление: {direction}\n" +
                                    $"Сумма: {state.Amount}";
                
                await botClient.SendTextMessageAsync(
                    chatId: _botConfiguration.AdminChatId,
                    text: adminMessage,
                    cancellationToken: cancellationToken);
   
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: "Ваша заявка принята! Скоро с вами свяжутся для завершения обмена.",
                    replyMarkup: new ReplyKeyboardRemove(), // Убираем кастомную клавиатуру
                    cancellationToken: cancellationToken);
   
                _userStates.TryRemove(chatId, out _);
            }
            else if(messageText == "❌ Отмена")
            {
                // Сбрасываем состояние и возвращаем в начало
                _userStates.TryRemove(chatId, out _);
                await botClient.SendTextMessageAsync(
                    chatId: chatId,
                    text: "Заявка отменена. Вы можете начать заново.",
                    cancellationToken: cancellationToken);
                // Эмулируем /start, чтобы показать главное меню
                await HandleUpdateAsync(botClient, new Update { Message = new Message { Chat = new Chat { Id = chatId },
                    Text = "/start" } }, cancellationToken);
            }
            else
            {
                await botClient.SendTextMessageAsync(chatId: chatId, text: "Пожалуйста, выберите '✅ Меняю' или '❌ Отмена'.", cancellationToken: cancellationToken);
            }
            return;
        }
    


        _logger.LogInformation("Сообщение не обработанно, так как не подошло ни под одно условие: '{MessageText}'", messageText);
        await botClient.SendTextMessageAsync(
            chatId: chatId,
            text: "Извините, я не понял вашу команду или запрос. Используйте /start для запуска бота",
            cancellationToken: cancellationToken
        );
}
    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken
     cancellationToken)
    {
        _logger.LogError(exception, "Произошла критическая ошибка в Telegram Bot API.");
        return Task.CompletedTask;
    }
}