/*
===========================================================================================================================
Multi-agent orchestration: delegating heavy web search tasks from a conversational Main Agent to a stateless Web Researcher subagent.
Docs: https://christapauliina.github.io/AI-configuration/llm-configuration/configurations/06.advanced-orchestration

Test (try a 3-turn conversation to observe both schema savings and context isolation):
1. "Hi! Suggest 3 indoor activities for a rainy afternoon." -> No web search needed. Notice the low input token count (~150 tokens instead of ~4,200+ with HostedWebSearchTool attached).
2. "Check the actual weather in Helsinki today—do I even need indoor plans?" -> Main Agent delegates to the Web Researcher subagent, which absorbs the ~8,500-token web search in its own disposable context and returns only a short summary.
3. "Okay, give me a short 4-item clothing checklist for going outside in that weather." -> No web search needed. Notice that Main Agent input tokens stay low (~350-450 tokens) because raw search results never entered its conversation history.
If you want to compare the savings, try demo 06 with one agent having the HostedWebSearchTool attached to it. 

Note: As intended to showcase the flow, there is no error handling, logging, or any other production-ready features in this demo.
===========================================================================================================================
*/


using System.ComponentModel;
using AIConfiguration.Common;
using Microsoft.Extensions.AI;

IChatClient client = ClientFactory.CreateResponsesClient()
    .AsBuilder()
    .UseFunctionInvocation()
    .Build();

async Task<string> AskWebResearcherAsync([Description("A focused search query or question to look up on the web")] string query)
{
    //Configuring the Research agent and giving it the tool to search the internet
    ChatOptions researchOptions = new()
    {
        Instructions = """
            You are a focused web research subagent. Use web search to find accurate, up-to-date facts.
            Return ONLY 2-4 concise bullet points with the key facts and numbers. No intro or outro.
            """,
        Tools = [new HostedWebSearchTool()]
    };

    ChatResponse researchResponse = await client.GetResponseAsync(query, researchOptions);

    Console.WriteLine("\n  [Subagent: Web Researcher invoked]");
    ResponseExtension.PrintToolUsage(researchResponse);
    Console.WriteLine($"  Subagent tokens used: {researchResponse.Usage?.TotalTokenCount} (In: {researchResponse.Usage?.InputTokenCount}, Out: {researchResponse.Usage?.OutputTokenCount})");
    return researchResponse.Text;
}

// Creating the configuration for the Main agent, which can invoke the Research agent as a tool when needed.
ChatOptions mainOptions = new()
{
    Instructions = """
        Call the AskWebResearcher tool ONLY when the user asks for live, current, or real-time facts (such as today's weather, news, or current events).
        """,
    Tools = [
        AIFunctionFactory.Create(
            AskWebResearcherAsync,
            name: "AskWebResearcher",
            description: "Delegates live web lookups to a specialized research subagent and returns a concise factual summary.")
    ]
};


List<ChatMessage> history = [];
Console.WriteLine("11. Multi-Agent Orchestration (Main Assistant -> Web Researcher)");
Console.WriteLine("Enter a prompt or 'quit' to exit:\n");
while (true)
{
    Console.WriteLine("You:");
    string? prompt = Console.ReadLine();
    if (prompt == "quit")
        break;
    history.Add(new ChatMessage(ChatRole.User, prompt!));
    ChatResponse response = await client.GetResponseAsync(history, mainOptions);
    history.AddRange(response.Messages);
    Console.WriteLine($"\nAI: {response.Text}");
    ResponseExtension.PrintToolUsage(response);
    ResponseExtension.PrintTokenUsage(response);
}