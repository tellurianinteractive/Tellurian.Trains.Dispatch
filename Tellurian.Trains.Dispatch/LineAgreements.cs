namespace Tellurian.Trains.Dispatch;

/// <summary>
/// The lines whose dispatchers have agreed, or are asked to agree, that trains depart without a request; see
/// <see cref="LineAgreement"/>. A line is known by the ids of the stations at its ends, in either order.
/// </summary>
internal sealed class LineAgreements
{
    private readonly Dictionary<(int, int), Agreement> _agreements = [];

    public LineAgreementState StateFor(int stationId, int neighbourId) =>
        !_agreements.TryGetValue(LineBetween(stationId, neighbourId), out var agreement) ? LineAgreementState.None :
        agreement.IsAccepted ? LineAgreementState.Agreed :
        agreement.ProposedBy == stationId ? LineAgreementState.Proposed :
        LineAgreementState.ProposedByNeighbour;

    public void Do(LineAgreementAction action, int stationId, int neighbourId)
    {
        var line = LineBetween(stationId, neighbourId);
        switch (action)
        {
            case LineAgreementAction.Propose:
                _agreements[line] = new(stationId, IsAccepted: false);
                break;
            case LineAgreementAction.Accept:
                _agreements[line] = new(neighbourId, IsAccepted: true);
                break;
            case LineAgreementAction.Reject or LineAgreementAction.Revoke:
                _agreements.Remove(line);
                break;
        }
    }

    public void EndAllOf(int stationId)
    {
        foreach (var line in _agreements.Keys.Where(line => line.Item1 == stationId || line.Item2 == stationId).ToList())
            _agreements.Remove(line);
    }

    public void Clear() => _agreements.Clear();

    private static (int, int) LineBetween(int one, int other) => one < other ? (one, other) : (other, one);

    private readonly record struct Agreement(int ProposedBy, bool IsAccepted);
}
