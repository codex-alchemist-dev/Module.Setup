namespace Cdax.Setup;

/// <summary>
/// Keeps the outcome of each apply, keyed by plan hash, so a repeat apply of the same hash returns it instead of applying again.
/// The first saved result for a hash is the one kept. The durable store is <c>PostgresApplyResultStore</c> in Cdax.Setup.Postgres; tests use an in-memory one.
/// </summary>
public interface IApplyResultStore
{
    /// <summary>Returns the saved apply result for a plan hash, or null when none is saved.</summary>
    /// <param name="planHash">The plan hash the result was saved under.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The saved result, or null.</returns>
    Task<SetupApplyResult?> TryGetAsync(string planHash, CancellationToken cancellationToken = default);

    /// <summary>Saves the apply result for a plan hash. The first result saved for a hash is kept; a later save does not replace it.</summary>
    /// <param name="planHash">The plan hash to save the result under.</param>
    /// <param name="result">The apply result to save.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    Task SaveAsync(string planHash, SetupApplyResult result, CancellationToken cancellationToken = default);
}
