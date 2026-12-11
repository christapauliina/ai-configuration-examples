/*
===========================================================================================================================
Showcasing giving agent a simple custom tool for its use. 
Docs: https://christapauliina.github.io/AI-configuration/llm-configuration/configurations/04.agent-tools
 
Test: Ask the model about the weather in your location today. The model will call the custom tool GetWeather() to get the result.

Note: As intended to showcase the flow, there is no error handling, logging, or any other production-ready features in this demo.
===========================================================================================================================
*/

using AIConfiguration.Common;
using Microsoft.Extensions.AI;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;

// Enable automatic local tool execution.
// Unlike built-in cloud tools, custom tools run locally in our application—this automatically intercepts tool call requests from the model, executes our C# method, and sends the result back.
IChatClient client = ClientFactory.CreateResponsesClient()
    .AsBuilder()
    .UseFunctionInvocation()
    .Build();

//Create HttpClient for making requests to the Open-Meteo API. We will use this in our custom tool method GetWeatherAsync() to fetch current weather data for a given city.
using HttpClient http = new()
{
    Timeout = TimeSpan.FromSeconds(10)
};

// Giving the tool to the model in ChatOptions so it knows it has access to GetWeather() tool.
ChatOptions options = new()
{
    Tools = [
        AIFunctionFactory.Create(
             GetWeatherAsync,
            name: "GetWeather",
            description: "Gets current weather (temperature, wind, precipitation and weather condition) for a given city.")
    ]
};

List<ChatMessage> history = [];

Console.WriteLine("07. Model with Custom Tool");
Console.WriteLine("Enter a prompt or 'quit' to exit:\n");

while (true)
{
    Console.WriteLine("You:");
    string? prompt = Console.ReadLine();

    if (prompt == "quit")
        break;

    history.Add(new ChatMessage(ChatRole.User, prompt!));

    ChatResponse response = await client.GetResponseAsync(history, options);

    history.AddRange(response.Messages);

    Console.WriteLine($"\nAI: {response.Text}");

    ResponseExtension.PrintToolUsage(response); 

    ResponseExtension.PrintTokenUsage(response);
}

// Custom tool method that fetches current weather data for a city from the free Open-Meteo API (no API key required).
async Task<string> GetWeatherAsync(
    [Description("City name, e.g. Helsinki or Tampere")] string city)
{
    string geoUrl = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1";
    using JsonDocument geoDoc = JsonDocument.Parse(await http.GetStringAsync(geoUrl));
    if (!geoDoc.RootElement.TryGetProperty("results", out JsonElement results) || results.GetArrayLength() == 0)
        return $"City '{city}' not found.";
    double lat = results[0].GetProperty("latitude").GetDouble();
    double lon = results[0].GetProperty("longitude").GetDouble();
    // Use InvariantCulture so decimal coordinates use dots (60.17) regardless of the local OS locale.
    string latStr = lat.ToString(CultureInfo.InvariantCulture);
    string lonStr = lon.ToString(CultureInfo.InvariantCulture);
    string weatherUrl =
        $"https://api.open-meteo.com/v1/forecast?latitude={latStr}&longitude={lonStr}" +
        "&current=temperature_2m,wind_speed_10m,precipitation,weather_code&wind_speed_unit=ms";
    return await http.GetStringAsync(weatherUrl);
}