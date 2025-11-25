
using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public class BotConfiguration
{
    public string BotToken {get;set;} = string.Empty;
    public ApiKeys ApiKeys {get;set;} = new ApiKeys();
    public long AdminChatId {get;set;}
}
public class ApiKeys
{
    public string CurrencyApi {get;set;} = string.Empty;
}
internal class Program
{
    private static async Task Main()
    {
        var host = new HostBuilder()
        .ConfigureAppConfiguration((hostContext, config) =>
        {
            config.SetBasePath(Directory.GetCurrentDirectory());
            config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
            config.AddUserSecrets<Program>();
        })
        .ConfigureServices((hostContext, services) =>
        {
            services.AddSingleton(provider =>
            {
               var config = provider.GetRequiredService<IConfiguration>();
               var botConfig = new BotConfiguration();
               config.GetSection("BotConfiguration").Bind(botConfig);
               return botConfig;

            });

            services.AddSingleton(provider =>
            {
                var botConfig = provider.GetRequiredService<BotConfiguration>();
                if (string.IsNullOrEmpty(botConfig.ApiKeys.CurrencyApi))
                {
                    throw new InvalidOperationException("API ключ не настроен. Проверьте ваши скреты пользователя или appsettings.json");
                }
                return new CurrencyService(botConfig.ApiKeys.CurrencyApi);
            });
            services.AddSingleton<MessageHandler>();
            services.AddSingleton<RateCacheService>();
            services.AddHostedService<RateCacheService>(provider => provider.GetRequiredService<RateCacheService>());
            services.AddHostedService<BotBackgroundService>(provider=>
            {
               var botConfig = provider.GetRequiredService<BotConfiguration>();
               if (string.IsNullOrEmpty(botConfig.BotToken))
                {
                    throw new InvalidOperationException("Токен бота не настроен. Проверьте ваши скреты пользователя или appsettings.json");
                } 
                var logger = provider.GetRequiredService<ILogger<BotBackgroundService>>();
                var messageHandler = provider.GetRequiredService<MessageHandler>();
                return new BotBackgroundService(logger,botConfig.BotToken, messageHandler);
            });
        })
        .Build();
    await host.RunAsync();

        
        
    }
}