using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using AgenticLab.Web;
using AgenticLab.Web.Flow;
using AgenticLab.Web.Learning;
using Xunit;

namespace AgenticLab.Web.Tests;

/// <summary>Protects journey permalinks, navigation and references to the shipped learning content.</summary>
public sealed class AgentLearningJourneyTests
{
    /// <summary>Every new request returns to context management; execution checks tools before results or a stop.</summary>
    [Fact]
    public void TurnExample_MapsStepsOntoPersistentLoopNodes()
    {
        var story = new AgentTurnStory();
        Assert.Equal("context", story.Step.LoopNodeId);
        Assert.Equal(
            ["context", "context", "model", "execute", "execute", "context", "model", "answer"],
            story.Scenario.Steps.Select(step => step.LoopNodeId).ToArray());
        foreach (var scenario in AgentTurnStory.Scenarios)
        {
            Assert.All(scenario.Steps, step => Assert.Contains(step.LoopNodeId,
                new[] { "context", "model", "execute", "answer" }));
            Assert.Equal("context", Assert.Single(scenario.Steps, step => step.Id == "request-1").LoopNodeId);
            if (scenario.Id is "cancelled" or "limit")
                Assert.Equal("answer", scenario.Steps[^1].LoopNodeId);
        }
    }

    /// <summary>Only a successful read supplies file content on the next model request.</summary>
    [Fact]
    public void TurnExample_SeparatesToolRequestsExecutionAndContext()
    {
        Assert.DoesNotContain(AgentTurnStory.FirstRequest.Messages, message => message.Text.Contains(AgentTurnStory.FileContent));
        Assert.Equal("path", Assert.Single(AgentTurnStory.ReadTool.Arguments).Name);
        Assert.Equal("meeting-notes.txt", AgentTurnStory.ReadCall.Arguments["path"]);
        foreach (var scenario in AgentTurnStory.Scenarios.Where(item => item.Id is "read" or "denied" or "missing"))
        {
            var request = Assert.Single(scenario.Steps, step => step.Id == "request-2").Request!;
            var result = Assert.Single(request.Messages, message => message.Role == "tool");
            Assert.Equal(AgentTurnStory.ReadCall.Id, result.ToolCallId);
            Assert.Equal(AgentTurnStory.ReadCall, Assert.Single(request.Messages, message => message.ToolCall is not null).ToolCall);
            Assert.Equal(scenario.Id == "read", result.Text == AgentTurnStory.FileContent);
            Assert.Equal(scenario.Id != "denied", scenario.Steps.Any(step => step.ExecutesTool));
            Assert.Equal(scenario.Id == "read" ? "answered" : "incomplete", scenario.Steps[^1].Outcome);
        }
        Assert.Contains("Owner: not stated", AgentTurnStory.Answer);
        Assert.Contains("Deadline: not stated", AgentTurnStory.Answer);
    }

    /// <summary>Cancellation, limits and already-supplied notes require no executed tool.</summary>
    [Theory]
    [InlineData("cancelled", "cancelled")]
    [InlineData("limit", "limit")]
    [InlineData("provided", "answered")]
    public void TurnExample_NoToolBranchesHaveExplicitOutcomes(string id, string outcome)
    {
        var scenario = AgentTurnStory.Scenarios.Single(item => item.Id == id);
        Assert.DoesNotContain(scenario.Steps, step => step.ExecutesTool);
        Assert.Single(scenario.Steps, step => step.Request is not null);
        Assert.Equal(outcome, scenario.Steps[^1].Outcome);
        if (id == "provided")
        {
            Assert.Contains(scenario.Steps[1].Request!.Messages, message => message.Text.Contains(AgentTurnStory.FileContent));
            Assert.Empty(scenario.Steps[1].Request!.Tools);
        }
    }

    /// <summary>Scenario changes reset the sequence; restart preserves the selected case.</summary>
    [Fact]
    public void TurnExample_NavigationIsBoundedAndScenarioLocal()
    {
        var story = new AgentTurnStory();
        story.Move(int.MinValue);
        Assert.Equal(0, story.Beat);
        Assert.False(story.CanPrevious);
        story.Complete();
        Assert.True(story.ShowAll);
        Assert.False(story.CanNext);
        story.Select("denied");
        Assert.Equal(0, story.Beat);
        Assert.False(story.ShowAll);
        story.Move(int.MaxValue);
        Assert.Equal(story.Scenario.Steps.Count - 1, story.Beat);
        Assert.False(story.ShowAll);
        story.Complete();
        story.Move(int.MaxValue);
        Assert.False(story.ShowAll);
        story.Restart();
        Assert.Equal("denied", story.Scenario.Id);
        Assert.Equal(0, story.Beat);
        story.Select("unknown");
        Assert.Equal("denied", story.Scenario.Id);
        Assert.All(AgentTurnStory.Scenarios, scenario =>
        {
            Assert.Equal(scenario.Steps.Count, scenario.Steps.Select(step => step.Id).Distinct().Count());
            Assert.All(scenario.Steps, step => Assert.False(string.IsNullOrWhiteSpace(step.Explanation)));
        });
    }

    /// <summary>The teaching vocabulary separates model decisions from harness-managed execution.</summary>
    [Fact]
    public void AgentDefinition_DistinguishesHostAndModel()
    {
        var stage = AgentLearningJourney.Resolve("model-to-agent");
        Assert.Contains("Agent = Harness + Model", stage.Takeaway);
        Assert.Equal("Harness", AgentLearningJourney.Node("harness").Title);
        Assert.Equal("Context", AgentLearningJourney.Resolve("inside-the-harness").Title);
        Assert.Equal("Execution", AgentLearningJourney.Node("loop-execute").Title);
        Assert.Contains("Generates responses", AgentLearningJourney.Node("model").Detail);
    }

    /// <summary>Lessons build outward from the model's limits; existing identifiers keep their permalinks.</summary>
    [Fact]
    public void Stages_PreserveOrderedPermalinks()
    {
        Assert.Equal(
            ["why-agents", "model-limits", "prompts",
             "model-to-agent", "tool-calling", "agent-loop", "checks-and-limits", "chat-workflow-agent",
             "inside-the-harness", "context-sources", "context-window", "memory",
             "wider-ecosystem", "mcp-servers", "delegation",
             "customizing", "skills", "anatomy-of-agent", "agents-everywhere",
             "engineering-layers", "long-running-work", "several-agents",
             "where-to-run", "run-and-improve",
             "what-can-go-wrong"],
            AgentLearningJourney.Stages.Select(stage => stage.Id).ToArray());
    }

    /// <summary>Eight chapters group their subtopics without changing the reading order.</summary>
    [Fact]
    public void Hierarchy_GroupsSubtopicsWithoutChangingReadingOrder()
    {
        Assert.Equal(
            ["why-agents", "model-to-agent", "inside-the-harness", "wider-ecosystem", "customizing", "engineering-layers", "where-to-run", "what-can-go-wrong"],
            AgentLearningJourney.RootStages.Select(stage => stage.Id).ToArray());
        Assert.Equal(["model-limits", "prompts"], Children("why-agents"));
        Assert.Equal(["tool-calling", "agent-loop", "checks-and-limits", "chat-workflow-agent"], Children("model-to-agent"));
        Assert.Equal(["context-sources", "context-window", "memory"], Children("inside-the-harness"));
        Assert.Equal(["mcp-servers", "delegation"], Children("wider-ecosystem"));
        Assert.Equal(["skills", "anatomy-of-agent", "agents-everywhere"], Children("customizing"));
        Assert.Equal(["long-running-work", "several-agents"], Children("engineering-layers"));
        Assert.Equal(["run-and-improve"], Children("where-to-run"));
        Assert.Empty(Children("what-can-go-wrong"));
        Assert.Equal(25, AgentLearningJourney.Stages.Count);
        Assert.Equal(AgentLearningJourney.Stages,
            AgentLearningJourney.RootStages.SelectMany(root => new[] { root }.Concat(AgentLearningJourney.Children(root.Id))).ToArray());
        Assert.Equal("tool-calling", AgentLearningJourney.Move("model-to-agent", 1).Id);
        Assert.Equal("inside-the-harness", AgentLearningJourney.Move("chat-workflow-agent", 1).Id);
        Assert.Equal("chat-workflow-agent", AgentLearningJourney.Move("inside-the-harness", -1).Id);

        static string[] Children(string id) => AgentLearningJourney.Children(id).Select(stage => stage.Id).ToArray();
    }

    /// <summary>Root and child numbering shares the same hierarchy as the navigation rail.</summary>
    [Theory]
    [InlineData("why-agents", "1")]
    [InlineData("model-limits", "1.1")]
    [InlineData("prompts", "1.2")]
    [InlineData("model-to-agent", "2")]
    [InlineData("tool-calling", "2.1")]
    [InlineData("agent-loop", "2.2")]
    [InlineData("checks-and-limits", "2.3")]
    [InlineData("chat-workflow-agent", "2.4")]
    [InlineData("inside-the-harness", "3")]
    [InlineData("context-sources", "3.1")]
    [InlineData("context-window", "3.2")]
    [InlineData("memory", "3.3")]
    [InlineData("wider-ecosystem", "4")]
    [InlineData("mcp-servers", "4.1")]
    [InlineData("delegation", "4.2")]
    [InlineData("customizing", "5")]
    [InlineData("skills", "5.1")]
    [InlineData("anatomy-of-agent", "5.2")]
    [InlineData("agents-everywhere", "5.3")]
    [InlineData("agent-landscape", "5.3")]
    [InlineData("engineering-layers", "6")]
    [InlineData("long-running-work", "6.1")]
    [InlineData("several-agents", "6.2")]
    [InlineData("where-to-run", "7")]
    [InlineData("run-and-improve", "7.1")]
    [InlineData("what-can-go-wrong", "8")]
    [InlineData("AGENT-LOOP", "2.2")]
    [InlineData("map-to-foundry", "1")]
    [InlineData(null, "1")]
    public void Hierarchy_NumbersRootsAndSubtopics(string? stageId, string expected)
    {
        Assert.Equal(expected, AgentLearningJourney.Number(stageId));
    }

    /// <summary>Intro slides match their diagrams, with distinct titles, valid connections and progressively added actors.</summary>
    [Fact]
    public void Introduction_HasAlignedSlidesAndValidDiagramExchanges()
    {
        var steps = AgentLearningJourney.IntroductionSteps;
        var diagrams = AgentLearningJourney.IntroductionDiagrams;
        Assert.Equal(["chatbot", "model", "limits", "chat-interface", "chat-to-agent"], steps.Select(step => step.Id).ToArray());
        Assert.Equal(steps.Select(step => step.Id), diagrams.Select(diagram => diagram.Id));
        Assert.Equal(steps.Count, steps.Select(step => step.Title).Distinct().Count());
        Assert.Equal([2, 3, 3, 4, 4], diagrams.Select(diagram => diagram.Actors.Count).ToArray());

        foreach (var diagram in diagrams)
        {
            var actorIds = diagram.Actors.Select(actor => actor.Id).ToArray();
            Assert.Equal(actorIds.Length, actorIds.Distinct().Count());
            Assert.All(diagram.Exchanges, exchange =>
            {
                Assert.Contains(exchange.From, actorIds);
                Assert.Contains(exchange.To, actorIds);
                Assert.NotEqual(exchange.From, exchange.To);
            });
        }
    }

    /// <summary>Missing and retired links always resolve to a usable first stage.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("retired-stage")]
    [InlineData("map-to-foundry")]
    [InlineData("MAP-TO-FOUNDRY")]
    public void Resolve_FallsBackToFirstStage(string? id)
    {
        Assert.Same(AgentLearningJourney.Stages[0], AgentLearningJourney.Resolve(id));
    }

    /// <summary>The merged landscape lesson's permalink opens the products lesson that absorbed it.</summary>
    [Theory]
    [InlineData("agent-landscape")]
    [InlineData("AGENT-LANDSCAPE")]
    public void Resolve_MapsRetiredLandscapeToProducts(string id)
    {
        Assert.Equal("agents-everywhere", AgentLearningJourney.Resolve(id).Id);
        Assert.Equal("anatomy-of-agent", AgentLearningJourney.Move(id, -1).Id);
    }

    /// <summary>Query-string identifiers accept mixed casing.</summary>
    [Fact]
    public void Resolve_IsCaseInsensitive()
    {
        Assert.Equal("agent-loop", AgentLearningJourney.Resolve("AGENT-LOOP").Id);
    }

    /// <summary>Adjacent and extreme moves stay within the ordered journey.</summary>
    [Fact]
    public void Move_NavigatesEveryStageAndClampsBoundaries()
    {
        var stages = AgentLearningJourney.Stages;
        for (var index = 0; index < stages.Count; index++)
        {
            Assert.Same(stages[Math.Max(0, index - 1)], AgentLearningJourney.Move(stages[index].Id, -1));
            Assert.Same(stages[Math.Min(stages.Count - 1, index + 1)], AgentLearningJourney.Move(stages[index].Id, 1));
        }

        Assert.Same(stages[0], AgentLearningJourney.Move(stages[^1].Id, int.MinValue));
        Assert.Same(stages[^1], AgentLearningJourney.Move(stages[^1].Id, int.MaxValue));
    }

    /// <summary>Client remains a readable Learn topic even though it is outside the host anatomy.</summary>
    [Fact]
    public void ClientConcept_RemainsAvailableOutsideHostAnatomy()
    {
        var catalog = new ConceptCatalog(new ContentEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var client = catalog.Get("client");
        Assert.NotNull(client);
        Assert.Equal("Client", client.Title);
        Assert.Contains(client, catalog.All);
        Assert.Contains("outside the harness", client.BodyHtml);
    }

    /// <summary>The glossary exposes Token as a concise topic with further reading.</summary>
    [Fact]
    public void TokenConcept_IsAvailableWithFurtherReading()
    {
        var catalog = new ConceptCatalog(new ContentEnvironment(), NullLogger<ConceptCatalog>.Instance);
        var token = catalog.Get("token");

        Assert.NotNull(token);
        Assert.Equal("Token", token.Title);
        Assert.Contains("piece of text", token.Summary);
        Assert.Contains("A token is a piece of text", token.BodyHtml);
        Assert.NotEmpty(token.Links);
    }

    /// <summary>Any concepts and architecture nodes referenced by a stage must exist.</summary>
    [Fact]
    public void Stages_ReferenceExistingConceptsAndNodes()
    {
        var catalog = new ConceptCatalog(new ContentEnvironment(), NullLogger<ConceptCatalog>.Instance);
        Assert.NotEmpty(catalog.All);
        Assert.Equal(AgentLearningJourney.Nodes.Count, AgentLearningJourney.Nodes.Select(node => node.Id).Distinct().Count());

        foreach (var stage in AgentLearningJourney.Stages)
        {
            Assert.All(stage.ConceptIds, id =>
            {
                var concept = catalog.Get(id);
                Assert.NotNull(concept);
                Assert.False(string.IsNullOrWhiteSpace(concept.BodyHtml));
            });
            Assert.All(stage.HighlightedNodes, id => Assert.Contains(AgentLearningJourney.Nodes, node => node.Id == id));
        }
    }

    /// <summary>Only the security lesson keeps a footer action, and stage URLs remain predictable.</summary>
    [Fact]
    public void DemoActions_OnlyNavigateToExistingLocalPages()
    {
        foreach (var stage in AgentLearningJourney.Stages)
        {
            Assert.Equal(stage.Id == "what-can-go-wrong", stage.ActionHref is not null);
            if (stage.ActionHref is not null)
            {
                Assert.StartsWith("/flow?", stage.ActionHref);
                Assert.False(string.IsNullOrWhiteSpace(stage.ActionLabel));
            }

            Assert.Equal($"/learn?stage={stage.Id}", AgentLearningJourney.Href(stage.Id));
        }
    }

    /// <summary>Every lesson with a live counterpart prepares the Default app's flow page; links never send.</summary>
    [Fact]
    public void Exercises_PrepareLiveFlowWithoutSending()
    {
        string[] withoutExercises = ["why-agents", "model-to-agent", "anatomy-of-agent", "engineering-layers", "what-can-go-wrong"];
        foreach (var stage in AgentLearningJourney.Stages)
        {
            Assert.Equal(!withoutExercises.Contains(stage.Id), stage.Exercises.Count > 0);
            foreach (var exercise in stage.Exercises)
            {
                Assert.All(new[] { exercise.Title, exercise.Task }, value => Assert.False(string.IsNullOrWhiteSpace(value)));
                Assert.InRange(exercise.LookFor.Count, 1, 4);
                Assert.StartsWith("/flow?", exercise.Href);
                Assert.Equal("default", exercise.Link.Host);
                Assert.Equal(DiagramPreset.Technical, exercise.Link.View);
                Assert.All(exercise.Link.Breakpoints ?? [], kind => Assert.Contains(RunOptions.BreakpointOptions, option => option.Kind == kind));
            }

            Assert.Equal(stage.Exercises.Count, stage.Exercises.Select(exercise => exercise.Title).Distinct().Count());
        }
    }

    /// <summary>The tool-calls lesson asks the Wikipedia agent the same question with its tools off, then on with a pause before the tool.</summary>
    [Fact]
    public void ToolCallingStage_DeepLinksToPreparedFlow()
    {
        var stage = AgentLearningJourney.Resolve("tool-calling");

        Assert.Equal(2, stage.Exercises.Count);
        Assert.All(stage.Exercises, exercise =>
        {
            Assert.Equal("WikiAssistant", exercise.Link.Agent);
            Assert.Contains("agent=WikiAssistant", exercise.Href);
            Assert.Contains("view=technical", exercise.Href);
            Assert.Contains("prompt=Who%20is%20the%20king%20of%20Norway%3F", exercise.Href);
        });
        var (toolsOff, toolsOn) = (stage.Exercises[0], stage.Exercises[1]);
        Assert.Contains("tools=-SearchWiki%2C-GetWikiPage", toolsOff.Href);
        Assert.Null(toolsOff.Link.Breakpoints);
        Assert.Null(toolsOn.Link.Tools);
        Assert.Contains("breakpoints=before-tool", toolsOn.Href);
        Assert.Null(stage.ActionHref);
    }

    /// <summary>The tool-server lesson asks the MCP-backed agent the question that the model alone could not answer.</summary>
    [Fact]
    public void ToolServerStage_ReusesTheModelOnlyQuestion()
    {
        var withServer = Assert.Single(AgentLearningJourney.Resolve("mcp-servers").Exercises);
        var modelOnly = Assert.Single(AgentLearningJourney.Resolve("model-limits").Exercises);

        Assert.Equal("TimeKeeper", withServer.Link.Agent);
        Assert.Equal("ChatAgent", modelOnly.Link.Agent);
        Assert.Equal("What time is it now?", withServer.Link.Prompt);
        Assert.Equal(withServer.Link.Prompt, modelOnly.Link.Prompt);
    }

    /// <summary>The security lesson deep-links to the Security Lab's exfiltration scenario with a before-tool breakpoint; nothing is auto-sent.</summary>
    [Fact]
    public void SecurityStage_DeepLinksToScriptedScenario()
    {
        var stage = AgentLearningJourney.Resolve("what-can-go-wrong");

        Assert.Equal("Show in live flow", stage.ActionLabel);
        Assert.StartsWith("/flow?", stage.ActionHref);
        Assert.Contains("host=security", stage.ActionHref);
        Assert.Contains("agent=LeakyAssistant", stage.ActionHref);
        Assert.Contains("view=technical", stage.ActionHref);
        Assert.Contains("breakpoints=before-tool", stage.ActionHref);
        Assert.Contains("prompt=", stage.ActionHref);
        Assert.Equal(["attack-injection", "attack-exfiltration", "attack-poisoning", "attack-image", "attack-command"], stage.HighlightedNodes.ToArray());
        Assert.Equal("Security/AppSec", stage.Title);
        Assert.Null(stage.ParentId);
        Assert.Equal("/learn?stage=what-can-go-wrong", AgentLearningJourney.Href(stage.Id));
    }

    /// <summary>The loop lesson distinguishes decisions, execution, observations and the answer exit, and steps through a real run.</summary>
    [Fact]
    public void LoopStage_FocusesOnExecutionCycle()
    {
        var stage = AgentLearningJourney.Resolve("agent-loop");

        Assert.Equal(["loop-context", "loop-decision", "loop-execute", "loop-answer"], stage.HighlightedNodes.ToArray());
        Assert.Equal(["reasoning", "tools", "context"], stage.ConceptIds.ToArray());
        Assert.Equal(FlowMode.Manual, Assert.Single(stage.Exercises).Link.Mode);
        Assert.Null(stage.ActionHref);
    }

    /// <summary>The introductory lesson uses its concise title while preserving existing bookmarks.</summary>
    [Fact]
    public void AgentStage_PreservesPermalinkWithConciseTitle()
    {
        Assert.Equal("Agent", AgentLearningJourney.Resolve("model-to-agent").Title);
        Assert.Equal("/learn?stage=model-to-agent", AgentLearningJourney.Href(AgentLearningJourney.Resolve("model-to-agent").Id));
    }

    /// <summary>Thirteen lessons form the short tour, including every chapter overview except the engineering layers.</summary>
    [Fact]
    public void ShortTour_MarksPresentableLessons()
    {
        Assert.Equal(
            ["why-agents", "model-limits", "model-to-agent", "tool-calling", "agent-loop", "checks-and-limits", "chat-workflow-agent",
             "inside-the-harness", "wider-ecosystem", "customizing", "anatomy-of-agent", "where-to-run", "what-can-go-wrong"],
            AgentLearningJourney.Stages.Where(stage => stage.ShortTour).Select(stage => stage.Id).ToArray());
        Assert.Equal(13, AgentLearningJourney.ShortTourCount);
    }

    /// <summary>Lessons drawn by a dedicated component declare the nodes they draw; data-driven lessons declare none.</summary>
    [Theory]
    [InlineData("model-to-agent", "harness,model")]
    [InlineData("tool-calling", "harness,model,wikipedia-tool")]
    [InlineData("agent-loop", "loop-context,loop-decision,loop-execute,loop-answer")]
    [InlineData("anatomy-of-agent", "instructions,available-tools,anatomy-persona,anatomy-selected-tools,anatomy-settings,execution-controls,anatomy-task,anatomy-custom-instructions,anatomy-skills")]
    [InlineData("where-to-run", "hosting-runtime,hosting-model,hosting-access,hosting-owner")]
    [InlineData("what-can-go-wrong", "attack-injection,attack-exfiltration,attack-poisoning,attack-image,attack-command")]
    [InlineData("inside-the-harness", "")]
    [InlineData("wider-ecosystem", "")]
    [InlineData("run-and-improve", "")]
    public void Stage_SelectsOnlyItsFocusedNodes(string stageId, string expectedNodeIds)
    {
        Assert.Equal(expectedNodeIds.Split(',', StringSplitOptions.RemoveEmptyEntries), AgentLearningJourney.Resolve(stageId).HighlightedNodes.ToArray());
    }

    /// <summary>Every lesson after Intro links a few related topics, the engineering overview links all five layers, and no topic is orphaned.</summary>
    [Fact]
    public void Stages_LinkFocusedRelatedConcepts()
    {
        foreach (var stage in AgentLearningJourney.Stages)
        {
            if (stage.Id == "why-agents") Assert.Empty(stage.ConceptIds);
            else Assert.InRange(stage.ConceptIds.Count, 1, stage.Id == "engineering-layers" ? 5 : 4);
            Assert.Equal(stage.ConceptIds.Count, stage.ConceptIds.Distinct().Count());
        }

        Assert.Equal(["prompt-engineering", "context-engineering", "harness-engineering", "loop-engineering", "graph-engineering"],
            AgentLearningJourney.Resolve("engineering-layers").ConceptIds.ToArray());
        var linked = AgentLearningJourney.Stages.SelectMany(stage => stage.ConceptIds).ToHashSet();
        Assert.All(new[] { "client", "token", "tokenization", "embeddings", "neural-network", "model-choice", "prompt-signature", "user-prompt" },
            topic => Assert.Contains(topic, linked));
    }

    /// <summary>Running agents follows the larger systems and precedes the improvement cycle, with stable permalinks.</summary>
    [Fact]
    public void HostingStage_HasStablePlacementAndPermalink()
    {
        Assert.Equal("where-to-run", AgentLearningJourney.Move("several-agents", 1).Id);
        Assert.Equal("several-agents", AgentLearningJourney.Move("where-to-run", -1).Id);
        Assert.Equal("run-and-improve", AgentLearningJourney.Move("where-to-run", 1).Id);
        Assert.Equal("what-can-go-wrong", AgentLearningJourney.Move("run-and-improve", 1).Id);
        Assert.Equal("/learn?stage=where-to-run", AgentLearningJourney.Href(AgentLearningJourney.Resolve("WHERE-TO-RUN").Id));
        Assert.Null(AgentLearningJourney.Resolve("where-to-run").ActionHref);
    }

    /// <summary>Vendor examples have valid category mappings and HTTPS documentation, distinct from runtime choices.</summary>
    [Fact]
    public void HostingExamples_MapToOperatingModelsWithSources()
    {
        Assert.Equal(HostingStory.Examples.Count, HostingStory.Examples.Select(example => example.Name).Distinct().Count());
        Assert.All(HostingStory.Examples, example =>
        {
            Assert.All(new[] { example.Name, example.Vendor, example.Kind, example.Detail }, value => Assert.False(string.IsNullOrWhiteSpace(value)));
            Assert.Equal(Uri.UriSchemeHttps, new Uri(example.Url).Scheme);
            Assert.NotEmpty(example.OptionIds);
            Assert.All(example.OptionIds, id => Assert.Contains(HostingStory.Options, option => option.Id == id));
        });
        var story = new HostingStory();
        story.Complete();
        foreach (var option in HostingStory.Options)
        {
            story.SelectOption(option.Id);
            Assert.NotEmpty(story.CurrentExamples);
            Assert.All(story.CurrentExamples, example => Assert.Contains(option.Id, example.OptionIds));
            Assert.Equal(HostingStory.Steps.Count - 1, story.Beat);
        }
        Assert.Equal(["local", "service"], HostingStory.Examples.Single(example => example.Name == "Microsoft Agent Framework").OptionIds.ToArray());
        Assert.Equal(["managed"], HostingStory.Examples.Single(example => example.Name == "Microsoft Foundry Agent Service").OptionIds.ToArray());
        Assert.Equal(["product"], HostingStory.Examples.Single(example => example.Name == "Microsoft 365 Copilot").OptionIds.ToArray());
        Assert.Equal(["local", "service"], HostingStory.Examples.Single(example => example.Name == "n8n (self-hosted)").OptionIds.ToArray());
        Assert.Equal(["product"], HostingStory.Examples.Single(example => example.Name == "n8n Cloud").OptionIds.ToArray());
        Assert.Equal(["service", "managed"], HostingStory.Examples.Single(example => example.Name == "LangSmith Agent Server").OptionIds.ToArray());
        foreach (var vendor in new[] { "Microsoft", "OpenAI", "Anthropic", "Google", "AWS", "LangChain", "n8n" })
        {
            Assert.Contains(HostingStory.Examples, example => example.Vendor == vendor);
        }
    }

    /// <summary>Hosting choices and triggers do not change each other or reveal progress; readiness levels stay complete for the next lesson.</summary>
    [Fact]
    public void HostingStory_ChoicesAreIndependentAndComplete()
    {
        var story = new HostingStory();
        Assert.Equal(["local", "service", "managed", "product"], HostingStory.Options.Select(option => option.Id).ToArray());
        story.Complete();
        foreach (var option in HostingStory.Options)
        {
            story.SelectOption(option.Id);
            Assert.Same(option, story.Option);
            Assert.All(new[] { option.Fit, option.Runtime, option.Model, option.Access, option.Owner, option.Tradeoff, option.Availability },
                value => Assert.False(string.IsNullOrWhiteSpace(value)));
            foreach (var trigger in HostingStory.Triggers)
            {
                story.SelectTrigger(trigger);
                Assert.Equal(trigger, story.Trigger);
                Assert.NotEmpty(story.TriggerDetail);
                Assert.Same(option, story.Option);
                Assert.False(story.CanNext);
            }
        }
        var selectedOption = story.Option;
        story.SelectOption("unknown");
        story.SelectTrigger("unknown");
        Assert.Same(selectedOption, story.Option);
        Assert.Equal("Event", story.Trigger);
        story.Restart();
        Assert.Equal(0, story.Beat);
        Assert.Same(selectedOption, story.Option);
        story.Move(int.MaxValue);
        Assert.Equal(HostingStory.Steps.Count - 1, story.Beat);
        story.Move(-1);
        Assert.Equal(HostingStory.Steps.Count - 2, story.Beat);
        story.Move(int.MinValue);
        Assert.False(story.CanPrevious);
        var fresh = new HostingStory();
        Assert.Equal("local", fresh.Option.Id);
        Assert.Equal("User request", fresh.Trigger);
        Assert.Equal(["try", "share", "operate"], HostingStory.ReadinessLevels.Select(level => level.Id).ToArray());
        Assert.All(HostingStory.ReadinessLevels, level => Assert.All(new[] { level.Label, level.Identity, level.State, level.Reliability, level.Control },
            value => Assert.False(string.IsNullOrWhiteSpace(value))));
    }

    /// <summary>Reveal navigation is bounded, reversible and reset only when the lesson changes.</summary>
    [Fact]
    public void FoundationStory_NavigationPreservesAndResetsProgress()
    {
        var story = new FoundationStory();
        foreach (var stageId in new[] { "model-to-agent", "anatomy-of-agent" })
        {
            story.SetStage(stageId);
            Assert.Equal(0, story.Beat);
            Assert.False(story.CanPrevious);
            story.Move(int.MaxValue);
            Assert.Equal(story.Captions.Count - 1, story.Beat);
            Assert.False(story.CanNext);
            story.SetStage(stageId);
            Assert.Equal(story.Captions.Count - 1, story.Beat);
            story.Move(-1);
            Assert.Equal(story.Captions.Count > 1, story.CanNext);
            story.Complete();
            Assert.False(story.CanNext);
            story.Move(int.MinValue);
            Assert.Equal(0, story.Beat);
            story.Complete();
            story.Restart();
            Assert.Equal(0, story.Beat);
        }
    }

    /// <summary>The Agent overview has one view without reveal progression.</summary>
    [Fact]
    public void FoundationStory_AgentHasSingleOverview()
    {
        var story = new FoundationStory();
        story.SetStage("model-to-agent");

        Assert.Single(story.Captions);
        Assert.Contains("Agent = Harness + Model", story.Caption);
        Assert.Equal(0, story.Beat);
        Assert.False(story.CanPrevious);
        Assert.False(story.CanNext);
        story.Move(1);
        Assert.Equal(0, story.Beat);
        story.Complete();
        Assert.Equal(0, story.Beat);
        Assert.False(story.CanPrevious);
        Assert.False(story.CanNext);
        story.Restart();
        Assert.Equal(0, story.Beat);
        Assert.False(story.CanPrevious);
        Assert.False(story.CanNext);
    }

    /// <summary>Article content reaches the model only after a matching tool result is supplied.</summary>
    [Fact]
    public void ToolCallingStory_SuppliesWikipediaResultOnlyInNextRequest()
    {
        Assert.Equal("GetWikiPage", ToolCallingStory.Tool.Name);
        Assert.Equal("title", Assert.Single(ToolCallingStory.Tool.Arguments).Name);
        Assert.Equal("Alan Turing", ToolCallingStory.Call.Arguments["title"]);
        Assert.DoesNotContain(ToolCallingStory.FirstRequest.Messages, message => message.Text.Contains(ToolCallingStory.ArticleContent));
        Assert.All(ToolCallingStory.Steps.Take(3), step => Assert.DoesNotContain(ToolCallingStory.ArticleContent, step.Evidence));
        Assert.Equal("result", Assert.Single(ToolCallingStory.Steps, step => step.ExecutesTool).Id);
        var result = Assert.Single(ToolCallingStory.NextRequest.Messages, message => message.Role == "tool");
        Assert.Equal(ToolCallingStory.Call.Id, result.ToolCallId);
        Assert.Equal(ToolCallingStory.ArticleContent, result.Text);
        Assert.Equal(ToolCallingStory.Call, Assert.Single(ToolCallingStory.NextRequest.Messages, message => message.ToolCall is not null).ToolCall);
        Assert.Same(ToolCallingStory.FirstRequest, ToolCallingStory.Steps[0].Request);
        Assert.Same(ToolCallingStory.NextRequest, ToolCallingStory.Steps[4].Request);
        Assert.Contains("https://en.wikipedia.org/wiki/Alan_Turing", ToolCallingStory.Answer);
    }

    /// <summary>Tool calling has six manual steps, bounded navigation and a restart without external activity.</summary>
    [Fact]
    public void ToolCallingStory_NavigationIsBoundedAndRestarts()
    {
        var story = new ToolCallingStory();
        Assert.Equal(6, ToolCallingStory.Steps.Count);
        Assert.False(story.CanPrevious);
        Assert.Equal("description", story.Step.Id);
        story.Move(1);
        Assert.Equal("tool-request", story.Step.Id);
        story.Move(int.MaxValue);
        Assert.False(story.CanNext);
        Assert.Equal("answer", story.Step.Id);
        story.Move(int.MinValue);
        Assert.Equal(0, story.Beat);
        story.Complete();
        Assert.Equal(5, story.Beat);
        story.Restart();
        Assert.Equal(0, story.Beat);
        Assert.True(story.CanNext);
    }

    /// <summary>The cycle returns through the model and harness before answering; its run example stays separate from the generic steps.</summary>
    [Fact]
    public void AgentLoopStory_KeepsRunExampleSeparateFromSteps()
    {
        var story = new AgentLoopStory();
        Assert.Equal(["context", "model", "execute", "execute", "context", "model", "execute", "answer"], AgentLoopStory.Steps.Select(step => step.Id).ToArray());
        Assert.False(story.CanPrevious);
        story.Move(4);
        Assert.Equal("context", story.Step.Id);
        story.Move(1);
        Assert.Equal("model", story.Step.Id);
        story.Move(1);
        Assert.Equal("execute", story.Step.Id);
        story.Move(1);
        Assert.Equal("answer", story.Step.Id);
        story.Complete();
        Assert.True(story.ShowAll);
        Assert.False(story.CanNext);
        story.Move(int.MinValue);
        Assert.False(story.ShowAll);
        Assert.Equal(0, story.Beat);
        story.Move(int.MaxValue);
        Assert.Equal(7, story.Beat);
        Assert.False(story.ShowAll);
        story.Restart();
        Assert.Equal(0, story.Beat);
        Assert.All(AgentLoopStory.Steps, step =>
        {
            Assert.False(string.IsNullOrWhiteSpace(step.Detail));
            Assert.DoesNotContain("meeting-notes", step.Detail);
            Assert.DoesNotContain("GetWikiPage", step.Detail);
        });
        Assert.Equal(AgentLoopStory.Steps.Count, AgentLoopStory.Examples.Count);
        Assert.All(AgentLoopStory.Examples, example => Assert.False(string.IsNullOrWhiteSpace(example)));
        Assert.Contains("SearchWiki", AgentLoopStory.Examples[1]);
    }

    /// <summary>The context lesson adds a request's parts in request order, then shows each round resending the previous request.</summary>
    [Fact]
    public void ContextStory_BuildsOneRequestThenShowsItGrow()
    {
        var story = GuideStories.Context;
        var parts = story.Blocks.OfType<GuideCards>().First().Items;
        Assert.Equal(["Instructions", "Tool descriptions", "Conversation history", "Task", "Tool results"], parts.Select(part => part.Title).ToArray());
        Assert.Equal([1, 2, 3, 4, 5], parts.Select(part => part.RevealAt).ToArray());
        Assert.Equal(story.Steps.Count - 1, Assert.Single(story.Blocks.OfType<GuideBars>()).RevealAt);

        foreach (var bars in new[] { GuideStories.Context, GuideStories.ContextWindow }.SelectMany(item => item.Blocks.OfType<GuideBars>()))
        {
            for (var index = 1; index < bars.Bars.Count; index++)
            {
                var previous = bars.Bars[index - 1].Segments;
                Assert.Equal(previous, bars.Bars[index].Segments.Take(previous.Count));
                Assert.True(bars.Bars[index].Segments.Count > previous.Count);
            }
        }
    }

    /// <summary>Every lesson without its own component has a data-driven story, and every reveal adds something to its figure.</summary>
    [Fact]
    public void GuideStories_CoverRemainingLessonsAndRevealOneStepAtATime()
    {
        string[] componentStages = ["why-agents", "model-to-agent", "tool-calling", "agent-loop", "anatomy-of-agent", "where-to-run", "what-can-go-wrong"];
        Assert.Equal(
            AgentLearningJourney.Stages.Select(stage => stage.Id).Where(id => !componentStages.Contains(id)),
            GuideStories.All.Select(story => story.StageId));
        Assert.All(componentStages, id => Assert.Null(GuideStories.For(id)));
        foreach (var story in GuideStories.All)
        {
            Assert.Same(story, GuideStories.For(story.StageId.ToUpperInvariant()));
            Assert.All(story.Steps, step => Assert.All(new[] { step.Title, step.Text }, value => Assert.False(string.IsNullOrWhiteSpace(value))));
            Assert.Equal(story.Steps.Count, story.Steps.Select(step => step.Title).Distinct().Count());
            Assert.Equal(Enumerable.Range(0, story.Steps.Count), story.RevealIndexes().Distinct().Order());
            Assert.All(story.LinkedLessons(), id => Assert.Equal(id, AgentLearningJourney.Resolve(id).Id));
            Assert.DoesNotContain(story.StageId, story.LinkedLessons());
        }
    }

    /// <summary>Figures stay drawable: four-step cycles, at most six hub neighbours, full table rows, supported columns and bars within their limit.</summary>
    [Fact]
    public void GuideStories_FiguresHaveDrawableShapes()
    {
        foreach (var block in GuideStories.All.SelectMany(story => story.Blocks))
        {
            switch (block)
            {
                case GuideCycle cycle:
                    Assert.Equal(4, cycle.Items.Count);
                    break;
                case GuideHub hub:
                    Assert.InRange(hub.Items.Count, 1, 6);
                    break;
                case GuideTable table:
                    Assert.All(table.Rows, row => Assert.Equal(table.Header.Count, row.Cells.Count));
                    break;
                case GuideCards cards:
                    Assert.InRange(cards.Columns, 1, 5);
                    break;
                case GuideBars bars:
                    Assert.All(bars.Bars.SelectMany(bar => bar.Segments), segment => Assert.True(segment.Size > 0));
                    Assert.All(bars.Bars, bar => Assert.InRange(bar.Segments.Sum(segment => segment.Size), 1, bars.Limit ?? int.MaxValue));
                    break;
            }
        }

        Assert.Equal(["checks-and-limits", "agents-everywhere", "run-and-improve"],
            GuideStories.All.Where(story => story.Blocks.OfType<GuideSlot>().Any()).Select(story => story.StageId).ToArray());
    }

    /// <summary>The engineering overview nests the five layers innermost first, each linking to the lesson that teaches it.</summary>
    [Fact]
    public void EngineeringLayers_NestFiveLayersWithHomeLessons()
    {
        var rings = Assert.Single(GuideStories.EngineeringLayers.Blocks.OfType<GuideRings>()).Rings;

        Assert.Equal(["Prompt engineering", "Context engineering", "Harness engineering", "Loop engineering", "Graph engineering"],
            rings.Select(ring => ring.Title).ToArray());
        Assert.Equal(["prompts", "inside-the-harness", "customizing", "long-running-work", "several-agents"],
            rings.Select(ring => Assert.Single(ring.Lessons!)).ToArray());
        Assert.Equal(Enumerable.Range(0, rings.Count), rings.Select(ring => ring.RevealAt));
    }

    /// <summary>Guide reveals are bounded, only the newest reveal is marked new, and restart returns to the first caption.</summary>
    [Fact]
    public void GuideReveal_NavigationIsBounded()
    {
        var reveal = new GuideReveal(GuideStories.Memory);
        Assert.False(reveal.CanPrevious);
        Assert.False(reveal.IsNew(0));
        reveal.Move(2);
        Assert.True(reveal.IsRevealed(2));
        Assert.True(reveal.IsNew(2));
        Assert.False(reveal.IsNew(1));
        Assert.False(reveal.IsRevealed(3));
        reveal.Move(int.MaxValue);
        Assert.False(reveal.CanNext);
        Assert.Same(GuideStories.Memory.Steps[^1], reveal.Step);
        reveal.Move(int.MinValue);
        Assert.Equal(0, reveal.Beat);
        reveal.Complete();
        Assert.Equal(GuideStories.Memory.Steps.Count - 1, reveal.Beat);
        reveal.Restart();
        Assert.Equal(0, reveal.Beat);
    }

    /// <summary>Anatomy, moved unchanged, sums up customization after skills and before the product comparison.</summary>
    [Fact]
    public void AnatomyStage_HasStablePlacementAndPermalink()
    {
        Assert.Equal("anatomy-of-agent", AgentLearningJourney.Move("skills", 1).Id);
        Assert.Equal("agents-everywhere", AgentLearningJourney.Move("anatomy-of-agent", 1).Id);
        Assert.Equal("skills", AgentLearningJourney.Move("anatomy-of-agent", -1).Id);
        Assert.Equal("customizing", AgentLearningJourney.Resolve("anatomy-of-agent").ParentId);
        Assert.Equal("/learn?stage=anatomy-of-agent", AgentLearningJourney.Href(AgentLearningJourney.Resolve("ANATOMY-OF-AGENT").Id));
    }

    /// <summary>Example selection preserves reveals while chapter reentry restores the initial example.</summary>
    [Fact]
    public void AnatomyStory_SeparatesSelectionFromRevealProgress()
    {
        var story = new FoundationStory();
        story.SetStage("anatomy-of-agent");
        Assert.Equal(10, story.Captions.Count);
        Assert.Equal("chat", story.AnatomyProfile.Id);
        Assert.Equal("chat-agent", story.Anatomy.Id);
        Assert.Contains(story.LoadedSkill, story.Anatomy.Skills);
        story.SelectAnatomyPurpose("coding");
        Assert.Equal(10, story.Captions.Count);
        Assert.Equal("ask", story.Anatomy.Id);
        story.Move(2);
        foreach (var example in FoundationStory.AnatomyExamples)
        {
            story.SelectAnatomy(example.Id);
            Assert.Same(example, story.Anatomy);
            Assert.Equal(2, story.Beat);
            Assert.Contains(story.LoadedSkill, example.Skills);
        }
        story.SelectAnatomy("unknown");
        Assert.Equal("review", story.Anatomy.Id);
        story.Complete();
        Assert.Equal(9, story.Beat);
        Assert.Contains("Read skill", story.Caption);
        story.SetStage("anatomy-of-agent");
        Assert.Equal(9, story.Beat);
        Assert.Equal("review", story.Anatomy.Id);
        story.Move(-1);
        Assert.Equal(8, story.Beat);
        story.Restart();
        Assert.Equal(0, story.Beat);
        Assert.Equal("review", story.Anatomy.Id);
        story.SetStage("agent-loop");
        story.SetStage("anatomy-of-agent");
        Assert.Equal(0, story.Beat);
        Assert.Equal("chat-agent", story.Anatomy.Id);
    }

    /// <summary>Tool selection, model choice and executable controls are distinct; shorter configurations remain in bounds.</summary>
    [Fact]
    public void AnatomyStory_SeparatesControlsFromModelAndToolSelection()
    {
        var story = new FoundationStory();
        story.SetStage("anatomy-of-agent");
        story.Move(3);
        Assert.Contains("Selected tools", story.Caption);
        story.Move(1);
        Assert.Contains("Model choice", story.Caption);
        story.Move(1);
        Assert.Contains("checks run by the harness", story.Caption);
        Assert.Contains("No publishing", story.AnatomyProfile.Controls);
        story.SelectAnatomyPurpose("coding");
        story.Complete();
        Assert.Equal(9, story.Beat);
        story.SelectAnatomyPurpose("chat");
        Assert.Equal(9, story.Beat);
        Assert.False(story.CanNext);
        Assert.NotNull(story.LoadedSkill);
        story.Restart();
        Assert.Equal("chat", story.AnatomyProfile.Id);
        Assert.Equal(0, story.Beat);
    }

    /// <summary>Illustrative subsets stay bounded; only Implement permits edits and terminal use.</summary>
    [Fact]
    public void AnatomyExamples_UseBoundedCapabilitiesAndCompletePlaybooks()
    {
        var capabilityIds = FoundationStory.AnatomyCapabilities.Select(tool => tool.Id).ToArray();
        Assert.Equal(capabilityIds.Length, capabilityIds.Distinct().Count());
        Assert.Equal(["ask", "plan", "implement", "review"], FoundationStory.AnatomyExamples.Select(example => example.Id).ToArray());
        foreach (var example in FoundationStory.AnatomyExamples)
        {
            Assert.All(example.ToolIds, id => Assert.Contains(id, capabilityIds));
            Assert.Contains("skill", example.ToolIds);
            if (example.Id == "implement")
            {
                Assert.Contains("write", example.ToolIds);
                Assert.Contains("terminal", example.ToolIds);
                Assert.Contains("approval", example.Controls);
                Assert.Contains("limits", example.Controls);
            }
            else
            {
                Assert.DoesNotContain("write", example.ToolIds);
                Assert.DoesNotContain("terminal", example.ToolIds);
                Assert.Null(example.Controls);
            }
            Assert.DoesNotContain("delegate", example.ToolIds);
            Assert.False(string.IsNullOrWhiteSpace(example.Persona));
            Assert.False(string.IsNullOrWhiteSpace(example.Task));
            Assert.Equal(2, example.Skills.Count);
            Assert.All(example.Skills, skill =>
            {
                Assert.False(string.IsNullOrWhiteSpace(skill.Name));
                Assert.False(string.IsNullOrWhiteSpace(skill.Description));
                Assert.Equal(3, skill.Steps.Count);
                Assert.All(skill.Steps, step => Assert.False(string.IsNullOrWhiteSpace(step)));
            });
        }
        Assert.Contains("ask", FoundationStory.AnatomyExamples[1].ToolIds);
        Assert.Contains("docs", FoundationStory.AnatomyExamples.Single(example => example.Id == "review").ToolIds);
        Assert.DoesNotContain("docs", FoundationStory.AnatomyExamples[0].ToolIds);
    }

    /// <summary>Purpose selection changes every anatomy layer without revealing later content.</summary>
    [Fact]
    public void AnatomyPurposes_ProvideCoherentConfigurationsWithoutResettingReveals()
    {
        var story = new FoundationStory();
        story.SetStage("anatomy-of-agent");
        story.Move(2);
        Assert.Equal(["chat", "office", "coding", "custom"], FoundationStory.AnatomyPurposes.Select(profile => profile.Id).ToArray());
        foreach (var profile in FoundationStory.AnatomyPurposes)
        {
            story.SelectAnatomyPurpose(profile.Id);
            Assert.Same(profile, story.AnatomyProfile);
            Assert.Same(profile.Examples[0], story.Anatomy);
            Assert.Equal(2, story.Beat);
            Assert.All(new[] { profile.SystemPrompt, profile.Controls, profile.Instructions, profile.ContextLabel },
                value => Assert.False(string.IsNullOrWhiteSpace(value)));
            Assert.StartsWith("You are ", profile.SystemPrompt);
            Assert.InRange(profile.SystemPrompt.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length, 1, 60);
            var ids = profile.Capabilities.Select(tool => tool.Id).ToArray();
            Assert.Equal(ids.Length, ids.Distinct().Count());
            foreach (var example in profile.Examples)
            {
                story.SelectAnatomy(example.Id);
                Assert.Same(example, story.Anatomy);
                Assert.False(string.IsNullOrWhiteSpace(story.Anatomy.Model));
                Assert.False(string.IsNullOrWhiteSpace(story.Anatomy.ModelReason));
                Assert.All(example.ToolIds, id => Assert.Contains(id, ids));
                Assert.Contains("skill", example.ToolIds);
                Assert.Contains(story.LoadedSkill, example.Skills);
                Assert.Equal(2, example.Skills.Count);
                Assert.All(example.Skills, skill => Assert.Equal(3, skill.Steps.Count));
                Assert.Equal(2, story.Beat);
            }
        }
        story.SelectAnatomyPurpose("office");
        Assert.Contains("send", story.Anatomy.ToolIds);
        Assert.Contains("confirmation", story.AnatomyProfile.Controls);
        Assert.DoesNotContain("delete", story.Anatomy.ToolIds);
        story.SelectAnatomy("review");
        story.SelectAnatomyPurpose("unknown");
        Assert.Equal("office-agent", story.Anatomy.Id);
        story.Complete();
        story.Restart();
        Assert.Equal("office", story.AnatomyProfile.Id);
        Assert.Equal(0, story.Beat);
        story.SetStage("agents-everywhere");
        story.SetStage("anatomy-of-agent");
        Assert.Equal("chat", story.AnatomyProfile.Id);
        Assert.Equal("chat-agent", story.Anatomy.Id);
        story.SelectAnatomyPurpose("custom");
        Assert.DoesNotContain("control", story.Anatomy.ToolIds);
        Assert.DoesNotContain("delegate", story.Anatomy.ToolIds);
    }

    /// <summary>Office personas share their host but differ in model fit, capabilities and task without resetting reveals.</summary>
    [Fact]
    public void OfficePersonas_SeparateMeetingsFromReadOnlyDocumentReview()
    {
        var story = new FoundationStory();
        story.SetStage("anatomy-of-agent");
        story.SelectAnatomyPurpose("office");
        story.Complete();
        var meeting = story.Anatomy;
        var profile = story.AnatomyProfile;
        Assert.Equal(["office-agent", "document-reviewer"], profile.Examples.Select(example => example.Id).ToArray());

        story.SelectAnatomy("document-reviewer");
        Assert.Same(profile, story.AnatomyProfile);
        Assert.Equal(story.Captions.Count - 1, story.Beat);
        Assert.Equal(["documents", "skill"], story.Anatomy.ToolIds.ToArray());
        Assert.Contains("Read-only", story.Anatomy.Controls);
        Assert.NotEqual(meeting.Model, story.Anatomy.Model);
        Assert.NotEqual(meeting.Task, story.Anatomy.Task);
        Assert.Equal("compare-documents", Assert.IsType<AnatomySkill>(story.LoadedSkill).Name);
        story.Restart();
        Assert.Equal("document-reviewer", story.Anatomy.Id);
        story.SelectAnatomy("office-agent");
        Assert.Same(meeting, story.Anatomy);
        Assert.Contains("send", story.Anatomy.ToolIds);
        Assert.Null(story.Anatomy.Controls);
    }

    private sealed class ContentEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "AgenticLab.Web.Tests";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}