using Maakom.Cases;
using Volo.Abp;

namespace Maakom.Common;

/// <summary>
/// Declarative state machine: an explicit table of allowed transitions.
/// Every lifecycle in the platform (case, coverage, referral, GOP, treatment, evacuation) is validated through one of these on the backend.
/// </summary>
public sealed class StateMachine<TState> where TState : struct, Enum
{
    private readonly Dictionary<TState, HashSet<TState>> _allowed;

    public StateMachine(CaseStateMachine machine, Dictionary<TState, TState[]> allowed)
    {
        Machine = machine;
        _allowed = allowed.ToDictionary(kv => kv.Key, kv => kv.Value.ToHashSet());
    }

    public CaseStateMachine Machine { get; }

    public bool CanTransition(TState from, TState to) =>
        _allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public IReadOnlyCollection<TState> AllowedFrom(TState from) =>
        _allowed.TryGetValue(from, out var targets) ? targets : (IReadOnlyCollection<TState>)Array.Empty<TState>();

    public void EnsureCanTransition(TState from, TState to)
    {
        if (!CanTransition(from, to))
        {
            throw new BusinessException(MaakomErrorCodes.InvalidTransition)
                .WithData("machine", Machine.ToString())
                .WithData("from", from.ToString())
                .WithData("to", to.ToString());
        }
    }

    public IEnumerable<(TState From, TState To)> AllTransitions() =>
        _allowed.SelectMany(kv => kv.Value.Select(t => (kv.Key, t)));
}
