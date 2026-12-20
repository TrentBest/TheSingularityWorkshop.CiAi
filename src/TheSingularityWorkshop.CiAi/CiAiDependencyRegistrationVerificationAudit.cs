using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Durable audit evidence for a source snapshot that was verified before acceptance.
/// This record is descriptive evidence only: loading it never restores host trust.
/// A host must independently revalidate the evidence packet and protected workflow policy.
/// </summary>
public sealed record CiAiDependencyRegistrationVerificationAudit
{
    public const string CurrentSchema = "ciai.dependency-registration-source-audit.v1";

    public CiAiDependencyRegistrationVerificationAudit(
        string sourceRepository, string sourceCommitSha, long sourceRunId, int sourceRunAttempt,
        string evidencePayloadSha256, string evidencePacketJson, string workflowPath, string sourceRef,
        DateTimeOffset observedAt, string trustDecisionReasonCode, string trustDecisionRepository,
        string trustDecisionWorkflowPath, string observedWorkflowRef, string observedWorkflowSha,
        string approvedProtectedRef, string approvedProtectedRevisionSha,
        string observedContentSha256, string approvedContentSha256, bool trustedAtAcceptance)
    {
        Schema = CurrentSchema;
        SourceRepository = sourceRepository;
        SourceCommitSha = sourceCommitSha;
        SourceRunId = sourceRunId;
        SourceRunAttempt = sourceRunAttempt;
        EvidencePayloadSha256 = evidencePayloadSha256;
        EvidencePacketJson = evidencePacketJson;
        WorkflowPath = workflowPath;
        SourceRef = sourceRef;
        ObservedAt = observedAt;
        TrustDecisionReasonCode = trustDecisionReasonCode;
        TrustDecisionRepository = trustDecisionRepository;
        TrustDecisionWorkflowPath = trustDecisionWorkflowPath;
        ObservedWorkflowRef = observedWorkflowRef;
        ObservedWorkflowSha = observedWorkflowSha;
        ApprovedProtectedRef = approvedProtectedRef;
        ApprovedProtectedRevisionSha = approvedProtectedRevisionSha;
        ObservedContentSha256 = observedContentSha256;
        ApprovedContentSha256 = approvedContentSha256;
        TrustedAtAcceptance = trustedAtAcceptance;
        Validate();
    }

    public string Schema { get; init; }
    public string SourceRepository { get; }
    public string SourceCommitSha { get; }
    public long SourceRunId { get; }
    public int SourceRunAttempt { get; }
    public string EvidencePayloadSha256 { get; }
    public string EvidencePacketJson { get; }
    public string WorkflowPath { get; }
    public string SourceRef { get; }
    public DateTimeOffset ObservedAt { get; }
    public string TrustDecisionReasonCode { get; }
    public string TrustDecisionRepository { get; }
    public string TrustDecisionWorkflowPath { get; }
    public string ObservedWorkflowRef { get; }
    public string ObservedWorkflowSha { get; }
    public string ApprovedProtectedRef { get; }
    public string ApprovedProtectedRevisionSha { get; }
    public string ObservedContentSha256 { get; }
    public string ApprovedContentSha256 { get; }

    /// <summary>Historical audit fact, never an authority when this record is reloaded.</summary>
    public bool TrustedAtAcceptance { get; }

    internal static CiAiDependencyRegistrationVerificationAudit FromVerification(
        CiAiDependencyRegistrationSourceVerification verification)
    {
        ArgumentNullException.ThrowIfNull(verification);
        var trust = verification.TrustDecision;
        return new CiAiDependencyRegistrationVerificationAudit(
            verification.SourceRepository, verification.SourceCommitSha, verification.SourceRevision,
            verification.SourceRunAttempt, verification.EvidencePayloadSha256,
            verification.Evidence.ToJson(indented: false), verification.WorkflowPath, verification.SourceRef,
            verification.ObservedAt, trust.ReasonCode, trust.Repository, trust.WorkflowPath,
            trust.ObservedWorkflowRef, trust.ObservedWorkflowSha, trust.ApprovedProtectedRef,
            trust.ApprovedProtectedRevisionSha, trust.ObservedContentSha256, trust.ApprovedContentSha256,
            trust.IsTrusted);
    }

    internal void ValidateFor(CiAiDependencyRegistrationSnapshot snapshot, long sourceRevision)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ValidateFor(snapshot.SourceRepository, snapshot.SourceCommitSha, sourceRevision);
    }

    internal void ValidateFor(string sourceRepository, string sourceCommitSha, long sourceRevision)
    {
        Validate();
        if (!string.Equals(SourceRepository, sourceRepository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(SourceCommitSha, sourceCommitSha, StringComparison.OrdinalIgnoreCase) ||
            SourceRunId != sourceRevision)
            throw new InvalidDataException("Durable source audit identity does not match its dependency snapshot.");
    }

    private void Validate()
    {
        if (!string.Equals(Schema, CurrentSchema, StringComparison.Ordinal) ||
            !RepositoryIdentity.IsValid(SourceRepository) ||
            SourceCommitSha is not { Length: 40 } || !SourceCommitSha.All(Uri.IsHexDigit) ||
            SourceRunId <= 0 || SourceRunAttempt <= 0 ||
            !IsSha256(EvidencePayloadSha256) || string.IsNullOrWhiteSpace(EvidencePacketJson) ||
            string.IsNullOrWhiteSpace(WorkflowPath) ||
            string.IsNullOrWhiteSpace(SourceRef) || !SourceRef.StartsWith("refs/heads/", StringComparison.Ordinal) ||
            ObservedAt == default ||
            string.IsNullOrWhiteSpace(TrustDecisionReasonCode) ||
            !RepositoryIdentity.IsValid(TrustDecisionRepository) ||
            !string.Equals(TrustDecisionRepository, SourceRepository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(TrustDecisionWorkflowPath, WorkflowPath, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(ObservedWorkflowRef) ||
            ObservedWorkflowSha is not { Length: 40 } || !ObservedWorkflowSha.All(Uri.IsHexDigit) ||
            string.IsNullOrWhiteSpace(ApprovedProtectedRef) ||
            ApprovedProtectedRevisionSha is not { Length: 40 } || !ApprovedProtectedRevisionSha.All(Uri.IsHexDigit) ||
            !IsSha256(ObservedContentSha256) || !IsSha256(ApprovedContentSha256) ||
            !string.Equals(TrustDecisionReasonCode, "workflow-definition.matches-approved-protected-content", StringComparison.Ordinal) ||
            !string.Equals(ObservedContentSha256, ApprovedContentSha256, StringComparison.Ordinal) ||
            !TrustedAtAcceptance)
            throw new InvalidDataException("Durable source verification audit is incomplete or invalid.");

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(EvidencePacketJson))).ToLowerInvariant();
        if (!string.Equals(digest, EvidencePayloadSha256, StringComparison.Ordinal))
            throw new InvalidDataException("Durable source evidence packet digest is invalid.");

        // The required-check keys embedded in this historical packet are untrusted data.
        // Reuse them only as structural expectations so FromJson can validate the packet's
        // internal observation/job consistency. They are never host policy or authorization.
        CiWorkflowEvidencePacket packet;
        try
        {
            var structuralBindings = ReadStructuralRequiredCheckBindings(EvidencePacketJson);
            packet = CiWorkflowEvidencePacket.FromJson(
                EvidencePacketJson,
                SourceRepository,
                SourceRunId,
                SourceRunAttempt,
                EvidencePayloadSha256,
                workflowDefinitionTrusted: false,
                expectedRequiredChecks: structuralBindings);
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException)
        {
            throw new InvalidDataException("Durable source evidence packet is structurally invalid.", exception);
        }

        if (packet.RequiredChecks.Count == 0 ||
            !packet.EvidenceComplete ||
            !packet.CheckoutVerified ||
            packet.ObservedRun.Conclusion != CiRunConclusion.Success ||
            packet.RequiredChecks.Any(check =>
                check.State != "observed" || check.Status != "completed" || check.Conclusion != "success"))
            throw new InvalidDataException("Durable source evidence packet no longer proves complete successful required-check evidence.");

        var provenance = packet.Provenance;
        var observedRun = packet.ObservedRun;
        var workflowRefSeparator = provenance.WorkflowRef.LastIndexOf('@');
        var observedWorkflowBranchRef = workflowRefSeparator < 0
            ? string.Empty
            : provenance.WorkflowRef[(workflowRefSeparator + 1)..];

        if (!string.Equals(packet.Repository, SourceRepository, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(packet.CandidateSha, SourceCommitSha, StringComparison.OrdinalIgnoreCase) ||
            packet.RunId != SourceRunId ||
            packet.RunAttempt != SourceRunAttempt ||
            !string.Equals(packet.WorkflowPath, WorkflowPath, StringComparison.Ordinal) ||
            !string.Equals(packet.CandidateRef, SourceRef, StringComparison.Ordinal) ||
            packet.ObservedAt != ObservedAt ||
            !string.Equals(provenance.Repository, SourceRepository, StringComparison.OrdinalIgnoreCase) ||
            provenance.RunId != SourceRunId ||
            provenance.RunAttempt != SourceRunAttempt ||
            !string.Equals(provenance.WorkflowPath, WorkflowPath, StringComparison.Ordinal) ||
            !string.Equals(provenance.WorkflowRef, ObservedWorkflowRef, StringComparison.Ordinal) ||
            !string.Equals(provenance.WorkflowSha, ObservedWorkflowSha, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(provenance.EventName, "push", StringComparison.Ordinal) ||
            !string.Equals(provenance.EventRef, SourceRef, StringComparison.Ordinal) ||
            !string.Equals(provenance.CheckoutRef, SourceRef, StringComparison.Ordinal) ||
            !string.Equals(provenance.EventSha, SourceCommitSha, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(provenance.CheckoutSha, SourceCommitSha, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(observedRun.Repository, SourceRepository, StringComparison.OrdinalIgnoreCase) ||
            observedRun.RunId != SourceRunId ||
            observedRun.RunAttempt != SourceRunAttempt ||
            !string.Equals(observedRun.WorkflowPath, WorkflowPath, StringComparison.Ordinal) ||
            !string.Equals(observedRun.WorkflowRef, observedWorkflowBranchRef, StringComparison.Ordinal) ||
            !string.Equals(observedRun.WorkflowSha, provenance.EventSha, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(observedRun.Event, provenance.EventName, StringComparison.Ordinal) ||
            !string.Equals(observedRun.CandidateRef, SourceRef, StringComparison.Ordinal) ||
            !string.Equals(observedRun.CandidateSha, SourceCommitSha, StringComparison.OrdinalIgnoreCase) ||
            observedRun.ObservedAt != ObservedAt)
            throw new InvalidDataException("Durable source audit fields do not match the embedded exact-run evidence packet and provenance.");

        // A durable audit records the former decision; it cannot recreate the host's trust
        // decision. FromJson above deliberately reloads with workflowDefinitionTrusted:false.
        if (packet.WorkflowDefinitionTrusted)
            throw new InvalidDataException("Reloaded durable evidence must not restore workflow-definition trust.");
    }

    
    private static IReadOnlyList<CiWorkflowRequiredCheckBinding>? ReadStructuralRequiredCheckBindings(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Durable source evidence packet must be a JSON object.");
        if (!root.TryGetProperty("requiredChecks", out var requiredChecks))
            return null;
        if (requiredChecks.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Durable source required-check observations must be an array.");

        var bindings = new List<CiWorkflowRequiredCheckBinding>();
        foreach (var check in requiredChecks.EnumerateArray())
        {
            if (check.ValueKind != JsonValueKind.Object ||
                !check.TryGetProperty("key", out var key) || key.ValueKind != JsonValueKind.String ||
                !check.TryGetProperty("jobName", out var jobName) || jobName.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("Durable source required-check observation has no structural key/job identity.");
            bindings.Add(new CiWorkflowRequiredCheckBinding(key.GetString()!, jobName.GetString()!));
        }

        // An empty packet list carries no bindings; passing null preserves the parser's
        // distinction between absent host policy and a non-empty observed-check set.
        return bindings.Count == 0 ? null : Array.AsReadOnly(bindings.ToArray());
    }

    private static bool IsSha256(string value)
        => value is { Length: 64 } && value.All(Uri.IsHexDigit);
}
