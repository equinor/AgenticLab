using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace AgenticLab.AiService.Application.Flow;

/// <summary>Connects model and tool execution boundaries to the current streaming run.</summary>
public sealed class FlowExecutionScope : IDisposable
{
    private static readonly AsyncLocal<FlowExecutionScope?> Ambient = new();
    private readonly FlowExecutionScope? _previous = Ambient.Value;
    private readonly FlowSession _session;

    // Results recorded when their function returned and not yet shown, in invocation order, and how many
    // results per call id were taken early and are still to be streamed by the SDK. Call ids come from the
    // provider and may repeat, so they are counted rather than treated as unique.
    private readonly object _toolLock = new();
    private readonly List<FunctionResultContent> _completedTools = [];
    private readonly Dictionary<string, int> _takenEarly = new(StringComparer.Ordinal);

    /// <summary>
    /// The result a tool that returns nothing reports to the model. Supplied here rather than left to the
    /// SDK's own fallback, so a result shown early is the same text the model then receives.
    /// </summary>
    public const string NoResult = "Success: Function completed.";

    /// <summary>Opens a scope for one run, without modifying the shared chat client.</summary>
    public FlowExecutionScope(FlowSession session)
    {
        _session = session;
        Activate();
    }

    /// <summary>The scope active in this asynchronous execution context.</summary>
    public static FlowExecutionScope? Current => Ambient.Value;

    /// <summary>Restores this scope when a streaming iterator resumes.</summary>
    public void Activate() => Ambient.Value = this;

    /// <summary>Waits at an enabled execution boundary.</summary>
    public Task WaitAsync(string kind, string? tool, CancellationToken cancellationToken) =>
        _session.WaitForBreakpointAsync(kind, tool, cancellationToken);

    /// <summary>
    /// Takes a tool result recorded as soon as its function returned. The SDK only streams results after
    /// every call in a model response has run, so this lets a paused run show results that already exist.
    /// A taken result must be shown; <see cref="SettleStreamedTool"/> then reports it as already shown.
    /// </summary>
    public bool TryTakeCompletedTool([NotNullWhen(true)] out FunctionResultContent? result)
    {
        lock (_toolLock)
        {
            if (_completedTools.Count == 0)
            {
                result = null;
                return false;
            }

            result = _completedTools[0];
            _completedTools.RemoveAt(0);
            _takenEarly[result.CallId] = _takenEarly.GetValueOrDefault(result.CallId) + 1;
            return true;
        }
    }

    /// <summary>
    /// Reconciles a tool result the SDK streams with the recorded ones. Returns <c>true</c> when that result
    /// was already taken through <see cref="TryTakeCompletedTool"/> and must not be shown again; otherwise
    /// the caller shows it and its recorded copy is dropped. Results the SDK produces itself, such as a
    /// thrown tool error, have no recorded copy and are always shown.
    /// </summary>
    public bool SettleStreamedTool(FunctionResultContent streamed)
    {
        lock (_toolLock)
        {
            if (_takenEarly.TryGetValue(streamed.CallId, out var taken))
            {
                if (taken == 1)
                {
                    _takenEarly.Remove(streamed.CallId);
                }
                else
                {
                    _takenEarly[streamed.CallId] = taken - 1;
                }

                return true;
            }

            var recorded = _completedTools.FindIndex(result => result.CallId == streamed.CallId);
            if (recorded >= 0)
            {
                _completedTools.RemoveAt(recorded);
            }

            return false;
        }
    }

    /// <summary>Whether the most recent advance produced an agent update.</summary>
    public bool HasUpdate { get; private set; }

    /// <summary>Advances once, delivering breakpoint notices even while execution is suspended inside that advance.</summary>
    public async IAsyncEnumerable<BreakpointNotice> AdvanceAsync<T>(
        IAsyncEnumerator<T> updates,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var notificationWait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var advance = updates.MoveNextAsync().AsTask();
        try
        {
            while (true)
            {
                while (_session.BreakpointEvents.Reader.TryRead(out var notice))
                {
                    yield return notice;
                }

                if (advance.IsCompleted)
                {
                    HasUpdate = await advance;
                    while (_session.BreakpointEvents.Reader.TryRead(out var completedNotice))
                    {
                        yield return completedNotice;
                    }
                    break;
                }

                var available = _session.BreakpointEvents.Reader.WaitToReadAsync(notificationWait.Token).AsTask();
                await Task.WhenAny(advance, available);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        finally
        {
            await notificationWait.CancelAsync();
            if (!advance.IsCompleted)
            {
                _session.Stop();
                try { await advance; }
                catch (OperationCanceledException) { }
            }
        }
    }

    /// <summary>
    /// Invokes one SDK function, preserving its arguments and result across the execution gates, and records
    /// the result for <see cref="TryTakeCompletedTool"/> before the <c>after-tool</c> gate. A function that
    /// returns nothing reports <see cref="NoResult"/>.
    /// </summary>
    public static async ValueTask<object?> InvokeFunctionAsync(FunctionInvocationContext context, CancellationToken cancellationToken)
    {
        var scope = Current;
        if (scope is not null)
        {
            await scope.WaitAsync("before-tool", context.Function.Name, cancellationToken);
        }

        var result = await context.Function.InvokeAsync(context.Arguments, cancellationToken) ?? NoResult;
        if (scope is not null)
        {
            lock (scope._toolLock)
            {
                scope._completedTools.Add(new FunctionResultContent(context.CallContent.CallId, result));
            }

            await scope.WaitAsync("after-tool", context.Function.Name, cancellationToken);
        }

        return result;
    }

    /// <inheritdoc />
    public void Dispose() => Ambient.Value = _previous;
}