using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

public class CurrencyService
{
    private static readonly HttpClient client = new HttpClient();
    private string currencyApi;
    private const string ApiUrl = "https://api.currencyapi.com/v3/latest";

    public CurrencyService(string currencyApi)
    {
        this.currencyApi = currencyApi;
    }

    public async Task<Dictionary<string, decimal>> GetExchangeRatesAsync(string baseCurrency, string[] targetCurrencies)
    {
        var ratesDictionary = new Dictionary<string, decimal>();
        try
        {   string targetCurrenciesString = string.Join("%2C", targetCurrencies);

            string requestUrl = $"{ApiUrl}?apikey={this.currencyApi}&currencies={targetCurrenciesString}&base_currency={baseCurrency}";
            HttpResponseMessage response = await client.GetAsync(requestUrl);
            response.EnsureSuccessStatusCode();
            string responseBody = await response.Content.ReadAsStringAsync();

            using (JsonDocument doc = JsonDocument.Parse(responseBody))
            {
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("data", out JsonElement data))
                {
                    foreach (var currency in targetCurrencies)
                    {
                        if (data.TryGetProperty(currency, out JsonElement currencyData) &&
                         currencyData.TryGetProperty("value", out JsonElement valueElement))
                        {
                            if (valueElement.ValueKind == JsonValueKind.Number)
                            {
                                ratesDictionary[currency] = valueElement.GetDecimal();
                            }
                        }
                    }
                }
            }
        }
        catch (HttpProtocolException e)
        {
            Console.WriteLine( $"Ошибка при получении курса: {e.Message}");
        }
        catch (JsonException)
        {
            Console.WriteLine($"Ошибка при разборе курсов");
        }
        return ratesDictionary;
    }
}   