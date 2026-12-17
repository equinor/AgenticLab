using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AgenticLab.AiService.Application.Conversations;
using AgenticLab.AiService.Application.Flow;
using AgenticLab.AiService.Endpoints;
using AgenticLab.AiService.Startup;
using AgenticLab.Extensibility.Agents;
using Xunit;

namespace AgenticLab.AiService.Tests;

public sealed class FlowExecutionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AgentStreamingPreservesHistoryAndHonorsDisabledTools(bool disableTool)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var model = new FakeModel();
        var toolCalls = 0;
        var tool = AIFunctionFactory.Create(() => Interlocked.Increment(ref toolCalls), "Count");
        using var pipeline = model.AsBuilder()
            .Use(inner => new ToolFilteringChatClient(inner))
            .UseFunctionInvocation(configure: client => client.FunctionInvoker = FlowExecutionScope.InvokeFunctionAsync)
            .Use(inner => new CapturingChatClient(inner))
            .Build();
        var agent = new ChatClientAgent(pipeline, instructions: "Test", name: "Test", tools: [tool]);
        using var conversations = new ConversationStore(Options.Create(new ConversationStoreOptions()), TimeProvider.System);
        var session = await conversations.GetOrCreateAsync("integration", agent, timeout.Token);
        using var filter = ToolFilterScope.Begin(disableTool ? ["Count"] : []);

        var firstReply = new List<string>();
        await foreach (var update in agent.RunStreamingAsync("Count twice", session, cancellationToken: timeout.Token))
        {
            firstReply.Add(update.Text);
        }

        Assert.Equal("Done", string.Concat(firstReply));
        Assert.Equal(disableTool ? 0 : 2, toolCalls);
        Assert.Equal(2, model.Requests);
        Assert.All(model.RequestedTools, tools => Assert.Equal(!disableTool, tools.Contains("Count")));

        var continuedSession = await conversations.GetOrCreateAsync("integration", agent, timeout.Token);
        Assert.Same(session, continuedSession);
        var secondReply = new List<string>();
        await foreach (var update in agent.RunStreamingAsync("Follow-up", continuedSession, cancellationToken: timeout.Token))
        {
            secondReply.Add(update.Text);
        }

        Assert.Equal("Done", string.Concat(secondReply));
        Assert.Equal(3, model.Requests);
        Assert.Equal(disableTool ? 0 : 2, toolCalls);
        var history = model.RequestMessages[^1];
        Assert.Equal(new[] { "Count twice", "Follow-up" },
            history.Where(message => message.Role == ChatRole.User).Select(message => message.Text));
        Assert.Contains(history, message => message.Role == ChatRole.Assistant && message.Text == "Done");
    }

    [Fact]
    public async Task EveryBoundaryStopsRealExecutionAndNotifiesWhileAdvanceIsBlocked()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var session = new FlowSession("test", false, 0);
        session.SetBreakpoints(FlowSession.BreakpointKinds);
        using var model = new FakeModel();
        var toolCalls = 0;
        var tool = AIFunctionFactory.Create(() => Interlocked.Increment(ref toolCalls), "Count");
        using var pipeline = model.AsBuilder()
            .UseFunctionInvocation(configure: client => client.FunctionInvoker = FlowExecutionScope.InvokeFunctionAsync)
            .Use(inner => new CapturingChatClient(inner))
            .Build();
        var notices = Channel.CreateUnbounded<BreakpointNotice>();
        var run = ConsumeAsync(pipeline, tool, session, notices.Writer, timeout.Token);

        async Task ReleaseAsync(string kind, int expectedRequests, int expectedTools, string? expectedTool = null)
        {
            var notice = await notices.Reader.ReadAsync(timeout.Token);
            Assert.True(notice.Paused);
            Assert.Equal(kind, notice.Kind);
            Assert.Equal(expectedTool, notice.Tool);
            Assert.Equal(expectedRequests, model.Requests);
            Assert.Equal(expectedTools, Volatile.Read(ref toolCalls));
            Assert.False(run.IsCompleted);
            Assert.True(session.ReleaseBreakpoint(notice.Id, false));
            Assert.False((await notices.Reader.ReadAsync(timeout.Token)).Paused);
        }

        await ReleaseAsync("before-model", 0, 0);
        await ReleaseAsync("after-model", 1, 0);
        await ReleaseAsync("before-tool", 1, 0, "Count");
        await ReleaseAsync("after-tool", 1, 1, "Count");
        await ReleaseAsync("before-tool", 1, 1, "Count");
        await ReleaseAsync("after-tool", 1, 2, "Count");
        await ReleaseAsync("before-model", 1, 2);
        await ReleaseAsync("after-model", 2, 2);
        var updates = await run.WaitAsync(timeout.Token);
        Assert.Contains(updates.SelectMany(update => update.Contents), content => content is TextContent { Text: "Done" });
        Assert.Equal(2, model.Requests);
        Assert.Equal(2, toolCalls);
    }

    [Theory]
    [InlineData("before-model")]
    [InlineData("after-model")]
    [InlineData("before-tool")]
    [InlineData("after-tool")]
    public async Task StoppingAtBreakpointCompletesThePendingAdvance(string kind)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = new FlowSession("test", false, 0);
        session.SetBreakpoints([kind]);
        using var model = new FakeModel();
        using var pipeline = model.AsBuilder()
            .UseFunctionInvocation(configure: client => client.FunctionInvoker = FlowExecutionScope.InvokeFunctionAsync)
            .Use(inner => new CapturingChatClient(inner)).Build();
        var notices = Channel.CreateUnbounded<BreakpointNotice>();
        var run = ConsumeAsync(pipeline, AIFunctionFactory.Create(() => 1, "Count"), session, notices.Writer, timeout.Token);
        await notices.Reader.ReadAsync(timeout.Token);
        session.Stop();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(timeout.Token));
        Assert.Equal(kind == "before-model" ? 0 : 1, model.Requests);
    }

    [Fact]
    public async Task RunsWithNoBreakpointsDoNotProduceControlEvents()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = new FlowSession("test", false, 0);
        using var model = new FakeModel();
        using var pipeline = model.AsBuilder()
            .UseFunctionInvocation(configure: client => client.FunctionInvoker = FlowExecutionScope.InvokeFunctionAsync)
            .Use(inner => new CapturingChatClient(inner)).Build();
        var notices = Channel.CreateUnbounded<BreakpointNotice>();
        await ConsumeAsync(pipeline, AIFunctionFactory.Create(() => 1, "Count"), session, notices.Writer, timeout.Token);
        Assert.False(notices.Reader.TryRead(out _));
        Assert.Equal(2, model.Requests);
    }

    /// <summary>
    /// Each pause already shows the data its boundary holds, whether it is released into Auto or Manual.
    /// Tool-call steps mark the harness dispatching a request, so they follow the release of after-model.
    /// </summary>
    [Theory]
    [InlineData("resume")]
    [InlineData("next")]
    public async Task EachPauseAlreadyShowsTheDataItsBoundaryHolds(string release)
    {
        var run = await StreamAsync(
            request => request == 1 ? Calls(("one", "Count"), ("two", "Count")) : Done,
            FlowSession.BreakpointKinds, release);

        Assert.Equal(
        [
            "before-model: request 1 response 0 call 0 result 0",
            "after-model: request 1 response 1 call 0 result 0",
            "before-tool: request 1 response 1 call 2 result 0",
            "after-tool: request 1 response 1 call 2 result 1",
            "before-tool: request 1 response 1 call 2 result 1",
            "after-tool: request 1 response 1 call 2 result 2",
            "before-model: request 2 response 1 call 2 result 2",
            "after-model: request 2 response 2 call 2 result 2",
        ], run.Pauses);
        Assert.Equal([(1, "one", "1"), (1, "two", "2")], run.Results);
        Assert.Single(run.Steps("final"));
    }

    /// <summary>A result shown at a pause is the text the model then receives, also for a tool that returns nothing.</summary>
    [Theory]
    [InlineData("Ping", "Success: Function completed.")]
    [InlineData("Wrapped", "wrapped payload")]
    public async Task PausedToolResultIsWhatTheModelReceives(string tool, string expected)
    {
        var run = await StreamAsync(request => request == 1 ? Calls(("id", tool)) : Done, ["after-tool"]);

        Assert.Equal(["after-tool: request 1 response 1 call 1 result 1"], run.Pauses);
        Assert.Equal([(1, "id", expected)], run.Results);
        Assert.Contains($"\"result\": \"{expected}\"", run.Steps("llm-request").Last().GetProperty("data").GetString());
    }

    [Fact]
    public async Task ReusedWrapperIsShownOncePerInvocation()
    {
        var run = await StreamAsync(request => request == 1 ? Calls(("id", "Wrapped"), ("id", "Wrapped")) : Done,
            ["after-tool"]);

        Assert.Equal([(1, "id", "wrapped payload"), (1, "id", "wrapped payload")], run.Results);
        Assert.Equal(2, run.Pauses.Count);
    }

    [Fact]
    public async Task ManualBeforeToolDoesNotFlushThePreviousResult()
    {
        var run = await StreamAsync(request => request == 1 ? Calls(("a", "Count"), ("b", "Count")) : Done,
            ["before-tool"], "next");

        Assert.Equal([
            "before-tool: request 1 response 1 call 2 result 0",
            "before-tool: request 1 response 1 call 2 result 0",
        ], run.Pauses);
        Assert.Equal([(1, "a", "1"), (1, "b", "2")], run.Results);
        Assert.Single(run.Steps("final"));
    }

    /// <summary>
    /// Call ids come from the provider and may repeat within a response or across round-trips. Every result
    /// is still shown exactly once, whether it was sent at a pause or streamed by the SDK.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("after-tool")]
    [InlineData("before-tool")]
    public async Task RepeatedCallIdsStillShowEveryToolResultOnce(string breakpoint)
    {
        var run = await StreamAsync(request => request switch
        {
            1 => Calls(("same", "Count"), ("same", "Count")),
            2 => Calls(("same", "Count")),
            _ => Done,
        }, breakpoint.Length == 0 ? [] : [breakpoint]);

        Assert.Equal([(1, "same", "1"), (1, "same", "2"), (2, "same", "3")], run.Results);
        Assert.Single(run.Steps("final"));
    }

    private static ChatResponseUpdate Done => new(ChatRole.Assistant, "Done") { FinishReason = ChatFinishReason.Stop };

    private static ChatResponseUpdate Calls(params (string Id, string Tool)[] calls) =>
        new(ChatRole.Assistant, [.. calls.Select(call => new FunctionCallContent(call.Id, call.Tool))])
        {
            FinishReason = ChatFinishReason.ToolCalls,
        };

    // Runs a scripted agent through POST /chat/stream, releasing every pause with the given action, and
    // records which steps had been received when each pause was announced.
    private static async Task<StreamedRun> StreamAsync(
        Func<int, ChatResponseUpdate> script, IEnumerable<string> breakpoints, string release = "resume")
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Models:Provider"] = "OpenAI", ["OpenAI:ApiKey"] = "test-key", ["OpenAI:Model"] = "test-model",
        });
        builder.Services.AddHarnessTools().AddWorkspaceFeatures(builder.Configuration).AddVendorHarnesses()
            .AddDemoAgents(builder.Configuration).AddConversationMemory(builder.Configuration)
            .AddChatInputLimits(builder.Configuration).AddFlowTracing().AddDiscovery();
        builder.Services.AddSingleton<IAgentDefinition>(new ScriptedAgent(script));
        await using var app = builder.Build();
        app.MapChatEndpoints();
        await app.StartAsync(timeout.Token);
        using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(app.Urls)) };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/chat/stream")
        {
            Content = JsonContent.Create(new
            {
                message = "Go", agent = ScriptedAgent.AgentName, sessionId = "run", conversationId = "run", breakpoints,
            }),
        };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(timeout.Token));

        var steps = new List<JsonElement>();
        var pauses = new List<string>();
        var manual = false;
        while (await reader.ReadLineAsync(timeout.Token) is { } line)
        {
            if (!line.StartsWith("data: ", StringComparison.Ordinal))
            {
                continue;
            }

            using var document = JsonDocument.Parse(line["data: ".Length..]);
            var step = document.RootElement.Clone();
            if (step.GetProperty("kind").GetString() != "breakpoint")
            {
                steps.Add(step);
                if (manual && step.GetProperty("kind").GetString() is not ("final" or "error"))
                {
                    using var next = await client.PostAsJsonAsync("/chat/control",
                        new { sessionId = "run", action = "next" }, timeout.Token);
                    Assert.Equal(HttpStatusCode.NoContent, next.StatusCode);
                }
                continue;
            }

            using var notice = JsonDocument.Parse(step.GetProperty("data").GetString()!);
            if (!notice.RootElement.GetProperty("Paused").GetBoolean())
            {
                manual = notice.RootElement.GetProperty("Manual").GetBoolean();
                Assert.Equal(release == "next", manual);
                continue;
            }

            int Count(string kind) => steps.Count(seen => seen.GetProperty("kind").GetString() == kind);
            pauses.Add($"{step.GetProperty("detail").GetString()}: request {Count("llm-request")} response {Count("llm-response")} "
                + $"call {Count("tool-call")} result {Count("tool-result")}");
            using var released = await client.PostAsJsonAsync("/chat/control", new
            {
                sessionId = "run", action = release, breakpointId = notice.RootElement.GetProperty("Id").GetString(),
            }, timeout.Token);
            Assert.Equal(HttpStatusCode.NoContent, released.StatusCode);
        }

        return new StreamedRun(steps, pauses);
    }

    private sealed record StreamedRun(IReadOnlyList<JsonElement> All, IReadOnlyList<string> Pauses)
    {
        public IEnumerable<JsonElement> Steps(string kind) => All.Where(step => step.GetProperty("kind").GetString() == kind);
        public IEnumerable<(int Turn, string CallId, string Data)> Results => Steps("tool-result").Select(step =>
            (step.GetProperty("turn").GetInt32(), step.GetProperty("callId").GetString()!, step.GetProperty("data").GetString()!));
    }

    // A scripted agent, so a whole stream can be read without a provider. Ping returns nothing.
    private sealed class ScriptedAgent(Func<int, ChatResponseUpdate> script) : AgentDefinitionBase, IScriptedModelAgent
    {
        public const string AgentName = "Scripted";

        public override string Name => AgentName;
        public override string Description => "Replays a scripted model.";
        protected override string Persona => "Follow the script.";
        private int _count;
        private readonly FunctionResultContent _wrapped = new("id", "wrapped payload");
        public override IList<AITool> Tools =>
            [
                AIFunctionFactory.Create(() => Interlocked.Increment(ref _count), "Count"),
                AIFunctionFactory.Create(() => { }, "Ping"),
                AIFunctionFactory.Create(() => _wrapped, "Wrapped"),
            ];
        public IChatClient CreateModel() => new ScriptedModel(script);
    }

    // Answers each request with the scripted update for its 1-based request number.
    private sealed class ScriptedModel(Func<int, ChatResponseUpdate> script) : IChatClient
    {
        private int _requests;

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return script(Interlocked.Increment(ref _requests));
        }

        public Task<Microsoft.Extensions.AI.ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private static async Task<List<ChatResponseUpdate>> ConsumeAsync(
        IChatClient pipeline, AIFunction tool, FlowSession session,
        ChannelWriter<BreakpointNotice> notices, CancellationToken token)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, session.StopToken);
        using var capture = FlowCaptureScope.Begin();
        using var scope = new FlowExecutionScope(session);
        await using var updates = pipeline.GetStreamingResponseAsync(
            [new ChatMessage(ChatRole.User, "Count twice")], new ChatOptions { Tools = [tool] }, linked.Token)
            .GetAsyncEnumerator(linked.Token);
        var result = new List<ChatResponseUpdate>();
        while (true)
        {
            scope.Activate();
            capture.Activate();
            await foreach (var notice in scope.AdvanceAsync(updates, linked.Token))
            {
                await notices.WriteAsync(notice, token);
            }
            if (!scope.HasUpdate)
            {
                return result;
            }
            result.Add(updates.Current);
        }
    }

    private sealed class FakeModel : IChatClient
    {
        public int Requests { get; private set; }
        public List<ChatMessage[]> RequestMessages { get; } = [];
        public List<string[]> RequestedTools { get; } = [];

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            RequestMessages.Add(messages.ToArray());
            RequestedTools.Add(options?.Tools?.OfType<AIFunction>().Select(tool => tool.Name).ToArray() ?? []);
            await Task.Yield();
            if (Requests == 1)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, (string?)null)
                {
                    Contents = [new FunctionCallContent("one", "Count"), new FunctionCallContent("two", "Count")],
                    FinishReason = ChatFinishReason.ToolCalls,
                };
            }
            else
            {
                Assert.Equal(2, messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().Count());
                yield return new ChatResponseUpdate(ChatRole.Assistant, "Done") { FinishReason = ChatFinishReason.Stop };
            }
        }

        public Task<Microsoft.Extensions.AI.ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}