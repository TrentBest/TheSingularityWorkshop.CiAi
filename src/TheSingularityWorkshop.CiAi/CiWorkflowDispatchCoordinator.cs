namespace TheSingularityWorkshop.CiAi;

public enum CiWorkflowDispatchCoordinatorDisposition
{
    AuthorizationDenied,
    AuthorizationReplayRejected,
    DispatchQueued,
    DispatchRejected,
    DispatchOutcomeUnknown
}

public sealed record CiWorkflowDispatchCoordinatorResult(
    CiWorkflowDispatchCoordinatorDisposition Disposition,
    string OutcomeCode,
    CiWorkflowDispatchAuthorizationDecision AuthorizationDecision,
    CiGitHubWorkflowDispatchResult? DispatchResult);

/// <summary>
/// The trusted-host orchestration boundary: evaluate fresh provider observations, atomically consume
/// one authorization, then issue exactly one workflow_dispatch request. An ambiguous dispatch outcome
/// is never retried with the consumed authorization.
/// </summary>
public static class CiWorkflowDispatchCoordinator
{
    public static async ValueTask<CiWorkflowDispatchCoordinatorResult> AuthorizeAndDispatchAsync(
        CiWorkflowDispatchAuthorizationSubject subject,
        CiWorkflowDispatchAuthorization authorization,
        CiWorkflowDispatchHostObservation observation,
        string authenticatedAuthorityIdentity,
        IReadOnlySet<string> trustedAuthorityIdentities,
        ICiWorkflowDispatchAuthorizationReplayLedger replayLedger,
        GitHubActionsWorkflowDispatchTransport transport,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(trustedAuthorityIdentities);
        ArgumentNullException.ThrowIfNull(replayLedger);
        ArgumentNullException.ThrowIfNull(transport);

        var decision = CiWorkflowDispatchAuthorizationEvaluator.Evaluate(
            subject,
            authorization,
            observation,
            authenticatedAuthorityIdentity,
            trustedAuthorityIdentities,
            replayLedger.ReadConsumedAuthorizationIds(),
            nowUtc);

        if (!decision.IsAuthorized)
            return new(CiWorkflowDispatchCoordinatorDisposition.AuthorizationDenied,
                decision.OutcomeCode, decision, null);

        // This atomic append is the one-shot boundary. It occurs after fresh evaluation and
        // immediately before the outbound request; no token or provider call precedes reservation.
        if (!replayLedger.TryConsume(authorization, nowUtc))
            return new(CiWorkflowDispatchCoordinatorDisposition.AuthorizationReplayRejected,
                "dispatch.authorization-replayed", decision, null);

        var dispatchRequest = new CiGitHubWorkflowDispatchRequest(
            subject.Repository,
            subject.WorkflowPath,
            subject.WorkflowDefinitionRef,
            subject.CandidateRef,
            subject.CandidateSha,
            subject.RequestId,
            subject.RequestId,
            authorization.AuthorizationId);

        var result = await transport.DispatchAsync(dispatchRequest, cancellationToken).ConfigureAwait(false);
        var disposition = result.Disposition switch
        {
            CiGitHubWorkflowDispatchDisposition.Queued => CiWorkflowDispatchCoordinatorDisposition.DispatchQueued,
            CiGitHubWorkflowDispatchDisposition.Rejected => CiWorkflowDispatchCoordinatorDisposition.DispatchRejected,
            _ => CiWorkflowDispatchCoordinatorDisposition.DispatchOutcomeUnknown
        };
        return new(disposition, result.OutcomeCode, decision, result);
    }
}
