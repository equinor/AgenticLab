using System.Diagnostics.Metrics;
using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using AgenticLab.Web;
using AgenticLab.Web.Components.Pages;
using AgenticLab.Web.Flow;
using AgenticLab.Examples.Copilot365;
using Xunit;

namespace AgenticLab.Web.Tests;

/// <summary>
/// Protects what the Execution explorer claims about a run: stages must group into the round-trip they
/// belong to, read in causal order, and a partial run must never be reported as a completed one.
/// </summary>
public sealed class ExecutionReplayTests
{
    [Fact]
    public async Task ConversationMarkdown_RendersCurrentAndArchivedRepliesAndClearsOnReset()
    {
        var concepts = new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var view = new FlowViewState(concepts);
        using var handler = new ReplayHandler { Reply = "**Safe reply** <img src='https://images.invalid/pixel'>" };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };
        var storage = new DelayedPanelStorage();
        storage.Complete();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(storage).BuildServiceProvider();
        await using var renderer = new Microsoft.AspNetCore.Components.Web.HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        async Task<string> RenderAsync() => await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment content = builder =>
            {
                builder.OpenComponent<CascadingValue<FlowRunController>>(0);
                builder.AddAttribute(1, "Value", run);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
                {
                    child.OpenComponent<AgenticLab.Web.Components.Pages.FlowParts.FlowChat>(0);
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<CascadingValue<FlowViewState>>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Value"] = view, ["ChildContent"] = content }));
            return root.ToHtmlString();
        });

        async Task SendAsync()
        {
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            view.Message = "**User text** <script>not executable</script>";
            await run.SendAsync();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        await SendAsync();
        var current = await RenderAsync();
        Assert.Contains("<strong>Safe reply</strong>", current);
        Assert.Contains("**User text** &lt;script&gt;", current);
        Assert.DoesNotContain("<img", current);
        Assert.Empty(run.Turns);

        await SendAsync();
        Assert.Single(run.Turns);
        var archived = await RenderAsync();
        Assert.Equal(2, archived.Split("<strong>Safe reply</strong>").Length - 1);
        Assert.DoesNotContain("<img", archived);

        run.ReportError("**Error** <script>not executable</script>");
        var error = await RenderAsync();
        Assert.Contains("**Error** &lt;script&gt;", error);
        Assert.Equal(1, error.Split("<strong>Safe reply</strong>").Length - 1);

        await run.NewConversationAsync();
        var cleared = await RenderAsync();
        Assert.Contains("No messages yet.", cleared);
        Assert.DoesNotContain("reply-markdown", cleared);
    }

    /// <summary>The empty conversation offers the selected agent's suggested prompts as pre-fill buttons only.</summary>
    [Fact]
    public async Task ConversationEmptyState_OffersAgentSuggestionsWithoutSending()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([
            new AgentInfo("WikiAssistant", "d", ["SearchWiki"], SuggestedPrompts: ["Who was <Ada> Lovelace?"]),
            new AgentInfo("Chat", "d", []),
        ]);
        view.InitSelectedAgent("WikiAssistant");
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view);
        var storage = new DelayedPanelStorage();
        storage.Complete();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(storage).BuildServiceProvider();
        await using var renderer = new Microsoft.AspNetCore.Components.Web.HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        async Task<string> RenderAsync() => await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment content = builder =>
            {
                builder.OpenComponent<CascadingValue<FlowRunController>>(0);
                builder.AddAttribute(1, "Value", run);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
                {
                    child.OpenComponent<AgenticLab.Web.Components.Pages.FlowParts.FlowChat>(0);
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<CascadingValue<FlowViewState>>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Value"] = view, ["ChildContent"] = content }));
            return root.ToHtmlString();
        });

        var html = await RenderAsync();
        Assert.Contains("No messages yet.", html);
        Assert.Contains("Try asking", html);
        Assert.Contains("Who was &lt;Ada&gt; Lovelace?", html);
        Assert.Empty(handler.ConversationIds);
        Assert.Equal(string.Empty, view.Message);

        view.SelectedAgent = "Chat";
        Assert.DoesNotContain("Try asking", await RenderAsync());
    }

    [Theory]
    [InlineData("1|0|1|400|300|450", false)]
    [InlineData("1|0|1|400|300|450|0", false)]
    [InlineData("1|0|1|400|300|450|1", true)]
    public void LayoutPreferences_PreserveLegacySizesAndRoundTrip(string stored, bool adaptive)
    {
        Assert.True(PanelState.TryParse(stored, out var state));
        Assert.Equal(new PanelState(true, false, true, 400, 300, 450, adaptive), state);
        Assert.True(PanelState.TryParse(state.Serialize(), out var restored));
        Assert.Equal(state, restored);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0|0|0|276|260")]
    [InlineData("0|0|0|wide|260|380|1")]
    [InlineData("0|0|0|276|260|380|invalid")]
    [InlineData("0|0|0|276|260|380|1|extra")]
    public void LayoutPreferences_RejectMalformedState(string? stored) =>
        Assert.False(PanelState.TryParse(stored, out _));

    [Fact]
    public void LayoutSizing_AdaptsUntilDraggedAndClampsIndependentTracks()
    {
        var changes = 0;
        var layout = new PanelLayout(() => changes++, () => true);
        Assert.True(layout.AdaptiveConversationWidth);
        Assert.Contains("--left-w: minmax(0, 1.18fr)", layout.BodyStyle);
        layout.LeftPanelWidth = 2000;
        Assert.False(layout.AdaptiveConversationWidth);
        Assert.Equal(960, layout.LeftPanelWidth);
        Assert.Contains("min(960px, 65cqw)", layout.BodyStyle);
        layout.RightPanelWidth = 2000;
        Assert.Equal(640, layout.RightPanelWidth);
        layout.LeftPanelCollapsed = true;
        Assert.Contains("--left-w: 44px", layout.BodyStyle);
        var beforeReset = changes;
        layout.Reset();
        Assert.Equal(beforeReset + 1, changes);
        Assert.True(layout.AdaptiveConversationWidth);
        Assert.False(layout.LeftPanelCollapsed);
        Assert.Equal(240, layout.BottomPanelHeight);
        layout.Init(false, false, false, 410, 310, 440);
        Assert.False(layout.AdaptiveConversationWidth);
        Assert.Equal(410, layout.LeftPanelWidth);
        Assert.Equal(310, layout.RightPanelWidth);
        Assert.Equal(440, layout.BottomPanelHeight);
    }

    [Fact]
    public void LayoutReset_PreservesDraftOptionsReplayAndIndependentDocks()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Message = "draft";
        view.Cursor.SelectStage("exchange", 3);
        view.Options.SetToolEnabled("test", false);
        view.Concepts.OpenConcept("tools");
        view.Details.Open(HostDetailSection.Tools);
        view.Details.Width = 420;
        view.Layout.LeftPanelWidth = 500;
        view.Layout.BottomPanelMaximized = true;
        view.Layout.Reset();
        Assert.Equal("draft", view.Message);
        Assert.Equal("exchange", view.Cursor.ExchangeId);
        Assert.Equal(3, view.Cursor.Sequence);
        Assert.False(view.Options.IsToolEnabled("test"));
        Assert.True(view.Layout.RightPanelVisible);
        Assert.Equal(HostDetailSection.Tools, view.Details.Section);
        Assert.Equal(420, view.Details.Width);
        Assert.False(view.Layout.BottomPanelMaximized);
        Assert.True(view.Layout.AdaptiveConversationWidth);
    }

    [Theory]
    [InlineData("ToggleLeftPanel", true, false, false)]
    [InlineData("ToggleRightPanel", false, true, false)]
    [InlineData("ToggleBottomPanel", false, false, true)]
    public async Task LayoutCollapse_DoesNotWaitForPreferenceStorage(string handler, bool left, bool right, bool bottom)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Message = "draft";
        view.Cursor.SelectStage("exchange", 3);
        var storage = new DelayedPanelStorage();
        var page = new AgenticLab.Web.Components.Pages.Flow();
        var pageType = page.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        pageType.GetField("_view", flags)!.SetValue(page, view);
        pageType.GetProperty("JS", flags)!.SetValue(page, storage);

        var click = pageType.GetMethod(handler, flags)!.Invoke(page, null) as Task ?? Task.CompletedTask;
        try
        {
            Assert.True(click.IsCompletedSuccessfully, "Panel clicks must not wait for browser storage or trigger an async completion render.");
            Assert.Equal((left, right, bottom), (view.Layout.LeftPanelCollapsed, view.Layout.RightPanelCollapsed, view.Layout.BottomPanelCollapsed));
            Assert.Equal("draft", view.Message);
            Assert.Equal("exchange", view.Cursor.ExchangeId);
            Assert.Equal(3, view.Cursor.Sequence);
            Assert.Empty(storage.Calls);

            var render = (Task)pageType.GetMethod("OnAfterRenderAsync", flags)!.Invoke(page, [false])!;
            var call = Assert.Single(storage.Calls);
            Assert.Equal("localStorage.setItem", call.Identifier);
            Assert.Equal("agenticlab-panels", call.Arguments![0]);
            Assert.Equal(new PanelState(left, right, bottom, 276, 260, 240, true).Serialize(), call.Arguments[1]);
            storage.Complete();
            await render;
            await (Task)pageType.GetMethod("OnAfterRenderAsync", flags)!.Invoke(page, [false])!;
            Assert.Single(storage.Calls);
        }
        finally
        {
            storage.Complete();
            await click;
        }
    }

    private sealed class DelayedPanelStorage : IJSRuntime
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<(string Identifier, object?[]? Arguments)> Calls { get; } = [];

        public void Complete() => _completion.TrySetResult();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Calls.Add((identifier, args));
            await _completion.Task.WaitAsync(cancellationToken);
            return default!;
        }
    }

    [Theory]
    [InlineData("LeftPanelCollapsed", false)]
    [InlineData("RightPanelCollapsed", false)]
    [InlineData("BottomPanelCollapsed", false)]
    [InlineData("LeftPanelCollapsed", true)]
    [InlineData("RightPanelCollapsed", true)]
    [InlineData("BottomPanelCollapsed", true)]
    public async Task LayoutCollapse_DoesNotRerenderRunContents(string panel, bool running)
    {
        var concepts = new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var view = new FlowViewState(concepts);
        view.Concepts.ShowConcepts = true;
        view.Diagram.ApplyPreset(DiagramPreset.Technical);
        view.Diagram.ExpandHarness = true;
        view.Diagram.ShowPromptSignature = true;
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        var client = new AiServiceClient(http);
        var run = new FlowRunController(client, view, new());
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(FlowRunController).GetField("_runExchangeId", flags)!.SetValue(run, "layout-test");
        typeof(FlowRunController).GetField("_runMessage", flags)!.SetValue(run, "Synthetic multi-tool investigation");
        typeof(FlowRunController).GetField("_running", flags)!.SetValue(run, running);
        var payload = JsonSerializer.Serialize(new
        {
            instructions = "Synthetic case instructions",
            messages = new[] { new { role = "user", contents = new[] { new { text = new string('x', 32_768) } } } }
        });
        var events = (List<FlowEvent>)run.Events;
        for (var turn = 1; turn <= 60; turn++)
        {
            events.Add(Event(events.Count + 1, "llm-request", turn) with { Data = payload });
            events.Add(Event(events.Count + 1, "tool-call", turn, $"call-{turn}"));
            events.Add(Event(events.Count + 1, "tool-result", turn, $"call-{turn}") with { Data = payload });
        }
        view.Cursor.SelectStage("layout-test", 1);
        var storage = new DelayedPanelStorage();
        storage.Complete();
        await using var services = new ServiceCollection().AddLogging()
            .AddSingleton(concepts).AddSingleton(client).AddSingleton<IJSRuntime>(storage)
            .AddSingleton<AgenticLab.ServiceDefaults.ApplicationVersionInfo>()
            .AddSingleton<IOptions<ReplayRetentionOptions>>(Options.Create(new ReplayRetentionOptions()))
            .BuildServiceProvider();
        await using var renderer = new LayoutRenderer(services);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var page = renderer.CreatePage();
            var pageType = typeof(AgenticLab.Web.Components.Pages.Flow);
            pageType.GetField("_view", flags)!.SetValue(page, view);
            pageType.GetField("_run", flags)!.SetValue(page, run);
            await renderer.MountAsync(page);
            Assert.Contains("FlowDiagram", renderer.Updated);
            Assert.Contains("ExecutionExplorer", renderer.Updated);
            Assert.Contains("FlowChat", renderer.Updated);
            Assert.Same(InferenceView.Empty, typeof(RunProjections).GetField("_inference", flags)!.GetValue(run.Projections));
            Assert.Same(EmbeddingsView.Empty, typeof(RunProjections).GetField("_embeddings", flags)!.GetValue(run.Projections));

            foreach (var collapsed in new[] { true, false })
            {
                renderer.Updated.Clear();
                renderer.Disposed.Clear();
                typeof(PanelLayout).GetProperty(panel)!.SetValue(view.Layout, collapsed);
                page.Refresh();
                Assert.Contains("SidePanel", renderer.Updated);
                Assert.DoesNotContain("FlowDiagram", renderer.Updated);
                Assert.DoesNotContain("ExecutionExplorer", renderer.Updated);
                Assert.DoesNotContain("FlowChat", renderer.Updated);
                Assert.DoesNotContain("HarnessAnatomy", renderer.Updated);
                Assert.DoesNotContain("PromptSignature", renderer.Updated);
                Assert.DoesNotContain("ConceptPanel", renderer.Updated);
                Assert.Empty(renderer.Disposed);
            }

            renderer.Updated.Clear();
            view.Diagram.ShowTools = false;
            page.Refresh();
            Assert.Contains("FlowDiagram", renderer.Updated);

            renderer.Updated.Clear();
            await (Task)pageType.GetMethod("OnRunChangedAsync", flags)!.Invoke(page, null)!;
            Assert.Contains("ExecutionExplorer", renderer.Updated);
            Assert.Contains("FlowChat", renderer.Updated);

            renderer.Updated.Clear();
            run.ReportError("Synthetic page error");
            page.Refresh();
            Assert.Contains("FlowChat", renderer.Updated);

            typeof(PanelLayout).GetProperty(panel)!.SetValue(view.Layout, true);
            page.Refresh();
            renderer.Updated.Clear();
            view.Message = "Changed while collapsed";
            await (Task)pageType.GetMethod("OnRunChangedAsync", flags)!.Invoke(page, null)!;
            var content = panel switch
            {
                "LeftPanelCollapsed" => "FlowChat",
                "RightPanelCollapsed" => "ConceptPanel",
                _ => "ExecutionExplorer"
            };
            Assert.DoesNotContain(content, renderer.Updated);
            renderer.Updated.Clear();
            typeof(PanelLayout).GetProperty(panel)!.SetValue(view.Layout, false);
            page.Refresh();
            Assert.Contains(content, renderer.Updated);

            var inference = run.Projections.Inference;
            Assert.NotSame(InferenceView.Empty, inference);
            Assert.Same(inference, run.Projections.Inference);
            Assert.Same(EmbeddingsView.Empty, typeof(RunProjections).GetField("_embeddings", flags)!.GetValue(run.Projections));
            var embeddings = run.Projections.Embeddings;
            Assert.NotSame(EmbeddingsView.Empty, embeddings);
            Assert.Same(embeddings, run.Projections.Embeddings);
            events.Add(Event(events.Count + 1, "final", 60) with { Data = "Synthetic final answer" });
            typeof(FlowRunController).GetMethod("BumpState", flags)!.Invoke(run, null);
            Assert.NotSame(inference, run.Projections.Inference);
            Assert.NotSame(embeddings, run.Projections.Embeddings);
        });
    }

    /// <summary>Exercises the real page's render tree without startup requests or preference restoration.</summary>
    public sealed class LayoutPage : AgenticLab.Web.Components.Pages.Flow
    {
        protected override void OnInitialized() { }
        protected override Task OnInitializedAsync() => Task.CompletedTask;
        protected override Task OnAfterRenderAsync(bool firstRender) => Task.CompletedTask;
        /// <summary>Schedules the same page render used for view notifications.</summary>
        public void Refresh() => StateHasChanged();
    }

#pragma warning disable BL0006
    private sealed class LayoutRenderer(IServiceProvider services)
        : Renderer(services, services.GetRequiredService<ILoggerFactory>())
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();
        public List<string> Updated { get; } = [];
        public List<int> Disposed { get; } = [];
        public LayoutPage CreatePage() => (LayoutPage)InstantiateComponent(typeof(LayoutPage));
        public Task MountAsync(IComponent component) => RenderRootComponentAsync(AssignRootComponentId(component));
        protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId,
            IComponentActivator componentActivator, IComponentRenderMode renderMode) => componentActivator.CreateInstance(componentType);
        protected override void HandleException(Exception exception) => throw exception;
        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
        {
            for (var index = 0; index < renderBatch.DisposedComponentIDs.Count; index++)
                Disposed.Add(renderBatch.DisposedComponentIDs.Array[index]);
            for (var index = 0; index < renderBatch.UpdatedComponents.Count; index++)
            {
                var componentId = renderBatch.UpdatedComponents.Array[index].ComponentId;
                if (renderBatch.DisposedComponentIDs.Count > 0
                    && Array.IndexOf(renderBatch.DisposedComponentIDs.Array, componentId, 0, renderBatch.DisposedComponentIDs.Count) >= 0)
                    continue;
                Updated.Add(GetComponentState(componentId).Component.GetType().Name);
            }
            return Task.CompletedTask;
        }
    }
#pragma warning restore BL0006

    /// <summary>The client stays outside the host while application-owned host layers retain their contributor.</summary>
    [Fact]
    public void HostDetails_SectionsExcludeClientAndKeepApplicationContributors()
    {
        Assert.DoesNotContain("Client", Enum.GetNames<HostDetailSection>());
        Assert.Equal("app", HostDetailsSelection.Contributor(HostDetailSection.SystemPrompt));
        Assert.Equal("app", HostDetailsSelection.Contributor(HostDetailSection.Environment));
    }

    /// <summary>Host labels describe the service and selected agent, not the client displaying them.</summary>
    [Fact]
    public void HostDetails_HostLabelsDescribeServiceWithoutClient()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.HostKey = "default";
        view.SelectedAgent = "Coder";
        view.Diagram.ShowTechnicalLabels = false;
        Assert.Equal("Harness", view.Harness.Label);
        Assert.Equal("Agent service", view.Harness.Subtitle);

        view.Diagram.ShowTechnicalLabels = true;
        Assert.Equal("Harness · AiService · Coder", view.Harness.Subtitle);
        view.SelectedAgent = "Chat";
        Assert.Equal("Harness · AiService · Chat", view.Harness.Subtitle);
    }

    [Fact]
    public void HostDetails_SelectsIndividualA2AAgentsAndClearsSelection()
    {
        var reveals = 0;
        var notifications = 0;
        var details = new HostDetailsSelection(() => reveals++, () => notifications++);
        details.OpenA2A("research");
        Assert.Equal(HostDetailSection.A2A, details.Section);
        Assert.Equal("research", details.A2AAgentName);
        Assert.True(details.Active);
        Assert.Equal(1, details.Activation);
        Assert.Equal(1, reveals);
        Assert.Equal(1, notifications);

        details.Collapsed = true;
        details.OpenA2A("poet");
        Assert.Equal("poet", details.A2AAgentName);
        Assert.False(details.Collapsed);
        Assert.Equal(2, details.Activation);

        details.Open(HostDetailSection.A2A);
        Assert.Null(details.A2AAgentName);
        details.OpenA2A("research");
        details.Open(HostDetailSection.Settings);
        Assert.Null(details.A2AAgentName);
        details.OpenA2A("research");
        details.Close();
        Assert.False(details.Active);
        Assert.Null(details.A2AAgentName);
    }

    [Theory]
    [InlineData("test-deployment")]
    [InlineData("gemini-test-model")]
    [InlineData(null)]
    public void HostDetails_ShowsOnlySelectedPartWithoutExecutionOrComposedExtras(string? model)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([new AgentInfo("Coder", "Selected persona description", [], RequiresWorkspace: true, SupportsSkills: true, ModelId: model ?? "")]);
        view.SelectedAgent = "Coder";
        view.Harness.SetPrompt("Exact host prompt");
        view.Message = "Unsubmitted draft";
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        var settings = HostDetailsBuilder.Build(HostDetailSection.Settings, view, run);
        Assert.Equal([$"Model: {model ?? "Service default"}", model ?? "Service default"], settings.Select(block => block.Text));
        view.Models.Set(new ModelsResponse([new("gpt-4o", "GPT-4o")], "gpt-4o"));
        settings = HostDetailsBuilder.Build(HostDetailSection.Settings, view, run);
        Assert.Equal(["Model: gpt-4o", model ?? "Service default"], settings.Select(block => block.Text));
        Assert.Equal(["Settings", "Declared model"], settings.Select(block => block.Title));
        Assert.Equal("Exact host prompt", Assert.Single(HostDetailsBuilder.Build(HostDetailSection.SystemPrompt, view, run)).Text);
        Assert.Equal("Selected persona description", Assert.Single(HostDetailsBuilder.Build(HostDetailSection.Persona, view, run)).Text);
        Assert.Single(HostDetailsBuilder.Build(HostDetailSection.Skills, view, run));
        Assert.Single(HostDetailsBuilder.Build(HostDetailSection.Instructions, view, run));
        Assert.Equal("No message submitted.", Assert.Single(HostDetailsBuilder.Build(HostDetailSection.UserPrompt, view, run)).Text);
    }

    [Fact]
    public async Task ChatLimits_StopSendingOverTheServiceLimit()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([new AgentInfo("ChatAgent", "Chats", [])]);
        view.SelectedAgent = "ChatAgent";
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        view.Message = new string('x', 12);
        Assert.Null(view.ChatLimits.Remaining(view.Message));
        Assert.Null(run.Status.ComposerHint);

        view.ChatLimits.Set(new ChatLimitsInfo(10));

        Assert.Equal(10, view.ChatLimits.MaxMessageLength);
        Assert.True(view.ChatLimits.IsTooLong(view.Message));
        Assert.Equal(-2, view.ChatLimits.Remaining(view.Message));
        Assert.Equal("Messages can be at most 10 characters.", run.Status.ComposerHint);
        await run.SendAsync();
        Assert.False(run.Running);
        Assert.Equal(new string('x', 12), view.Message);
    }

    [Fact]
    public async Task ModelSelection_SendsTheChoiceAndShowsWhichModelAnsweredEachTurn()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([new AgentInfo("ChatAgent", "Chats", [], ModelId: "declared")]);
        view.SelectedAgent = "ChatAgent";
        Assert.Equal("declared", view.Agent.Model);
        // The browser preference can arrive before the list; it is applied once the list loads.
        Assert.False(view.Models.Restore("gpt-4o"));
        view.Models.Set(new ModelsResponse([new("gpt-5.6-luna", "GPT-5.6 Luna"), new("gpt-4o", "GPT-4o")], "gpt-5.6-luna"));
        Assert.Equal("gpt-4o", view.Agent.Model);
        view.Models.Selected = "not-offered";
        Assert.Equal("gpt-4o", view.Models.Selected);
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };

        async Task SendAsync(string model)
        {
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            view.Models.Selected = model;
            view.Message = "Compare me";
            await run.SendAsync();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        await SendAsync("gpt-4o");
        await SendAsync("gpt-5.6-luna");

        Assert.Equal(["gpt-4o", "gpt-5.6-luna"], handler.Models);
        Assert.Equal("gpt-4o", Assert.Single(run.Turns).AnsweredBy);
        Assert.Equal("gpt-5.6-luna", run.LiveTurn.AnsweredBy);
        Assert.Equal("1.2 s · 812 tokens · 1 tool call", RunSummaryText.Describe(run.LiveTurn.Run!));
        // The captured request keeps the model it used after the selector moves on.
        view.Models.Selected = "gpt-4o";
        var settings = HostDetailsBuilder.Build(HostDetailSection.Settings, view, run);
        Assert.Equal("Model: gpt-4o", settings[0].Text);
        Assert.Equal("gpt-5.6-luna", Assert.Single(settings, block => block.Title == "Captured model").Text);
        var storage = new DelayedPanelStorage();
        storage.Complete();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(storage).BuildServiceProvider();
        await using var renderer = new Microsoft.AspNetCore.Components.Web.HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment content = builder =>
            {
                builder.OpenComponent<CascadingValue<FlowRunController>>(0);
                builder.AddAttribute(1, "Value", run);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
                {
                    child.OpenComponent<AgenticLab.Web.Components.Pages.FlowParts.FlowChat>(0);
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<CascadingValue<FlowViewState>>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Value"] = view, ["ChildContent"] = content }));
            return root.ToHtmlString();
        });
        Assert.Contains(">GPT-4o</span>", html);
        Assert.Contains(">GPT-5.6 Luna</span>", html);
    }

    /// <summary>
    /// A delivered exchange shows the sum of its model calls, as its reply does; a replayed model turn shows
    /// that call alone, and only once it has responded. Both views agree. A reported zero is shown, the cached
    /// part appears only when reported, and missing usage keeps the chars-only layout.
    /// </summary>
    [Theory]
    [InlineData(600L, 212L, 512L)]
    [InlineData(600L, 212L, null)]
    [InlineData(0L, 0L, 0L)]
    [InlineData(null, null, null)]
    public async Task PromptSignature_ShowsTheExchangeSumWhenDeliveredAndOneCallAtAModelTurn(long? input, long? output, long? cached)
    {
        static string Line(long input, long output, long? cached) => cached is null
            ? $">{input:N0} in · {output:N0} out tokens<"
            : $">{input:N0} in ({cached:N0} cached) · {output:N0} out tokens<";

        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        using var handler = new ReplayHandler
        {
            ModelCalls = 2,
            Usage = input is { } reportedInput && output is { } reportedOutput ? new ModelCallUsage(reportedInput, reportedOutput, cached) : null,
        };
        var reported = handler.Usage is not null;
        var call = reported ? Line(input!.Value, output!.Value, cached) : null;
        var sum = reported ? Line(input!.Value * 2, output!.Value * 2, cached * 2) : null;
        var second = Line(182, 18, null);
        const string summed = "> · 2 calls</span>";
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };
        var storage = new DelayedPanelStorage();
        storage.Complete();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(storage).BuildServiceProvider();
        await using var renderer = new Microsoft.AspNetCore.Components.Web.HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        async Task<string> RenderAsync() => WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment content = builder =>
            {
                builder.OpenComponent<CascadingValue<FlowRunController>>(0);
                builder.AddAttribute(1, "Value", run);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
                {
                    child.OpenComponent<AgenticLab.Web.Components.Pages.FlowParts.PromptSignature>(0);
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            };
            var root = await renderer.RenderComponentAsync<CascadingValue<FlowViewState>>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Value"] = view, ["ChildContent"] = content }));
            return root.ToHtmlString();
        }));

        async Task SendAsync()
        {
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            view.Message = "Test usage";
            await run.SendAsync();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        void AssertNoTokens(string html)
        {
            Assert.DoesNotContain("sig-row-tokens", html);
            Assert.DoesNotContain("has-tokens", html);
        }

        // The first exchange as delivered and on its own: both calls summed, labelled as such.
        void AssertFirstExchangeSum(string html)
        {
            Assert.DoesNotContain(second, html);
            if (!reported)
            {
                AssertNoTokens(html);
                return;
            }

            Assert.Contains("has-tokens", html);
            Assert.Contains(sum!, html);
            Assert.Contains(summed, html);
            Assert.DoesNotContain("> · turn ", html);
            Assert.Contains($"{input * 2:N0} input + {output * 2:N0} output = {(input + output) * 2:N0} tokens, the provider-reported sum of this exchange's 2 model calls", html);
            // The wider layout and the cache sentence belong only to exchanges that report cache usage.
            Assert.Equal(cached is not null, html.Contains("has-cached"));
            Assert.Equal(cached is not null, html.Contains($"{cached * 2:N0} of the input tokens were read from the provider's prompt cache"));
        }

        // The first exchange replayed at one of its model turns: that call alone, never the sum.
        void AssertFirstExchangeCall(string html, int turn)
        {
            if (!reported)
            {
                AssertNoTokens(html);
                return;
            }

            Assert.Contains(call!, html);
            Assert.Contains($"> · turn {turn}</span>", html);
            Assert.DoesNotContain(summed, html);
            Assert.Contains($"{input:N0} input + {output:N0} output = {input + output:N0} tokens, reported by the provider for model turn {turn} of this exchange alone", html);
        }

        AssertNoTokens(await RenderAsync());
        await SendAsync();
        var firstId = Assert.Single(run.Projections.Exchanges).Id;
        var timeline = await RenderAsync();
        Assert.Contains("1 user prompt", timeline);
        Assert.Contains("User prompt 1: Test usage", timeline);
        Assert.Contains("Call 2 · Exchange 1 · Turn 2", timeline);
        if (reported)
        {
            Assert.Contains($"{(input + output) * 2:N0} cumulative", timeline);
            Assert.Contains("Where the money went", timeline);
            if (input > 0)
            {
                Assert.Contains("class=\"milestone\"", timeline);
                Assert.Contains(cached is null ? "$0.0058" : "$0.0043", timeline);
            }
            Assert.Contains("Why the cache was written", timeline);
            Assert.Contains("Not reported", timeline);
            var history = TokenHistory.Build(run.Projections.Exchanges, new());
            Assert.Equal(input + output, history.Peak);
            Assert.Contains(cached is null ? "cache not reported" : $"{cached:N0} cached, {input - cached:N0} uncached", timeline);
        }
        else
        {
            Assert.Contains("Usage unavailable for 2 of 2 calls", timeline);
        }

        view.Cursor.SelectStage(firstId, 2);
        var pinned = await RenderAsync();
        Assert.Contains("Call 1 · Exchange 1 · Turn 1", pinned);
        Assert.Contains("Call 2 · Exchange 1 · Turn 2", pinned);
        Assert.Contains("aria-current=\"true\"", pinned);
        view.Cursor.FollowLive();
        foreach (var mode in new[] { SignatureMode.Delta, SignatureMode.Comparison })
        {
            view.Diagram.SignatureView = mode;
            AssertFirstExchangeSum(await RenderAsync());
        }

        handler.Usage = new ModelCallUsage(91, 9);
        await SendAsync();
        view.Diagram.SignatureView = SignatureMode.Timeline;
        var twoPrompts = await RenderAsync();
        Assert.Contains("2 user prompts", twoPrompts);
        Assert.Contains("4 model calls", twoPrompts);
        Assert.Contains("User prompt 2: Test usage", twoPrompts);
        view.Diagram.SignatureView = SignatureMode.Comparison;
        var live = await RenderAsync();
        Assert.Contains(second, live);
        if (reported) Assert.Contains(sum!, live);

        // Replaying the first exchange: a turn shows nothing until it responds, then its own call; the
        // delivery stage shows the sum again, and the later exchange's tokens never appear.
        view.Cursor.SelectStage(firstId, 1);
        AssertNoTokens(await RenderAsync());
        view.Cursor.SelectStage(firstId, 2);
        AssertFirstExchangeCall(await RenderAsync(), 1);
        view.Cursor.SelectStage(firstId, 3);
        AssertNoTokens(await RenderAsync());
        view.Cursor.SelectStage(firstId, 4);
        AssertFirstExchangeCall(await RenderAsync(), 2);
        view.Cursor.SelectStage(firstId, 5);
        AssertFirstExchangeSum(await RenderAsync());

        view.Cursor.FollowLive();
        Assert.Contains(second, await RenderAsync());
        await run.NewConversationAsync();
        AssertNoTokens(await RenderAsync());
    }

    [Fact]
    public async Task ModelSelection_DoesNotApplyToScriptedAgents()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([new AgentInfo("Scenario", "Replays", [], ModelId: "scripted-scenario", ScriptedModel: true)]);
        view.SelectedAgent = "Scenario";
        view.Models.Set(new ModelsResponse([new("gpt-5.6-luna", "GPT-5.6 Luna"), new("gpt-4o", "GPT-4o")], "gpt-5.6-luna"));
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };

        view.Message = "Run the scenario";
        await run.SendAsync();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("scripted-scenario", view.Agent.Model);
        Assert.Null(Assert.Single(handler.Models));
        Assert.Equal("scripted-scenario", run.LiveTurn.AnsweredBy);
    }

    [Fact]
    public void ModelSelection_IgnoresMissingListsAndOmitsUnreportedTokens()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Models.Set(null);
        Assert.Empty(view.Models.Choices);
        Assert.Null(view.Models.Selected);
        view.Models.Set(new ModelsResponse([new("only", "Only")], "missing"));
        Assert.Equal("only", view.Models.Selected);
        Assert.False(view.Models.CanChoose);
        Assert.Equal("unknown", view.Models.NameFor("unknown"));
        Assert.Equal("0.4 s · 0 tool calls", RunSummaryText.Describe(new RunSummary("only", 400, 0, 0, 1, 0)));
        Assert.Equal("1.5 s · model 0.9 s · 0 tool calls", RunSummaryText.Describe(new RunSummary("only", 1500, 0, 0, 1, 0, 900)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ChatLimits_ZeroOrLessMeansUnlimited(int configured)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));

        view.ChatLimits.Set(new ChatLimitsInfo(configured));
        view.ChatLimits.Set(null);

        Assert.Null(view.ChatLimits.MaxMessageLength);
        Assert.False(view.ChatLimits.IsTooLong(new string('x', 10_000)));
    }

    [Fact]
    public void ServerSampleWorkspace_LetsWorkspaceAgentsRunWithoutAPath()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([new AgentInfo("Ask", "Reads files", [], RequiresWorkspace: true)]);
        view.SelectedAgent = "Ask";
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        Assert.False(view.HasWorkspace);
        Assert.NotNull(run.Status.ComposerHint);

        var version = view.ConfigurationVersion;
        view.ServerWorkspace.Set(new WorkspaceInfo("sample", "sample-workspace", ReadOnly: true));

        Assert.True(view.ServerWorkspace.IsSample);
        Assert.Equal("sample-workspace", view.ServerWorkspace.SampleName);
        Assert.True(view.HasWorkspace);
        Assert.Null(run.Status.ComposerHint);
        Assert.True(view.ConfigurationVersion > version);
    }

    [Fact]
    public void ServerWorkspace_KeepsLocalBehaviorWithoutAnAnswer()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));

        view.ServerWorkspace.Set(null);

        Assert.Equal("local", view.ServerWorkspace.Mode);
        Assert.False(view.HasWorkspace);
        view.Workspace = "C:\\code\\app";
        Assert.True(view.HasWorkspace);
    }

    [Fact]
    public void HostDetails_CaptureUsesMatchingExchangeAndCausalPrefix()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.SelectedAgent = "Chat";
        var first = new FlowEvent(2, "llm-request", "first", null, 1, "{\"instructions\":\"<agentMode>Exact persona</agentMode>\",\"tools\":[]}");
        var later = new FlowEvent(4, "llm-request", "later", null, 2, "{\"instructions\":\"future\"}");
        var exchange = ExecutionReplayBuilder.Build([new ConversationTurn("capture", "hello", "Chat", "", null,
            [new FlowEvent(1, "received", "received", null), first, later], view.VendorKey)], -1)[0];
        Assert.Null(HostDetailsBuilder.RequestFor(view, exchange, 1, true));
        Assert.Same(first, HostDetailsBuilder.RequestFor(view, exchange, 2, true));
        Assert.Same(later, HostDetailsBuilder.RequestFor(view, exchange, 1, false));
        Assert.Equal("Exact persona", PromptSignatureBuilder.AgentModeText(HostDetailsBuilder.CapturedField(first.Data, "instructions")));
        Assert.Equal("[]", HostDetailsBuilder.CapturedField(first.Data, "tools"));
        Assert.Null(HostDetailsBuilder.CapturedField("not json", "tools"));
        Assert.Null(HostDetailsBuilder.CapturedField("[]", "tools"));
        view.Workspace = "remembered workspace";
        Assert.Null(HostDetailsBuilder.RequestFor(view, exchange, 2, true));
        Assert.Same(first, HostDetailsBuilder.RequestFor(view, exchange with { Workspace = view.Workspace }, 2, true));
        view.Workspace = "";
        view.SelectedAgent = "Other";
        Assert.Null(HostDetailsBuilder.RequestFor(view, exchange, 2, true));
        view.SelectedAgent = "Chat";
        view.HostKey = "another-host";
        Assert.Null(HostDetailsBuilder.RequestFor(view, exchange, 2, true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HostDetails_StalePromptSuccessOrFailureCannotOverwriteNewSelection(bool oldFails)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        using var handler = new InspectorHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        var catalogs = new WorkspaceCatalogs(new AiServiceClient(http), view, () => Task.CompletedTask);
        view.SelectedAgent = "First";
        var older = catalogs.RefreshHarnessPromptAsync();
        view.SelectedAgent = "Second";
        Assert.False(view.Harness.HasPromptText);
        var newer = catalogs.RefreshHarnessPromptAsync();
        handler.Pending[1].SetResult(new(HttpStatusCode.OK) { Content = new StringContent("{\"prompt\":\"new prompt\"}") });
        await newer;
        handler.Pending[0].SetResult(new(oldFails ? HttpStatusCode.InternalServerError : HttpStatusCode.OK)
            { Content = new StringContent("{\"prompt\":\"old prompt\"}") });
        await older;
        Assert.Equal("new prompt", view.Harness.PromptText);
        var repeatedOlder = catalogs.RefreshHarnessPromptAsync();
        var repeatedNewer = catalogs.RefreshHarnessPromptAsync();
        handler.Pending[3].SetResult(new(HttpStatusCode.OK) { Content = new StringContent("{\"prompt\":\"latest\"}") });
        await repeatedNewer;
        handler.Pending[2].SetResult(new(HttpStatusCode.OK) { Content = new StringContent("{\"prompt\":\"stale\"}") });
        await repeatedOlder;
        Assert.Equal("latest", view.Harness.PromptText);
        view.Workspace = "different workspace";
        Assert.False(view.Harness.HasPromptText);
    }

    private sealed class InspectorHandler : HttpMessageHandler
    {
        public List<TaskCompletionSource<HttpResponseMessage>> Pending { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            Pending.Add(completion);
            return completion.Task;
        }
    }

    [Fact]
    public async Task HostDetails_CataloguesHideOldWorkspaceAndIgnoreLateResults()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetAgents([new AgentInfo("Coder", "description", ["ReadFile"], RequiresWorkspace: true, SupportsSkills: true)]);
        view.SelectedAgent = "Coder";
        view.Workspace = "first";
        using var handler = new InspectorHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        var catalogs = new WorkspaceCatalogs(new AiServiceClient(http), view, () => Task.CompletedTask);
        var oldRequest = catalogs.RefreshKnownSkillsAsync();
        view.Workspace = "second";
        Assert.Empty(catalogs.KnownSkills);
        var currentRequest = catalogs.RefreshKnownSkillsAsync();
        handler.Pending[1].SetResult(new(HttpStatusCode.OK) { Content = new StringContent("{\"skills\":[{\"name\":\"current\",\"description\":\"new\"}]}") });
        await currentRequest;
        handler.Pending[0].SetResult(new(HttpStatusCode.OK) { Content = new StringContent("{\"skills\":[{\"name\":\"stale\",\"description\":\"old\"}]}") });
        await oldRequest;
        Assert.Equal("current", Assert.Single(catalogs.KnownSkills).Name);
        view.Workspace = "third";
        Assert.Empty(catalogs.KnownSkills);
    }

    [Fact]
    public async Task HostDetails_InspectionPreservesConversationAndClearsCapturesOnReset()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };
        view.Message = "sent message";
        await run.SendAsync();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var exchange = Assert.Single(run.Projections.Exchanges);
        view.Cursor.SelectStage(exchange.Id, 1);
        view.Message = "draft";
        view.Details.Open(HostDetailSection.Context);
        var blocks = HostDetailsBuilder.Build(HostDetailSection.Context, view, run);
        Assert.Contains(blocks, block => block.Title == "Messages sent to the model" && block.Text.Contains("hello"));
        Assert.DoesNotContain(blocks, block => block.Text == "answer");
        view.Details.Open(HostDetailSection.Tools);
        view.Concepts.OpenConcept("tools");
        Assert.True(view.Details.Active);
        Assert.Equal(HostDetailSection.Tools, view.Details.Section);
        Assert.Equal("draft", view.Message);
        Assert.Equal(exchange.Id, view.Cursor.ExchangeId);
        Assert.Single(handler.ConversationIds);
        view.Details.Open(HostDetailSection.Context);
        await run.NewConversationAsync();
        Assert.Equal(HostDetailSection.Context, view.Details.Section);
        Assert.DoesNotContain(HostDetailsBuilder.Build(HostDetailSection.Context, view, run), block => block.Text.Contains("hello"));
    }

    [Fact]
    public void HostDetails_ReplacesSelectionIndependentlyOfLearnWithoutChangingRunInputs()
    {
        var catalog = new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var view = new FlowViewState(catalog);
        view.Message = "unsent draft";
        view.Cursor.SelectStage("exchange", 3);
        view.Options.SetToolEnabled("test", false);
        view.Layout.RightPanelCollapsed = true;
        view.Details.Open(HostDetailSection.SystemPrompt);
        Assert.False(view.Layout.RightPanelVisible);
        Assert.True(view.Layout.RightPanelCollapsed);
        Assert.False(view.Details.Collapsed);
        view.Details.Open(HostDetailSection.Tools);
        Assert.Equal(HostDetailSection.Tools, view.Details.Section);
        view.Concepts.ShowConcepts = true;
        Assert.True(view.Details.Active);
        Assert.True(view.Layout.RightPanelVisible);
        view.Details.Width = 420;
        Assert.Equal(260, view.Layout.RightPanelWidth);
        view.Layout.RightPanelWidth = 300;
        Assert.Equal(420, view.Details.Width);
        view.Details.Collapsed = true;
        Assert.False(view.Layout.RightPanelCollapsed);
        Assert.Contains("44px", view.Details.PanelStyle);
        view.Concepts.OpenConcept("tools");
        Assert.True(view.Details.Collapsed);
        view.Details.Open(HostDetailSection.Tools);
        Assert.False(view.Details.Collapsed);
        view.Concepts.ShowConcepts = false;
        Assert.True(view.Details.Active);
        view.Layout.ToggleRightPanel();
        Assert.Equal(HostDetailSection.Tools, view.Details.Section);
        Assert.Equal("unsent draft", view.Message);
        Assert.Equal("exchange", view.Cursor.ExchangeId);
        Assert.Equal(3, view.Cursor.Sequence);
        Assert.False(view.Options.IsToolEnabled("test"));
        view.SelectedAgent = "another agent";
        view.HostKey = "default";
        Assert.Equal(HostDetailSection.Tools, view.Details.Section);
        view.Details.Close();
        Assert.False(view.Layout.RightPanelVisible);
        view.Concepts.ShowConcepts = true;
        view.Details.Open(HostDetailSection.Persona);
        view.Details.Close();
        Assert.True(view.Layout.RightPanelVisible);
        Assert.False(view.Details.Active);
        Assert.Contains("0px", view.Details.PanelStyle);
    }

    [Theory]
    [InlineData(nameof(DiagramOptions.ShowModel))]
    [InlineData(nameof(DiagramOptions.ShowLoop))]
    [InlineData(nameof(DiagramOptions.ShowTechnicalLabels))]
    [InlineData(nameof(DiagramOptions.ShowTools))]
    [InlineData(nameof(DiagramOptions.ShowSkills))]
    [InlineData(nameof(DiagramOptions.ShowMcp))]
    [InlineData(nameof(DiagramOptions.ShowA2A))]
    [InlineData(nameof(DiagramOptions.ShowHarnessBoundary))]
    [InlineData(nameof(DiagramOptions.ShowAgentBoundary))]
    [InlineData(nameof(DiagramOptions.ShowEnvironment))]
    [InlineData(nameof(DiagramOptions.ExpandHarness))]
    [InlineData(nameof(DiagramOptions.ShowPromptSignature))]
    [InlineData(nameof(DiagramOptions.ShowInferenceView))]
    [InlineData(nameof(DiagramOptions.ShowEmbeddingsView))]
    [InlineData(nameof(DiagramOptions.ShowNetworkView))]
    public void DiagramPresets_EveryDisplayOptionParticipatesInMatchingAndReset(string optionName)
    {
        var option = typeof(DiagramOptions).GetProperty(optionName)!;
        foreach (var preset in Enum.GetValues<DiagramPreset>())
        {
            var diagram = new DiagramOptions(() => { });
            diagram.ApplyPreset(preset);
            var original = (bool)option.GetValue(diagram)!;
            option.SetValue(diagram, !original);
            Assert.Null(diagram.Preset);
            option.SetValue(diagram, original);
            Assert.Equal(preset, diagram.Preset);
            option.SetValue(diagram, !original);
            diagram.ApplyPreset(preset);
            Assert.Equal(original, option.GetValue(diagram));
            Assert.Equal(preset, diagram.Preset);
        }
    }

    [Fact]
    public void DiagramPresets_ApplyAtomicallyAndRecognizeCustomOptions()
    {
        var notifications = 0;
        var diagram = new DiagramOptions(() => notifications++);
        Assert.Equal(DiagramPreset.Basic, diagram.Preset);
        diagram.ApplyPreset(DiagramPreset.Technical);
        Assert.Equal(1, notifications);
        Assert.True(diagram.ShowModel);
        Assert.True(diagram.ShowLoop);
        Assert.True(diagram.ShowTechnicalLabels);
        Assert.True(diagram.ShowTools);
        Assert.Equal(DiagramPreset.Technical, diagram.Preset);
        diagram.ShowTools = false;
        Assert.Null(diagram.Preset);
        diagram.ShowTools = true;
        Assert.Equal(DiagramPreset.Technical, diagram.Preset);
        diagram.ShowModel = false;
        Assert.True(diagram.ShowLoop);
        Assert.Null(diagram.Preset);
        diagram.ShowModel = true;
        Assert.Equal(DiagramPreset.Technical, diagram.Preset);
        diagram.ShowSkills = diagram.ShowMcp = diagram.ShowA2A = true;
        diagram.ShowHarnessBoundary = diagram.ShowAgentBoundary = diagram.ShowEnvironment = true;
        diagram.ExpandHarness = diagram.ShowPromptSignature = diagram.ShowInferenceView = true;
        diagram.ShowEmbeddingsView = diagram.ShowNetworkView = true;
        diagram.SelectToken("context");
        diagram.SignatureView = SignatureMode.Delta;
        var beforeReset = notifications;
        diagram.ApplyPreset(DiagramPreset.Basic);
        Assert.Equal(beforeReset + 1, notifications);
        Assert.Equal(DiagramPreset.Basic, diagram.Preset);
        Assert.False(diagram.ShowTools);
        Assert.Equal("context", diagram.SelectedToken);
        Assert.Equal(SignatureMode.Delta, diagram.SignatureView);
    }

    /// <summary>Opening Discovery is a transient layout change, not a new conversation or replay selection.</summary>
    [Fact]
    public async Task DiscoveryOverlay_PreservesConversationDraftAndReplay()
    {
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        var catalog = new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var view = new FlowViewState(catalog);
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };
        view.Message = "first";
        await run.SendAsync();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var exchange = Assert.Single(run.Projections.Exchanges);
        view.Cursor.SelectStage(exchange.Id, 2);
        view.Message = "unsent draft";
        view.Workspace = "test workspace";
        var conversationId = Assert.Single(handler.ConversationIds);
        var selectedStage = run.Replay.SelectedStage;
        view.Options.SetToolEnabled("test-tool", false);
        view.Options.SetSkillEnabled("test-skill", false);
        view.Options.SetInstructionEnabled("test-instruction", true);
        view.Options.SetBreakpoint("before-tool", true);
        view.Diagram.ApplyPreset(DiagramPreset.Technical);
        view.Diagram.ShowTools = true;
        view.Diagram.ExpandHarness = true;
        view.Diagram.ApplyPreset(DiagramPreset.Basic);
        Assert.False(view.Options.IsToolEnabled("test-tool"));
        Assert.False(view.Options.IsSkillEnabled("test-skill"));
        Assert.True(view.Options.IsInstructionEnabled("test-instruction"));
        Assert.True(view.Options.IsBreakpointEnabled("before-tool"));
        view.Layout.DiscoveryOpen = true;
        Assert.True(view.Layout.DiscoveryOpen);
        view.Layout.DiscoveryOpen = false;
        Assert.False(view.Layout.DiscoveryOpen);
        Assert.Equal("unsent draft", view.Message);
        Assert.Equal("test workspace", view.Workspace);
        Assert.Equal(exchange.Id, Assert.Single(run.Projections.Exchanges).Id);
        Assert.Equal(selectedStage, run.Replay.SelectedStage);
        Assert.Equal(0, handler.Resets);
        finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await run.SendAsync();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, handler.ConversationIds.Count);
        Assert.All(handler.ConversationIds, actual => Assert.Equal(conversationId, actual));
    }

    /// <summary>Streaming, replay caches, numbering and telemetry remain consistent when archives are evicted.</summary>
    [Fact]
    public async Task Retention_ControllerEvictsWithoutChangingCurrentCaptureOrServerMemory()
    {
        var totals = new Dictionary<string, long>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (instrument.Meter.Name is ReplayHistory.MeterName or FlowRunController.MeterName)
            {
                current.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            Assert.Equal(0, tags.Length);
            totals[instrument.Name] = totals.GetValueOrDefault(instrument.Name) + value;
        });
        listener.Start();
        using var handler = new ReplayHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        var catalog = new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var view = new FlowViewState(catalog);
        using var run = new FlowRunController(new AiServiceClient(http), view, new() { MaxArchivedExchanges = 1 });
        Assert.Equal(1, totals.GetValueOrDefault("flow.active_pages"));
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            _ = run.Projections.Exchanges;
            _ = run.Replay.DisplayContext;
            _ = run.Replay.DisplayPromptSignature;
            if (!run.Running)
            {
                finished.TrySetResult();
            }
            return Task.CompletedTask;
        };
        async Task SendAsync(string message)
        {
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            view.Message = message;
            await run.SendAsync();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        await SendAsync("first");
        var firstId = Assert.Single(run.Projections.Exchanges).Id;
        await SendAsync("second");
        view.Cursor.SelectStage(firstId, 2);
        Assert.True(run.Replay.Replaying);
        _ = run.Replay.DisplayPromptSignature;
        _ = run.Replay.DisplayContext;
        await SendAsync("third");

        Assert.False(run.Replay.Replaying);
        Assert.Equal([2, 3], run.Projections.Exchanges.Select(exchange => exchange.Number));
        Assert.DoesNotContain(run.Projections.Exchanges, exchange => exchange.Id == firstId);
        Assert.Equal("second", Assert.Single(run.Turns).Message);
        Assert.Equal(1, run.EvictedExchanges);
        Assert.Equal(2, run.Events.Count);
        Assert.Equal(run.Replay.DisplayPromptSignature.CurrentChars, run.Replay.DisplayContext.Chars);
        Assert.Equal(0, handler.Resets);
        Assert.Equal(1, totals["replay.archived.exchanges"]);
        Assert.Equal(2, totals["replay.archived.events"]);
        Assert.Equal(ReplayHistory.EstimatePayloadBytes(run.Turns[0]), totals["replay.archived.payload_bytes"]);
        Assert.Equal(4, totals["flow.retained_events"]);
        Assert.True(totals["flow.retained_payload_bytes"] > ReplayHistory.EstimatePayloadBytes(run.Turns[0]));

        await run.NewConversationAsync();
        Assert.Equal(1, handler.Resets);
        Assert.Empty(run.Projections.Exchanges);
        Assert.Empty(run.Turns);
        Assert.False(run.Replay.DisplayPromptSignature.HasCurrent);
        Assert.Equal(0, run.EvictedExchanges);
        Assert.Equal(0, totals["replay.archived.payload_bytes"]);
        await SendAsync("new first");
        Assert.Equal(1, Assert.Single(run.Projections.Exchanges).Number);
        await SendAsync("new second");
        run.Dispose();
        run.Dispose();
        Assert.Equal(0, totals["flow.active_pages"]);
        Assert.Equal(0, totals["flow.retained_events"]);
        Assert.Equal(0, totals["flow.retained_payload_bytes"]);
        Assert.Equal(0, totals["replay.archived.exchanges"]);
        Assert.Equal(0, totals["replay.archived.events"]);
        Assert.Equal(0, totals["replay.archived.payload_bytes"]);
        Assert.Equal(1, totals["replay.evicted.exchanges"]);
    }

    /// <summary>Long synthetic conversations plateau at the configured archive count.</summary>
    [Fact]
    public void Retention_LongConversationReachesAPlateau()
    {
        using var history = new ReplayHistory(new() { MaxArchivedExchanges = 5 });
        var turn = new ConversationTurn("test", "hello", "Chat", "reply", null,
            [Event(1, "llm-request", 1) with { Data = new string('x', 100_000) }]);
        for (var index = 0; index < 200; index++)
        {
            history.Add(turn);
            Assert.True(history.Turns.Count <= 5);
            Assert.True(history.PayloadBytes <= ReplayHistory.EstimatePayloadBytes(turn) * 5);
        }
        Assert.Equal(195, history.EvictedExchanges);
        Assert.Equal(5, history.EventCount);
    }

    /// <summary>Zero limits disable archives and invalid limits cannot silently disable eviction.</summary>
    [Fact]
    public void Retention_ValidatesLimitsAndAllowsZero()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReplayHistory(new() { MaxArchivedExchanges = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReplayHistory(new() { MaxArchivedPayloadBytes = -1 }));
        using var history = new ReplayHistory(new() { MaxArchivedExchanges = 0 });
        history.Add(new("test", "hello", "Chat", "reply", null, []));
        Assert.Empty(history.Turns);
        Assert.Equal(1, history.EvictedExchanges);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task VendorChange_StartsFreshConversationAndPreservesDraftAndPreferences(HttpStatusCode resetStatus)
    {
        using var handler = new ReplayHandler { ResetStatus = resetStatus };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://test") };
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.HostKey = "default";
        view.Roster.SetAgents([new AgentInfo("Chat", "chat", []), new AgentInfo("Research", "research", [])]);
        view.Roster.SetVendors([new VendorInfo("chatgpt", "ChatGPT", "model", [new VendorModeInfo("Chat", "Chat")])]);
        using var run = new FlowRunController(new AiServiceClient(http), view, new());
        var page = new AgenticLab.Web.Components.Pages.Flow();
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(AgenticLab.Web.Components.Pages.Flow).GetField("_view", members)!.SetValue(page, view);
        typeof(AgenticLab.Web.Components.Pages.Flow).GetField("_run", members)!.SetValue(page, run);
        var changeVendor = typeof(AgenticLab.Web.Components.Pages.Flow).GetMethod("SetVendorAsync", members)!;
        Task ChangeVendorAsync(string key) => (Task)changeVendor.Invoke(page, [key])!;
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.Changed += () =>
        {
            if (!run.Running) finished.TrySetResult();
            return Task.CompletedTask;
        };
        async Task SendAsync(string message)
        {
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            view.Message = message;
            await run.SendAsync();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        await SendAsync("first");
        var previousId = Assert.Single(handler.ConversationIds);
        view.SelectedAgent = "Research";
        await run.Catalogs.OnAgentChangedAsync();
        await SendAsync("agent-only follow-up");
        Assert.All(handler.ConversationIds, actual => Assert.Equal(previousId, actual));
        view.Cursor.SelectStage(run.Projections.Exchanges[0].Id, 1);
        view.Message = "unsent draft";
        view.Workspace = "test workspace";
        view.Layout.LeftPanelWidth = 410;
        view.Diagram.ApplyPreset(DiagramPreset.Technical);
        view.Details.Open(HostDetailSection.Context);
        await ChangeVendorAsync("default");
        Assert.Equal(0, handler.Resets);
        Assert.Equal(2, run.Projections.Exchanges.Count);

        await ChangeVendorAsync("chatgpt");
        Assert.Equal(previousId, Assert.Single(handler.ResetIds));
        Assert.Equal("chatgpt", view.HostKey);
        Assert.Equal("Chat", view.SelectedAgent);
        Assert.Empty(run.Projections.Exchanges);
        Assert.Empty(run.Turns);
        Assert.Empty(run.Events);
        Assert.False(run.Replay.Replaying);
        Assert.False(run.Replay.DisplayPromptSignature.HasCurrent);
        Assert.Equal("unsent draft", view.Message);
        Assert.Equal("test workspace", view.Workspace);
        Assert.Equal(410, view.Layout.LeftPanelWidth);
        Assert.Equal(DiagramPreset.Technical, view.Diagram.Preset);
        Assert.Equal(HostDetailSection.Context, view.Details.Section);
        Assert.Equal(resetStatus != HttpStatusCode.NoContent, run.Error is not null);

        await SendAsync("fresh");
        var freshId = handler.ConversationIds[^1];
        Assert.NotEqual(previousId, freshId);
        await ChangeVendorAsync("default");
        await SendAsync("back again");
        Assert.NotEqual(previousId, handler.ConversationIds[^1]);
        Assert.NotEqual(freshId, handler.ConversationIds[^1]);
    }

    private sealed class ReplayHandler : HttpMessageHandler
    {
        internal string Reply { get; init; } = "answer";
        /// <summary>
        /// Model round-trips to emit before the final step, each with its own <c>llm-response</c> carrying
        /// <see cref="Usage"/>, as the service does for completed calls. Zero keeps the bare request + final.
        /// </summary>
        internal int ModelCalls { get; init; }
        internal ModelCallUsage? Usage { get; set; }
        internal int Resets { get; private set; }
        internal HttpStatusCode ResetStatus { get; init; } = HttpStatusCode.NoContent;
        internal List<string> ResetIds { get; } = [];
        internal List<string> ConversationIds { get; } = [];
        internal List<string?> Models { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/chat/reset")
            {
                Resets++;
                using var reset = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                ResetIds.Add(reset.RootElement.GetProperty("conversationId").GetString()!);
                return new HttpResponseMessage(ResetStatus);
            }
            if (request.RequestUri.AbsolutePath == "/harness")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"prompt\":\"test harness\"}") };
            Assert.Equal("/chat/stream", request.RequestUri.AbsolutePath);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            ConversationIds.Add(payload.RootElement.GetProperty("conversationId").GetString()!);
            var model = payload.RootElement.TryGetProperty("model", out var requested) ? requested.GetString() : null;
            Models.Add(model);
            FlowEvent[] events =
            [
                Event(1, "llm-request", 1) with
                {
                    Data = model is null
                        ? """{"instructions":"rules","messages":[{"role":"user","contents":[{"text":"hello"}]}]}"""
                        : $$"""{"model":"{{model}}","instructions":"rules","messages":[{"role":"user","contents":[{"text":"hello"}]}]}""",
                },
                Event(2, "final", 1) with
                { Detail = Reply, Data = Reply, Run = model is null ? null : new RunSummary(model, 1200, 600, 212, 2, 1) },
            ];
            if (ModelCalls > 0)
            {
                var (sent, final) = (events[0], events[1]);
                events =
                [
                    .. Enumerable.Range(1, ModelCalls).SelectMany(turn => new[]
                    {
                        sent with { Sequence = turn * 2 - 1, Turn = turn },
                        Event(turn * 2, "llm-response", turn) with { Usage = Usage },
                    }),
                    final with { Sequence = ModelCalls * 2 + 1, Turn = ModelCalls },
                ];
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(string.Concat(events.Select(stage => $"event: flow\ndata: {JsonSerializer.Serialize(stage)}\n\n"))),
            };
        }
    }

    [Fact]
    public void ExampleHosts_AcceptArbitraryRegisteredKeysWithoutEnumChanges()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetVendors([
            new("default", "Default", "", []),
            new("chatgpt", "ChatGPT", "demo", []),
            new("parcel-operations", "Parcel operations", "Configured model", [new("ParcelCoordinator", "Coordinator")], "parcels", true),
        ]);
        view.Roster.SetAgents([new("ParcelCoordinator", "A test extension", [])]);
        Assert.DoesNotContain(view.Roster.AvailableHosts, host => host.Key == "parcel-operations");
        view.Roster.SetExamples([new("parcels", "Parcel operations", ["parcel-operations"], ["ParcelCoordinator"], true)
        {
            ToolRisks = new Dictionary<string, AgenticLab.Extensibility.Examples.ExampleToolRisk>
            {
                ["StoreParcel"] = new("Medium", "Updates the isolated parcel record."),
            },
        }]);
        Assert.Contains(view.Roster.AvailableHosts, host => host.Key == "parcel-operations");
        var previousVersion = view.ConfigurationVersion;
        view.HostKey = "parcel-operations";
        view.SelectedAgent = "ParcelCoordinator";
        Assert.Equal("risk-medium", view.Agent.ToolRiskClass("StoreParcel"));
        Assert.Contains("isolated parcel record", view.Agent.ToolRiskTitle("StoreParcel"));
        Assert.True(view.ConfigurationVersion > previousVersion);
        Assert.Equal("parcel-operations", view.VendorKey);
        Assert.Equal("Parcel operations", view.Harness.Label);
        Assert.Equal("ParcelCoordinator", view.Roster.VendorDefaultAgent);
        Assert.Equal("parcel-operations", view.Roster.RestoreHost("parcel-operations"));
        view.Roster.SetExamples([]);
        Assert.Equal("default", view.Roster.RestoreHost("parcel-operations"));
    }

    [Theory]
    [InlineData("ClaudeCode", "claude-code")]
    [InlineData("ChatGpt", "chatgpt")]
    [InlineData("Microsoft365", "microsoft365")]
    [InlineData("another-community-host", "another-community-host")]
    public void ExampleHosts_NormalizeLegacyPreferencesAndPreserveNewKeys(string stored, string expected)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        view.Roster.SetExamples([
            new AgenticLab.Examples.ChatGpt.ChatGptExample().Manifest,
            new AgenticLab.Examples.ClaudeCode.ClaudeCodeExample().Manifest,
            new Copilot365Example().Manifest,
        ]);
        view.Roster.SetVendors([
            new("default", "Default", "", []),
            new(expected, "Available example", "demo", []),
        ]);
        Assert.Equal(expected, view.Roster.RestoreHost(stored));
        view.Roster.SetVendors([new("default", "Default", "", [])]);
        Assert.Equal("default", view.Roster.RestoreHost(stored));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("ChatGpt")]
    [InlineData("ClaudeCode")]
    [InlineData("Microsoft365")]
    public void ExampleHosts_InitialAndUnavailableSelectionsUseDefault(string? stored)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        Assert.Equal("default", view.HostKey);
        Assert.Equal("default", view.Roster.RestoreHost(stored));
        view.Roster.SetExamples([new AgenticLab.Examples.ChatGpt.ChatGptExample().Manifest]);
        view.Roster.SetVendors([new("default", "Default", "", [])]);
        Assert.Equal("default", Assert.Single(view.Roster.AvailableHosts).Key);
        Assert.Equal("default", view.Roster.RestoreHost(stored));
        Assert.Null(view.Roster.CurrentHostPresentation);
    }

    [Fact]
    public void ExampleHosts_BrandingFollowsHostOwnershipNotSharedAgentOwnership()
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        var manifests = new[]
        {
            new AgenticLab.Examples.Claude.ClaudeExample().Manifest,
            new Copilot365Example().Manifest,
            new AgenticLab.Examples.Gemini.GeminiExample().Manifest,
            new AgenticLab.Examples.ClaudeCode.ClaudeCodeExample().Manifest,
            new AgenticLab.Examples.Copilot.CopilotExample().Manifest,
            new AgenticLab.Examples.ChatGpt.ChatGptExample().Manifest,
        };
        view.Roster.SetExamples(manifests);
        view.Roster.SetVendors([
            .. manifests.Select(manifest => new VendorInfo(manifest.HostKeys[0], manifest.DisplayName, "demo", [], manifest.Id)),
            new("community", "Community", "demo", []),
            new("default", "Default", "", []),
        ]);
        Assert.Equal(new[] { "default", "chatgpt", "gemini", "copilot", "claude-code", "claude", "microsoft365", "community" },
            view.Roster.AvailableHosts.Select(host => host.Key));
        view.HostKey = "claude";
        view.SelectedAgent = AgenticLab.Extensibility.Agents.SharedAgentNames.Chat;
        Assert.Null(view.Roster.CurrentExample);
        Assert.Equal("claude", view.Roster.CurrentHostPresentation?.ProductConceptId);
        Assert.Equal("_content/AgenticLab.Examples.Claude/host.svg", view.Roster.CurrentHostPresentation?.IconPath);
        Assert.Equal("claude", view.Roster.RestoreHost("CLAUDE"));
        view.HostKey = "community";
        Assert.Null(view.Roster.CurrentHostPresentation);
        Assert.Equal("community", view.Roster.RestoreHost("community"));
        view.Roster.SetExamples([]);
        Assert.Null(view.Roster.PresentationFor("claude"));
        Assert.Contains(view.Roster.AvailableHosts, host => host.Key == "claude");
        view.Roster.SetVendors([new("community", "Community", "demo", [])]);
        Assert.Equal("community", view.Roster.RestoreHost("missing"));
    }

    [Theory]
    [InlineData("Microsoft365")]
    [InlineData("microsoft365")]
    public void ExampleHosts_Copilot365IsOptionalAndRetainsSavedSelections(string stored)
    {
        var view = new FlowViewState(new ConceptCatalog(new ReplayEnvironment(), NullLogger<ConceptCatalog>.Instance));
        VendorInfo[] builtInHosts = [new("default", "Default", "", []), new("chatgpt", "ChatGPT", "demo", [])];
        view.Roster.SetVendors(builtInHosts);
        Assert.Equal("default", view.Roster.RestoreHost(stored));
        Assert.DoesNotContain(view.Roster.AvailableHosts, host => host.Key == "microsoft365");
        Assert.Null(VendorCatalog.ActiveResource("SendMail"));
        Assert.Equal(ToolRisk.Low, ToolRiskCatalog.Classify("SendMail"));

        var manifest = new Copilot365Example().Manifest;
        view.Roster.SetExamples([manifest]);
        view.Roster.SetVendors([.. builtInHosts,
            new("microsoft365", "Copilot 365", "demo", [new("M365Copilot", "chat")], "copilot365", false)]);
        view.Roster.SetAgents([new("M365Copilot", "Workplace sample", ["SendMail"])]);
        view.HostKey = view.Roster.RestoreHost(stored);
        view.SelectedAgent = "M365Copilot";
        Assert.Equal("microsoft365", view.HostKey);
        Assert.Equal("M365Copilot", view.Roster.VendorDefaultAgent);
        Assert.Same(manifest, view.Roster.CurrentExample);
        Assert.Equal("risk-medium", view.Agent.ToolRiskClass("SendMail"));
        Assert.Contains("never sends real email", view.Agent.ToolRiskTitle("SendMail"));
        Assert.Contains("SendMail", Assert.Single(view.Roster.ExampleResources).ToolNames);

        view.Roster.SetExamples([]);
        view.Roster.SetVendors(builtInHosts);
        Assert.Equal("default", view.Roster.RestoreHost(stored));
        Assert.Null(view.Roster.RiskFor("SendMail"));
        Assert.Empty(view.Roster.ExampleResources);
    }

    private sealed class ReplayEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "AgenticLab.Web.Tests";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    /// <summary>Eviction removes whole oldest exchanges, leaving retained captures intact.</summary>
    [Fact]
    public void Retention_KeepsNewestWholeExchanges()
    {
        using var history = new ReplayHistory(new() { MaxArchivedExchanges = 2 });
        var first = new ConversationTurn("one", "first", "Chat", "reply", null, [Event(1, "final", 1)]);
        var second = first with { Id = "two" };
        var third = first with { Id = "three" };
        history.Add(first);
        history.Add(second);
        history.Add(third);

        Assert.Equal(["two", "three"], history.Turns.Select(turn => turn.Id));
        Assert.Same(second, history.Turns[0]);
        Assert.Same(third, history.Turns[1]);
        Assert.Equal(1, history.EvictedExchanges);
        Assert.Equal(2, history.EventCount);
        Assert.Equal(ReplayHistory.EstimatePayloadBytes(second) + ReplayHistory.EstimatePayloadBytes(third), history.PayloadBytes);
    }

    /// <summary>The byte budget includes structured arguments and permits an exact-boundary capture.</summary>
    [Fact]
    public void Retention_EnforcesPayloadBudgetAndDropsOversizedArchive()
    {
        var turn = new ConversationTurn("one", "hello", "Chat", "reply", null,
            [Delegation(1, "call", "research", new string('x', 100))]);
        var bytes = ReplayHistory.EstimatePayloadBytes(turn);
        Assert.True(bytes > 200);
        using var history = new ReplayHistory(new() { MaxArchivedPayloadBytes = bytes });
        history.Add(turn);
        Assert.Single(history.Turns);
        history.Add(turn with { Id = "two" });
        Assert.Equal("two", Assert.Single(history.Turns).Id);
        history.Add(turn with { Message = new string('x', (int)bytes) });
        Assert.Empty(history.Turns);
        Assert.Equal(0, history.PayloadBytes);
        Assert.Equal(0, history.EventCount);
        Assert.Equal(3, history.EvictedExchanges);
    }

    /// <summary>New conversation and disposal release retained data and reset the local eviction count.</summary>
    [Fact]
    public void Retention_ClearAndDisposeReleaseArchives()
    {
        using var history = new ReplayHistory(new() { MaxArchivedExchanges = 1 });
        var turn = new ConversationTurn("one", "hello", "Chat", "reply", null, []);
        history.Add(turn);
        history.Add(turn with { Id = "two" });
        history.Clear();
        Assert.Empty(history.Turns);
        Assert.Equal(0, history.EvictedExchanges);
        Assert.Equal(0, history.PayloadBytes);
        history.Add(turn);
        history.Dispose();
        Assert.Empty(history.Turns);
        Assert.Equal(0, history.PayloadBytes);
        Assert.Throws<ObjectDisposedException>(() => history.Add(turn));
    }

    [Fact]
    public void HostDetails_A2AInspectsOnlyTheSelectedAgentAndCausalCapture()
    {
        A2AChip[] roster = [new("research", "Research description"), new("poet", "Poetry description")];
        var question = "Full question\n" + new string('q', 400);
        var answer = "Full answer\n" + new string('a', 400);
        var call = Delegation(2, "research-call", "research", question);
        var result = Event(3, "tool-result", 1, "research-call") with { Data = answer };
        var other = Delegation(4, "poet-call", "poet", "Unrelated request");
        var exchange = ExecutionReplayBuilder.Build([new ConversationTurn("a2a", "hello", "Orchestrator", "done", null,
            [Event(1, "received", 0), call, result, other], A2AAgents: roster)], -1)[0];
        const string source = "Captured exchange 1";
        var atCall = A2AFlowBuilder.Build(roster, ExecutionReplayBuilder.PrefixThrough(exchange, 2), false);
        var details = HostDetailsBuilder.BuildA2A(atCall, "RESEARCH", true, source);
        Assert.Contains(details, block => block.Title == "Description" && block.Text == "Research description");
        Assert.Contains(details, block => block.Title == "Status" && block.Text == "Delegation requested");
        Assert.Contains(details, block => block.Title == "Request" && block.Text == question && block.Source == source);
        Assert.Contains(details, block => block.Title == "Result" && block.Text == "No result captured at this position.");
        Assert.DoesNotContain(details, block => block.Text == answer || block.Text.Contains("Poetry") || block.Text == "Unrelated request");
        Assert.Contains(details, block => block.Title == "Remote configuration" && block.Text.Contains("not exposed"));

        var atResult = A2AFlowBuilder.Build(roster, ExecutionReplayBuilder.PrefixThrough(exchange, 3), false);
        details = HostDetailsBuilder.BuildA2A(atResult, "research", true, source);
        Assert.Contains(details, block => block.Title == "Result" && block.Text == answer && block.Source == source);
        var otherDetails = HostDetailsBuilder.BuildA2A(atResult, "poet", true, source);
        Assert.Contains(otherDetails, block => block.Title == "Status" && block.Text == "Available");
        Assert.DoesNotContain(otherDetails, block => block.Text == question || block.Text == answer);
    }

    [Fact]
    public void HostDetails_A2ACatalogueLinksAgentsAndHandlesMissingData()
    {
        var display = A2AFlowBuilder.Build([new("research", "Research description"), new("poet", "Poetry description")], [], false);
        var catalogue = HostDetailsBuilder.BuildA2A(display, null, true, "Discovered A2A agent");
        Assert.Equal(["research", "poet"], catalogue.Select(block => block.A2AAgentName));
        var missing = Assert.Single(HostDetailsBuilder.BuildA2A(display, "removed", true, "Discovered A2A agent"));
        Assert.Contains("not available", missing.Text);
        Assert.Equal("No connected agents available.", Assert.Single(HostDetailsBuilder.BuildA2A(A2AFlowView.Empty, null, true, "Discovery")).Text);
        Assert.Equal("Not applicable to this agent.", Assert.Single(HostDetailsBuilder.BuildA2A(A2AFlowView.Empty, null, false, "Discovery")).Text);
    }

    /// <summary>Each result answers its own call, including repeated and interleaved targets.</summary>
    [Fact]
    public void A2A_PairsCallsAndDoesNotRevealFutureResults()
    {
        A2AChip[] roster = [new("research", "Research"), new("poet", "Poetry")];
        var first = Delegation(3, "first", " RESEARCH ", "First\nquestion");
        var second = Delegation(5, "second", "poet", "Write a poem");
        var repeated = Delegation(6, "third", "research", "Another question");
        var result = Event(7, "tool-result", 1, "first") with { Data = "First answer" };
        var exchange = ExecutionReplayBuilder.Build([new ConversationTurn("a", "hello", "Orchestrator", "done", null,
            [Event(2, "llm-request", 1), first, Event(4, "llm-response", 1), second, repeated, result], A2AAgents: roster)], -1)[0];

        var atCall = A2AFlowBuilder.Build(exchange.A2AAgents!, ExecutionReplayBuilder.PrefixThrough(exchange, 3), false);
        Assert.Equal("research", atCall.ActiveAgent);
        Assert.Equal("send", atCall.Direction);
        Assert.Equal("First\nquestion", atCall.Agents[0].Question);
        Assert.Null(atCall.Agents[0].Result);
        Assert.Equal("Available", atCall.Agents[1].Status);
        var atResult = A2AFlowBuilder.Build(exchange.A2AAgents!, ExecutionReplayBuilder.PrefixThrough(exchange, 7), false);
        Assert.Equal("research", atResult.ActiveAgent);
        Assert.Equal("recv", atResult.Direction);
        Assert.Equal("First\nquestion", atResult.Agents[0].Question);
        Assert.Equal("First answer", atResult.Agents[0].Result);
        Assert.Null(atResult.Agents[1].Result);
        Assert.Equal("poet", exchange.A2AAgents![1].Name);
    }

    /// <summary>Unknown or legacy targets do not activate a discovered agent; stopped calls stay incomplete.</summary>
    [Fact]
    public void A2A_DegradesWithoutInventingActivity()
    {
        A2AChip[] roster = [new("research", "Research")];
        var unknown = A2AFlowBuilder.Build(roster, [Delegation(1, "a", "unknown", "question")], false);
        Assert.Null(unknown.ActiveAgent);
        Assert.Equal("Available", unknown.Agents[0].Status);
        Assert.Null(A2AFlowBuilder.Build(roster, [Event(1, "tool-call", 1)], false).ActiveAgent);
        var malformed = Delegation(1, "a", "research", "question") with
        { ToolCall = new("DelegateToAgent", System.Text.Json.JsonSerializer.SerializeToElement("invalid")) };
        Assert.Null(A2AFlowBuilder.Build(roster, [malformed], false).ActiveAgent);
        var stopped = A2AFlowBuilder.Build(roster, [Delegation(1, "a", "research", "question")], true);
        Assert.Equal("No result captured", stopped.Agents[0].Status);
    }

    private static FlowEvent Delegation(int sequence, string callId, string agentName, string question) =>
        new(sequence, "tool-call", "LLM → Tool: DelegateToAgent", null, 1, CallId: callId,
            ToolCall: new("DelegateToAgent", System.Text.Json.JsonSerializer.SerializeToElement(new { agentName, question })));

    /// <summary>Unrelated functions and unmatched results never borrow a known agent's identity.</summary>
    [Fact]
    public void A2A_RequiresADelegationCallAndMatchingId()
    {
        A2AChip[] roster = [new("research", "Research")];
        var call = Delegation(1, "a", "research", "question");
        var unrelated = call with { ToolCall = call.ToolCall! with { Name = "Calculate" } };
        Assert.Null(A2AFlowBuilder.Build(roster, [unrelated], false).ActiveAgent);
        var mismatch = Event(2, "tool-result", 1, "other") with { Data = "Unrelated result" };
        var display = A2AFlowBuilder.Build(roster, [call, mismatch], false);
        Assert.Null(display.ActiveAgent);
        Assert.Null(display.Agents[0].Result);
        Assert.Equal("Delegation requested", display.Agents[0].Status);
    }

    /// <summary>Old payloads remain readable and metadata does not change prompt/context accounting.</summary>
    [Fact]
    public void A2A_MetadataIsOptionalAndExcludedFromPromptSize()
    {
        var legacy = System.Text.Json.JsonSerializer.Deserialize<FlowEvent>(
            """{"Sequence":1,"Kind":"tool-call","Label":"Tool call","Detail":null}""")!;
        Assert.Null(legacy.ToolCall);
        var call = Delegation(3, "a", "research", "question");
        var request = Event(2, "llm-request", 1) with
        { Data = """{"instructions":"rules","messages":[{"role":"user","contents":[{"text":"hello"}]}]}""" };
        var before = PromptSignatureBuilder.Build([("test", (IReadOnlyList<FlowEvent>)[request, call with { ToolCall = null }])]);
        var after = PromptSignatureBuilder.Build([("test", (IReadOnlyList<FlowEvent>)[request, call])]);
        Assert.Equal(before.CurrentChars, after.CurrentChars);
    }

    /// <summary>A round-trip reads request → response → the calls it asked for → their results.</summary>
    [Fact]
    public void Turn_OrdersStagesCausally()
    {
        var exchange = Build(
            Event(1, "received", turn: 0),
            // The capture emits tool calls while the response is still streaming.
            Event(2, "llm-request", turn: 1),
            Event(3, "tool-call", turn: 1, callId: "a"),
            Event(4, "llm-response", turn: 1),
            Event(5, "tool-result", turn: 1, callId: "a"),
            Event(6, "final", turn: 1));

        var turn = Assert.Single(exchange.Turns);
        Assert.Equal(1, turn.Number);
        Assert.Equal(
            ["llm-request", "llm-response", "tool-call", "tool-result"],
            turn.Stages.Select(s => s.Kind).ToArray());
    }

    /// <summary>Intake and delivery belong to the exchange, not to the round-trip they land in.</summary>
    [Fact]
    public void IntakeAndDelivery_SitOutsideTheTurns()
    {
        var exchange = Build(
            Event(1, "received", turn: 0),
            Event(2, "llm-request", turn: 1),
            Event(3, "llm-response", turn: 1),
            Event(4, "final", turn: 1));

        Assert.Equal("received", Assert.Single(exchange.Intake).Kind);
        Assert.Equal("final", Assert.Single(exchange.Outcome).Kind);
        Assert.DoesNotContain(exchange.Turns.SelectMany(t => t.Stages), s => s.Kind is "received" or "final");
    }

    /// <summary>Each round-trip keeps its own response, so a multi-turn run is fully inspectable.</summary>
    [Fact]
    public void MultipleTurns_EachKeepItsOwnStages()
    {
        var exchange = Build(
            Event(1, "received", turn: 0),
            Event(2, "llm-request", turn: 1),
            Event(3, "llm-response", turn: 1),
            Event(4, "tool-result", turn: 1, callId: "a"),
            Event(5, "llm-request", turn: 2),
            Event(6, "llm-response", turn: 2),
            Event(7, "final", turn: 2));

        Assert.Equal([1, 2], exchange.Turns.Select(t => t.Number).ToArray());
        Assert.Equal(2, exchange.Turns.Count(t => t.Stages.Any(s => s.Kind == "llm-response")));
    }

    /// <summary>Stepping walks intake, then each round-trip in order, then delivery.</summary>
    [Fact]
    public void Stages_FlattenInDisplayOrder()
    {
        var exchange = Build(
            Event(1, "received", turn: 0),
            Event(2, "llm-request", turn: 1),
            Event(3, "llm-response", turn: 1),
            Event(4, "llm-request", turn: 2),
            Event(5, "llm-response", turn: 2),
            Event(6, "final", turn: 2));

        Assert.Equal([1, 2, 3, 4, 5, 6], exchange.Stages.Select(s => s.Sequence).ToArray());
    }

    /// <summary>A run that never delivered an answer is reported as stopped, not completed.</summary>
    [Fact]
    public void Status_DistinguishesPartialRuns()
    {
        Assert.Equal(ExchangeStatus.Completed, Build(Event(1, "final", turn: 1)).Status);
        Assert.Equal(ExchangeStatus.Stopped, Build(Event(1, "llm-request", turn: 1)).Status);
        Assert.Equal(ExchangeStatus.Running, BuildLive(Event(1, "llm-request", turn: 1)).Status);
        Assert.Equal(ExchangeStatus.Failed, ExecutionReplayBuilder.Build(
            [new ConversationTurn("x", "hi", "Agent", string.Empty, "boom", [Event(1, "error", turn: 0)])], -1)[0].Status);
    }

    /// <summary>An exchange with nothing captured yet is still listed, so a fresh send is visible.</summary>
    [Fact]
    public void ExchangeWithNoStages_IsStillListed()
    {
        var exchange = BuildLive();

        Assert.Empty(exchange.Stages);
        Assert.Empty(exchange.Turns);
        Assert.Equal(ExchangeStatus.Running, exchange.Status);
    }

    /// <summary>The recorded agent and vendor are the ones the run used, not the current selection.</summary>
    [Fact]
    public void Exchange_KeepsTheSettingsItRanWith()
    {
        var exchange = ExecutionReplayBuilder.Build(
            [new ConversationTurn("x", "hi", "Coder", "done", null, [], "claude-code", "C:/repo")], -1)[0];

        Assert.Equal("Coder", exchange.Agent);
        Assert.Equal("claude-code", exchange.Vendor);
        Assert.Equal("C:/repo", exchange.Workspace);
    }

    /// <summary>
    /// Every round-trip now emits a response, so the one that asked for a tool must say so rather than
    /// being labelled as text.
    /// </summary>
    [Theory]
    [InlineData("{\n  \"text\": null,\n  \"toolCalls\": [\n    { \"name\": \"SearchWiki\" }\n  ]\n}", "\U0001F527 function call")]
    [InlineData("{\n  \"text\": null,\n  \"toolCalls\": [\n    { \"name\": \"A\" },\n    { \"name\": \"B\" }\n  ]\n}", "\U0001F527 2 function calls")]
    [InlineData("{\n  \"text\": \"Here is the answer\",\n  \"toolCalls\": null\n}", "\U0001F4AC text")]
    [InlineData("{\n  \"text\": \"Looking that up\",\n  \"toolCalls\": [\n    { \"name\": \"SearchWiki\" }\n  ]\n}", "\U0001F527 function call")]
    public void ResponseHint_NamesWhatTheResponseActuallyCarried(string data, string expected)
    {
        var response = new FlowEvent(1, "llm-response", "LLM → Harness", null, 1, data);

        Assert.Equal(expected, FlowEventMapping.ResponseHintFor(response));
    }

    /// <summary>A captured response holding neither text nor calls must not claim either.</summary>
    [Fact]
    public void ResponseHint_IsAbsentForAnEmptyResponse()
    {
        var response = new FlowEvent(1, "llm-response", "LLM → Harness", null, 1, "{\n  \"text\": null,\n  \"toolCalls\": null\n}");

        Assert.Null(FlowEventMapping.ResponseHintFor(response));
    }

    /// <summary>Replay Context follows displayed order, not capture sequence, and never leaks later results.</summary>
    [Fact]
    public void Context_UsesCausalPrefixAndCapturedSize()
    {
        const string request = """{"instructions":"rules","messages":[{"role":"user","contents":[{"text":"question"}]}]}""";
        var exchanges = ExecutionReplayBuilder.Build(
            [new ConversationTurn("x", "Actual question", "Agent", "Future answer", null,
                [Event(1, "received", 0) with { Data = "Agent: Agent" },
                 Event(2, "llm-request", 1) with { Data = request },
                 Event(3, "tool-call", 1),
                 Event(4, "llm-response", 1) with { Data = """{"text":"Looking up"}""" },
                 Event(5, "tool-result", 1) with { Data = "Future result" },
                 Event(6, "final", 1) with { Data = "Future answer" }])], -1);

        var intake = ExecutionReplayBuilder.ContextAt(exchanges, "x", 1);
        Assert.Equal("Actual question", Assert.Single(intake.Current).Preview);
        Assert.Null(intake.Chars);
        var sent = ExecutionReplayBuilder.ContextAt(exchanges, "x", 2);
        Assert.Equal(13, sent.Chars);
        Assert.Single(sent.Current);
        var call = ExecutionReplayBuilder.ContextAt(exchanges, "x", 3);
        Assert.Equal(["User message", "Assistant message"], call.Current.Select(entry => entry.Label).ToArray());
        Assert.DoesNotContain(call.Current, entry => entry.Preview.Contains("Future"));
        var response = ExecutionReplayBuilder.ContextAt(exchanges, "x", 4);
        Assert.Equal(response.Current.ToArray(), call.Current.ToArray());
        Assert.Equal(response.Chars, call.Chars);
        var result = ExecutionReplayBuilder.ContextAt(exchanges, "x", 5);
        Assert.Equal("Future result", result.Current[^1].Preview);
        Assert.Equal(call.Chars, result.Chars);
        var final = ExecutionReplayBuilder.ContextAt(exchanges, "x", 6);
        Assert.Equal("Future answer", final.Current[^1].Preview);
        Assert.Equal("agent", final.Current[^1].Source);
    }

    /// <summary>Only exchanges before the selected one contribute history, including empty and failed runs.</summary>
    [Fact]
    public void Context_ExcludesLaterExchangesAndHandlesMissingCapture()
    {
        var exchanges = ExecutionReplayBuilder.Build(
            [new ConversationTurn("first", "First question", "Agent", "First answer", null, [Event(1, "final", 1)]),
             new ConversationTurn("failed", "Failed question", "Agent", "", "Failure", [Event(1, "error", 0)]),
             new ConversationTurn("empty", "Empty question", "Agent", "", null, []),
             new ConversationTurn("later", "Later question", "Agent", "Later answer", null, [Event(1, "final", 1)])], -1);

        var first = ExecutionReplayBuilder.ContextAt(exchanges, "first", 1);
        Assert.Empty(first.History);
        Assert.DoesNotContain(first.Current, entry => entry.Preview.Contains("Later"));
        var failed = ExecutionReplayBuilder.ContextAt(exchanges, "failed", 1);
        Assert.Equal(["First question", "First answer"], failed.History.Select(entry => entry.Preview).ToArray());
        Assert.All(failed.History, entry => Assert.True(entry.History));
        Assert.Equal("agent", failed.History[^1].Source);
        var empty = ExecutionReplayBuilder.ContextAt(exchanges, "empty", null);
        Assert.Empty(empty.Current);
        Assert.Equal("Failure", empty.History[^1].Preview);
        Assert.Null(empty.Chars);
        Assert.Equal(0, empty.BarWidth);
        Assert.Same(ContextSnapshot.Empty, ExecutionReplayBuilder.ContextAt(exchanges, "missing", 1));
        Assert.Empty(ExecutionReplayBuilder.ContextAt(exchanges, "first", 999).Current);
    }

    /// <summary>Signature playback scopes both comparison and growth to the selected causal prefix.</summary>
    [Fact]
    public void Signature_ExcludesFutureRequestsResponsesAndExchanges()
    {
        const string request = """{"instructions":"rules","messages":[{"role":"user","contents":[{"text":"question"}]}]}""";
        const string laterRequest = """{"instructions":"rules","messages":[{"role":"user","contents":[{"text":"question"}]},{"role":"tool","contents":[{"result":"LATER_RESULT"}]}]}""";
        var earlierEvents = new[] { Event(1, "llm-request", 1) with { Data = request }, Event(2, "final", 1) with { Data = "Earlier answer" } };
        var selectedEvents = new[] {
            Event(1, "received", 0),
            Event(2, "llm-request", 1) with { Data = request },
            Event(3, "tool-call", 1),
            Event(4, "llm-response", 1) with { Data = """{"text":"Looking up"}""" },
            Event(5, "tool-result", 1) with { Data = "LATER_RESULT" },
            Event(6, "llm-request", 2) with { Data = laterRequest },
            Event(7, "final", 2) with { Data = "LATER_ANSWER" }
        };
        var exchanges = ExecutionReplayBuilder.Build(
            [new("first", "Earlier question", "Agent", "Earlier answer", null, earlierEvents),
             new("selected", "Selected question", "Agent", "LATER_ANSWER", null, selectedEvents),
             new("future", "FUTURE_EXCHANGE", "Agent", "Future answer", null, earlierEvents)], -1);

        var sent = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 2);
        Assert.Equal(["Earlier question", "Selected question"], sent.Requests.Select(item => item.Label).ToArray());
        Assert.True(sent.HasPrevious);
        Assert.Equal(13, sent.CurrentChars);
        Assert.Equal(0, sent.Current.Single(category => category.Key == "assistant").Chars);
        Assert.Equal(0, sent.Current.Single(category => category.Key == "tool").Chars);
        Assert.Equal(PromptSignatureBuilder.Build([("Earlier question", earlierEvents)]).CurrentChars, sent.PreviousChars);

        var call = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 3);
        var response = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 4);
        Assert.Equal(response.Current.ToArray(), call.Current.ToArray());
        Assert.True(call.CurrentChars > sent.CurrentChars);
        Assert.Equal(0, call.Current.Single(category => category.Key == "tool").Chars);
        var nextRequest = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 6);
        Assert.Equal("LATER_RESULT".Length, nextRequest.Current.Single(category => category.Key == "tool").Chars);
        foreach (var sequence in new[] { 2, 3, 4, 5, 6, 7 })
        {
            var signature = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", sequence);
            Assert.Equal(ExecutionReplayBuilder.ContextAt(exchanges, "selected", sequence).Chars, signature.CurrentChars);
            Assert.Equal(signature.CurrentChars, signature.Requests[^1].ReusedChars + signature.Requests[^1].AddedChars);
            Assert.Equal(2, signature.Requests.Count);
        }
        var completed = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 7);
        var expected = PromptSignatureBuilder.Build([("Earlier question", earlierEvents), ("Selected question", selectedEvents)]);
        Assert.Equal(expected.Current.ToArray(), completed.Current.ToArray());
        Assert.Equal(expected.MatchPercent, completed.MatchPercent);
        Assert.False(ExecutionReplayBuilder.SignatureAt(exchanges, "first", 2).HasPrevious);
    }

    /// <summary>Intake, empty captures and invalid cursors cannot display an older exchange as current.</summary>
    [Fact]
    public void Signature_BeforeRequestIsEmptyEvenWithEarlierHistory()
    {
        var exchanges = ExecutionReplayBuilder.Build(
            [new("first", "Earlier", "Agent", "Answer", null, [Event(1, "llm-request", 1)]),
             new("selected", "Selected", "Agent", "", null, [Event(1, "received", 0)]),
             new("empty", "Empty", "Agent", "", null, [])], -1);
        Assert.Same(PromptSignatureView.Empty, ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 1));
        Assert.Same(PromptSignatureView.Empty, ExecutionReplayBuilder.SignatureAt(exchanges, "empty", null));
        Assert.Same(PromptSignatureView.Empty, ExecutionReplayBuilder.SignatureAt(exchanges, "first", 999));
        Assert.Same(PromptSignatureView.Empty, ExecutionReplayBuilder.SignatureAt(exchanges, "missing", 1));
    }

    /// <summary>
    /// A model turn shows its own call once it has responded; the delivered exchange shows the sum of all its
    /// calls, as the reply's run summary does, and never a partial sum.
    /// </summary>
    [Fact]
    public void Signature_ReportsOneCallAtAModelTurnAndTheExchangeSumOnceDelivered()
    {
        const string request = """{"instructions":"rules","messages":[{"role":"user","contents":[{"text":"question"}]}]}""";
        FlowEvent[] Exchange(ModelCallUsage? first, ModelCallUsage? second) =>
        [
            Event(1, "llm-request", 1) with { Data = request },
            Event(2, "llm-response", 1) with { Usage = first },
            Event(3, "llm-request", 2) with { Data = request },
            Event(4, "llm-response", 2) with { Usage = second },
            Event(5, "final", 2),
        ];
        var exchanges = ExecutionReplayBuilder.Build(
            [new("silent", "No usage reported", "Agent", "Answer", null, Exchange(null, null)),
             new("partial", "One call unreported", "Agent", "Answer", null, Exchange(new(50, 5), null)),
             new("mixed", "Cache reported once", "Agent", "Answer", null, Exchange(new(10, 1, 5), new(20, 2))),
             new("selected", "Selected question", "Agent", "Answer", null, Exchange(new(100, 10, 0), new(220, 30, 96)))], -1);
        PromptSignatureTokens? At(string id, int sequence) => ExecutionReplayBuilder.SignatureAt(exchanges, id, sequence).CurrentRequest?.Tokens;

        Assert.Equal(new PromptSignatureTokens(new(100, 10, 0), 1, Turn: 1), At("selected", 2));
        // The second request is on screen, but its own response is not: the first call's tokens must not stand in.
        Assert.Null(At("selected", 3));
        Assert.Equal(new PromptSignatureTokens(new(220, 30, 96), 1, Turn: 2), At("selected", 4));
        Assert.Equal(new PromptSignatureTokens(new(320, 40, 96), 2), At("selected", 5));

        Assert.Null(At("silent", 5));
        // A call without usage would make the sum smaller than what was used, so no total is shown.
        Assert.Equal(new PromptSignatureTokens(new(50, 5), 1, Turn: 1), At("partial", 2));
        Assert.Null(At("partial", 5));
        // The same holds for the cached part alone: the input and output sums stay.
        Assert.Equal(new PromptSignatureTokens(new(30, 3), 2), At("mixed", 5));

        // Earlier exchanges are delivered, so they show their sums whatever stage is selected.
        var pending = ExecutionReplayBuilder.SignatureAt(exchanges, "selected", 3);
        Assert.Equal(new PromptSignatureTokens(new(30, 3), 2), pending.PreviousRequest?.Tokens);
        Assert.True(pending.HasTokens);
        Assert.False(pending.HasCachedTokens);
        Assert.False(ExecutionReplayBuilder.SignatureAt(exchanges, "silent", 5).HasTokens);
    }

    private static ExecutionExchange Build(params FlowEvent[] events) =>
        ExecutionReplayBuilder.Build([new ConversationTurn("x", "hi", "Agent", "done", null, events)], -1)[0];

    [Fact]
    public void Timeline_MeasuresStartToStartAcrossExchangesWithoutBridgingMissingTimes()
    {
        var start = DateTimeOffset.UnixEpoch;
        var history = TokenHistory.Build([
            BuildLive(Event(1, "llm-response", 1) with { ModelStartedAt = start, ModelDurationMs = 800 }),
            BuildLive(Event(1, "llm-response", 1) with { ModelStartedAt = start.AddSeconds(4) },
                Event(2, "llm-response", 2),
                Event(3, "llm-response", 3) with { ModelStartedAt = start.AddMinutes(30) },
                Event(4, "llm-response", 4) with { ModelStartedAt = start.AddMinutes(29) })
        ], new());
        Assert.Equal(new TimeSpan?[] { null, TimeSpan.FromSeconds(4), null, null, null }, history.Calls.Select(c => c.Gap));
        Assert.Equal(TimeSpan.FromSeconds(4), history.MaxGap);
    }

    [Fact]
    public void Timeline_RoundsAxesIndependentlyAndKeepsWholeTokenTicks()
    {
        Assert.Equal(3000m, TokenHistory.AxisLimit(2699, tokens: true));
        Assert.Equal(35000m, TokenHistory.AxisLimit(30209, tokens: true));
        Assert.Equal(0.05m, TokenHistory.AxisLimit(0.0442765m, tokens: false));
        Assert.Equal(0.05m, TokenHistory.AxisLimit(0.05m, tokens: false));
        Assert.Equal(0.0000005m, TokenHistory.AxisLimit(0.00000049m, tokens: false));
        Assert.Equal(5m, TokenHistory.AxisLimit(2, tokens: true));
        Assert.Equal(0m, TokenHistory.AxisLimit(0, tokens: true));
    }

    [Fact]
    public void Timeline_PricesTwentyPromptsByCapturedModelWithoutDoubleCountingCacheReads()
    {
        var pricing = new TokenPricing
        {
            Models = { ["custom"] = new() { Input = 4, CachedInput = 1, Output = 12 } }
        };
        var exchanges = Enumerable.Range(1, 20).Select(n => BuildLive(
            Event(1, "llm-request", 1) with { Data = n == 1 ? """{"model":"other"}""" : """{"model":"CUSTOM"}""" },
            Event(2, "llm-response", 1) with { Usage = new(n * 1000, 100, n == 1 ? null : (n - 1) * 1000) })
            with { Id = $"exchange-{n}", Number = n }).ToList();

        var history = TokenHistory.Build(exchanges, pricing);
        Assert.Equal(20, history.Calls.Count);
        Assert.True(history.Calls[0].DefaultRates);
        Assert.Equal(0.0028m, history.Calls[0].RunningCost);
        Assert.Equal(0.0062m, history.Calls[1].Cost.Total);
        Assert.Equal(0.009m, history.Calls[1].RunningCost);
        Assert.Equal(new TokenCost(0.078m, 0.19m, 0.0236m), history.Cost);
        Assert.Equal(0.2916m, history.Calls[^1].RunningCost);
        Assert.Equal(0.002m, history.UnknownCost);
        Assert.Equal(0.072m, history.GrowthCost);
    }

    [Fact]
    public void Timeline_SeparatesStartAndGrowthFromUnexplainedUncachedInput()
    {
        var exchange = BuildLive(
            Event(1, "llm-response", 1) with { Usage = new(1000, 20, 0) },
            Event(2, "llm-response", 2) with { Usage = new(1500, 10, 1300) },
            Event(3, "llm-response", 3) with { Usage = new(1300, 40, 0) });
        var history = TokenHistory.Build([exchange], new());
        Assert.Equal(0.002m, history.StartCost);
        Assert.Equal(0.0004m, history.GrowthCost);
        Assert.Equal(0.0026m, history.Cost.Input - history.StartCost - history.GrowthCost);
    }

    private static ExecutionExchange BuildLive(params FlowEvent[] events) =>
        ExecutionReplayBuilder.Build([new ConversationTurn("x", "hi", "Agent", string.Empty, null, events)], 0)[0];

    private static FlowEvent Event(int sequence, string kind, int turn, string? callId = null) =>
        new(sequence, kind, kind, null, turn, "{}", callId);
}
