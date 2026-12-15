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

        using var packet = JsonDocument.Parse(EvidencePacketJson);
        var root = packet.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("contractVersion", out var version) ||
            !version.TryGetInt32(out var parsedVersion) ||
            parsedVersion != CiWorkflowEvidencePacket.CurrentContractVersion ||
            !root.TryGetProperty("schema", out var schema) ||
            !string.Equals(schema.GetString(), CiWorkflowEvidencePacket.CurrentSchema, StringComparison.Ordinal))
            throw new InvalidDataException("Durable source evidence packet schema is unsupported.");
    }

    private static bool IsSha256(string value)
        => value is { Length: 64 } && value.All(Uri.IsHexDigit);
}
