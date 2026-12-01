using AgenticLab.Examples.ProspectEvaluation.Process;
using AgenticLab.Extensibility.Examples;

namespace AgenticLab.Examples.ProspectEvaluation.Components;

/// <summary>Panel state for one conversation; rejects results that arrive after the conversation changed.</summary>
internal sealed class ProspectCaseController(IProspectClient client) : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private ExamplePanelContext? _context;
    private int _generation;
    private int? _selected;
    private bool _disposed;
    public IReadOnlyList<ProspectSummary> Prospects { get; private set; } = [];
    public CaseSnapshot? Snapshot { get; private set; }
    public bool Busy { get; private set; }
    public string? Error { get; private set; }
    public bool Running => _context?.Running ?? false;

    /// <summary>The user's choice, else the recommended revision, else the latest.</summary>
    public RevisionSnapshot? Selected => Snapshot is not { Revisions.Count: > 0 } snapshot ? null
        : snapshot.Revisions.FirstOrDefault(revision => revision.Number == (_selected ?? snapshot.Recommendation?.Revision)) ?? snapshot.Revisions[^1];

    public void Select(int revision) => _selected = revision;

    public async Task InitializeAsync()
    {
        try
        {
            var prospects = await client.ProspectsAsync(_lifetime.Token);
            if (!_disposed) Prospects = prospects;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception error) { if (!_disposed) Error = error.Message; }
    }

    public async Task SetContextAsync(ExamplePanelContext context)
    {
        var previous = _context;
        _context = context;
        var changed = previous?.ConversationId != context.ConversationId;
        if (changed)
        {
            _generation++;
            Snapshot = null;
            _selected = null;
            Error = null;
            Busy = false;
        }
        if (!Busy && (changed || (!context.Running && (previous?.Running == true || previous?.RunVersion != context.RunVersion))))
            await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_context is null || _disposed) return;
        var conversation = _context.ConversationId;
        var generation = ++_generation;
        try
        {
            var result = await client.ActiveAsync(conversation, _lifetime.Token);
            if (!Current(conversation, generation)) return;
            Snapshot = result;
            Error = null;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception error) { if (Current(conversation, generation)) Error = error.Message; }
    }

    public async Task StartAsync(string prospectId)
    {
        if (_context is null || Busy || Running || _disposed) return;
        var conversation = _context.ConversationId;
        var generation = ++_generation;
        Busy = true;
        Error = null;
        try
        {
            var result = await client.StartAsync(conversation, prospectId, _lifetime.Token);
            if (Current(conversation, generation))
            {
                Snapshot = result;
                _selected = null;
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception error) { if (Current(conversation, generation)) Error = error.Message; }
        finally { if (!_disposed && _context?.ConversationId == conversation) Busy = false; }
    }

    public async Task ArchiveAsync(CancellationToken cancellationToken = default)
    {
        if (Busy || Running) throw new InvalidOperationException("Wait for the current operation before resetting the case.");
        if (Snapshot is not { } snapshot) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        Busy = true;
        _generation++;
        try
        {
            await client.ArchiveAsync(snapshot.ConversationId, snapshot.Id, linked.Token);
            if (!_disposed && _context?.ConversationId == snapshot.ConversationId)
            {
                Snapshot = null;
                _selected = null;
            }
        }
        finally { Busy = false; }
    }

    public void ReportError(string message) => Error = message;

    private bool Current(string conversation, int generation) => !_disposed && _generation == generation && _context?.ConversationId == conversation;

    public void Dispose()
    {
        _disposed = true;
        _generation++;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
