using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Immutable, renderer-independent public projection of an accepted ecosystem graph.
/// The semantic digest excludes projection time and presentation/layout data.
/// </summary>
public sealed class CiAiEcosystemGraphProjectionEnvelope
{
    public const string CurrentSchema = "ciai.ecosystem-graph-projection.v1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly ProjectionPayload _payload;

    private CiAiEcosystemGraphProjectionEnvelope(
        ProjectionPayload payload,
        DateTimeOffset projectedAt,
        string semanticSha256)
    {
        _payload = payload;
        ProjectedAt = projectedAt.ToUniversalTime();
        SemanticSha256 = semanticSha256;
        Validate();
    }

    public string Schema => CurrentSchema;
    public DateTimeOffset ProjectedAt { get; }
    public string SemanticSha256 { get; }
    public string GraphSchema => _payload.GraphSchema;
    public string FocalRepository => _payload.FocalRepository;
    public string Coverage => _payload.Coverage;
    public string CoverageExplanation => _payload.CoverageExplanation;
    public string? InventoryProviderIdentity => _payload.Inventory?.ProviderIdentity;
    public long? InventoryRevision => _payload.Inventory?.Revision;
    public string? InventoryEvidencePayloadSha256 => _payload.Inventory?.EvidencePayloadSha256;
    public IReadOnlyList<CiAiEcosystemGraphNode> Nodes => Array.AsReadOnly(_payload.Nodes);
    public IReadOnlyList<CiAiEcosystemGraphEdge> Edges => Array.AsReadOnly(_payload.Edges);
    public IReadOnlyList<string> ObservedSourceRepositories => Array.AsReadOnly(_payload.ObservedSourceRepositories);
    public IReadOnlyList<string> OutOfScopeSourceRepositories => Array.AsReadOnly(_payload.OutOfScopeSourceRepositories);
    public IReadOnlyList<SourceFact> Sources => Array.AsReadOnly(_payload.Sources);
    public string CurrentObservationReadiness => _payload.CurrentObservationReadiness;
    public IReadOnlyList<FreshnessFact> FreshnessFacts => Array.AsReadOnly(_payload.FreshnessFacts);
    public IReadOnlyList<DiagnosticFact> Diagnostics => Array.AsReadOnly(_payload.Diagnostics);
    public string? FreshnessPolicyId => _payload.FreshnessPolicy?.PolicyId;
    public long? MaximumObservationAgeTicks => _payload.FreshnessPolicy?.MaximumObservationAgeTicks;
    public DateTimeOffset? FreshnessEvaluatedAt => _payload.FreshnessPolicy?.EvaluatedAt;

    /// <summary>Creates a projection without making a current-observation freshness assertion.</summary>
    public static CiAiEcosystemGraphProjectionEnvelope Create(
        CiAiEcosystemGraphSnapshot snapshot,
        DateTimeOffset projectedAt)
        => CreateCore(snapshot, null, null, projectedAt);

    /// <summary>Creates a projection with explicit policy and caller-supplied evaluation time.</summary>
    public static CiAiEcosystemGraphProjectionEnvelope Create(
        CiAiEcosystemGraphSnapshot snapshot,
        CiAiEcosystemGraphFreshnessPolicy freshnessPolicy,
        DateTimeOffset evaluatedAt,
        DateTimeOffset projectedAt)
    {
        ArgumentNullException.ThrowIfNull(freshnessPolicy);
        if (evaluatedAt == default)
            throw new ArgumentException("Freshness evaluation time is required.", nameof(evaluatedAt));
        return CreateCore(snapshot, freshnessPolicy, evaluatedAt, projectedAt);
    }

    private static CiAiEcosystemGraphProjectionEnvelope CreateCore(
        CiAiEcosystemGraphSnapshot snapshot,
        CiAiEcosystemGraphFreshnessPolicy? freshnessPolicy,
        DateTimeOffset? evaluatedAt,
        DateTimeOffset projectedAt)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (projectedAt == default)
            throw new ArgumentException("Projection time is required.", nameof(projectedAt));
        var payload = FromSnapshot(snapshot, freshnessPolicy, evaluatedAt);
        return new CiAiEcosystemGraphProjectionEnvelope(payload, projectedAt, ComputeDigest(payload));
    }

    /// <summary>Serializes the immutable envelope in a stable property and collection order.</summary>
    public string ToJson()
    {
        var document = new EnvelopeDocument(CurrentSchema, ProjectedAt, SemanticSha256, _payload);
        return JsonSerializer.Serialize(document, JsonOptions);
    }

    /// <summary>
    /// Parses an envelope, rejects duplicate JSON properties at every object depth, and verifies
    /// its semantic digest before returning a usable projection.
    /// </summary>
    public static CiAiEcosystemGraphProjectionEnvelope FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Projection JSON is required.", nameof(json));

        using var document = JsonDocument.Parse(json);
        RejectDuplicateProperties(document.RootElement);
        var parsed = JsonSerializer.Deserialize<EnvelopeDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("Projection envelope is empty.");
        if (!string.Equals(parsed.Schema, CurrentSchema, StringComparison.Ordinal))
            throw new InvalidDataException($"Unsupported projection schema '{parsed.Schema}'.");
        if (parsed.Payload is null)
            throw new InvalidDataException("Projection payload is required.");

        return new CiAiEcosystemGraphProjectionEnvelope(
            parsed.Payload, parsed.ProjectedAt, parsed.SemanticSha256);
    }

    private void Validate()
    {
        if (_payload is null || !string.Equals(_payload.GraphSchema,
                CiAiEcosystemGraphSnapshot.CurrentSchema, StringComparison.Ordinal))
            throw new InvalidDataException("Projection graph schema is unsupported.");
        if (!RepositoryIdentity.IsValid(_payload.FocalRepository))
            throw new InvalidDataException("Projection focal repository is not canonical.");
        if (_payload.Coverage is not (nameof(CiAiEcosystemGraphCoverage.Partial) or
            nameof(CiAiEcosystemGraphCoverage.CompleteForInventory)))
            throw new InvalidDataException("Projection coverage state is unsupported.");
        if (ProjectedAt == default)
            throw new InvalidDataException("Projection timestamp is required.");
        if (SemanticSha256 is not { Length: 64 } || !SemanticSha256.All(Uri.IsHexDigit) ||
            !string.Equals(SemanticSha256, ComputeDigest(_payload), StringComparison.Ordinal))
            throw new InvalidDataException("Projection semantic digest does not match its canonical payload.");

        if (_payload.Nodes is null || _payload.Edges is null ||
            _payload.ObservedSourceRepositories is null || _payload.OutOfScopeSourceRepositories is null ||
            _payload.Sources is null || _payload.FreshnessFacts is null || _payload.Diagnostics is null)
            throw new InvalidDataException("Projection collections cannot be null.");
        if (_payload.Nodes.Any(node => node is null ||
                string.IsNullOrWhiteSpace(node.Id) || string.IsNullOrWhiteSpace(node.Kind) ||
                string.IsNullOrWhiteSpace(node.Label) || string.IsNullOrWhiteSpace(node.Details)) ||
            _payload.Nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != _payload.Nodes.Length)
            throw new InvalidDataException("Projection nodes must have complete, unique identities and public display facts.");
        foreach (var node in _payload.Nodes)
        {
            if (node.Kind is "repository" or "repository-focal")
            {
                if (!RepositoryIdentity.IsValid(node.Repository) ||
                    !string.Equals(node.Url, $"https://github.com/{node.Repository}", StringComparison.Ordinal) ||
                    (node.Kind == "repository-focal") != string.Equals(node.Repository, _payload.FocalRepository, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Projection repository node identity, focal designation, or canonical URL is invalid.");
            }
            else if (node.Kind == "adp-cluster")
            {
                if (string.IsNullOrWhiteSpace(node.Repository) || node.Url is not null)
                    throw new InvalidDataException("Projection ADP cluster node identity or URL is invalid.");
            }
            else
                throw new InvalidDataException("Projection node kind is unsupported.");
        }
        if (_payload.Nodes.Count(node => node.Kind == "repository-focal") != 1 ||
            !_payload.Nodes.SequenceEqual(_payload.Nodes.OrderBy(node => node.Kind, StringComparer.Ordinal)
                .ThenBy(node => node.Id, StringComparer.Ordinal)))
            throw new InvalidDataException("Projection nodes must contain one focal node and use canonical ordering.");

        if (_payload.Edges.Any(edge => edge is null || string.IsNullOrWhiteSpace(edge.Id) ||
                string.IsNullOrWhiteSpace(edge.SourceNodeId) || string.IsNullOrWhiteSpace(edge.TargetNodeId) ||
                string.IsNullOrWhiteSpace(edge.Kind) || string.IsNullOrWhiteSpace(edge.Label) ||
                string.IsNullOrWhiteSpace(edge.Details) || edge.DeclarationOrder < 0 || edge.CandidateOrder < 0) ||
            _payload.Edges.Select(edge => edge.Id).Distinct(StringComparer.Ordinal).Count() != _payload.Edges.Length)
            throw new InvalidDataException("Projection edges must have complete, unique identities and valid declaration ordering.");
        var nodeIds = _payload.Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        if (_payload.Edges.Any(edge => !nodeIds.Contains(edge.SourceNodeId) || !nodeIds.Contains(edge.TargetNodeId)))
            throw new InvalidDataException("Projection edge references a missing node.");
        if (_payload.Edges.Any(edge => edge.Kind == "adp-membership"
                ? edge.DeclarationOrder != 0 || edge.CandidateOrder != 0
                : edge.Kind is not ("required" or "optional" or "tooling" or "fallback-candidate")))
            throw new InvalidDataException("Projection edge kind or relationship ordering is unsupported.");
        if (!_payload.Edges.SequenceEqual(_payload.Edges.OrderBy(edge => edge.Kind, StringComparer.Ordinal)
                .ThenBy(edge => edge.SourceNodeId, StringComparer.Ordinal)
                .ThenBy(edge => edge.DeclarationOrder).ThenBy(edge => edge.CandidateOrder)
                .ThenBy(edge => edge.Id, StringComparer.Ordinal)))
            throw new InvalidDataException("Projection edges must use canonical ordering.");
        if (_payload.ObservedSourceRepositories.Any(repository => !RepositoryIdentity.IsValid(repository)) ||
            _payload.ObservedSourceRepositories.Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.ObservedSourceRepositories.Length)
            throw new InvalidDataException("Projection observed sources must be canonical and unique.");
        if (_payload.Sources.Any(source =>
                source is null || !RepositoryIdentity.IsValid(source.SourceRepository) ||
                source.SourceCommitSha is not { Length: 40 } || !source.SourceCommitSha.All(Uri.IsHexDigit) ||
                source.SourceRevision < 1 || source.ObservedAt == default ||
                source.AcceptedRegistrationIds is null ||
                source.AcceptedRegistrationIds.Any(string.IsNullOrWhiteSpace) ||
                source.AcceptedRegistrationIds.Distinct(StringComparer.Ordinal).Count() != source.AcceptedRegistrationIds.Count) ||
            _payload.Sources.Select(source => source.SourceRepository).Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.Sources.Length ||
            !_payload.Sources.Select(source => source.SourceRepository).ToHashSet(StringComparer.OrdinalIgnoreCase)
                .SetEquals(_payload.ObservedSourceRepositories))
            throw new InvalidDataException("Projection source facts must be valid and match observed source identities exactly.");
        if (_payload.FreshnessPolicy is null)
        {
            if (_payload.FreshnessFacts.Length != 0 ||
                !string.Equals(_payload.CurrentObservationReadiness, "NotEvaluated", StringComparison.Ordinal))
                throw new InvalidDataException("Freshness facts and readiness require an explicit policy.");
        }
        else
        {
            var policy = _payload.FreshnessPolicy;
            if (string.IsNullOrWhiteSpace(policy.PolicyId) || policy.PolicyId.Length > 128 ||
                policy.PolicyId.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_')) ||
                policy.MaximumObservationAgeTicks < 1 || policy.EvaluatedAt == default ||
                _payload.FreshnessFacts.Length != _payload.Sources.Length)
                throw new InvalidDataException("Projection freshness policy or source-fact cardinality is invalid.");
            var sourceByRepository = _payload.Sources.ToDictionary(x => x.SourceRepository, StringComparer.OrdinalIgnoreCase);
            var freshnessEvaluator = new CiAiEcosystemGraphFreshnessPolicy(
                policy.PolicyId, TimeSpan.FromTicks(policy.MaximumObservationAgeTicks));
            foreach (var fact in _payload.FreshnessFacts)
            {
                if (fact is null || !Enum.IsDefined(fact.Status) ||
                    !sourceByRepository.TryGetValue(fact.SourceRepository, out var source) ||
                    !string.Equals(fact.SourceCommitSha, source.SourceCommitSha, StringComparison.OrdinalIgnoreCase) ||
                    fact.SourceRevision != source.SourceRevision || fact.ObservedAt != source.ObservedAt ||
                    !string.Equals(fact.PolicyId, policy.PolicyId, StringComparison.Ordinal) ||
                    fact.MaximumObservationAgeTicks != policy.MaximumObservationAgeTicks ||
                    fact.EvaluatedAt != policy.EvaluatedAt)
                    throw new InvalidDataException("Projection freshness fact is not bound to its exact source and policy.");

                var expectedStatus = freshnessEvaluator.Evaluate(
                    source.SourceRepository, source.SourceCommitSha, source.SourceRevision,
                    source.ObservedAt, policy.EvaluatedAt).Status;
                if (fact.Status != expectedStatus)
                    throw new InvalidDataException("Projection freshness status does not match its source observation and policy.");
            }
            if (_payload.FreshnessFacts.Select(x => x.SourceRepository).Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.FreshnessFacts.Length ||
                !_payload.FreshnessFacts.Select(x => x.SourceRepository).SequenceEqual(
                    _payload.FreshnessFacts.Select(x => x.SourceRepository).OrderBy(x => x, StringComparer.OrdinalIgnoreCase), StringComparer.Ordinal))
                throw new InvalidDataException("Projection freshness facts must be unique and canonically ordered.");
            var expectedReadiness = _payload.FreshnessFacts.Length == 0 ? "NoObservedSources" :
                _payload.FreshnessFacts.All(x => x.Status == CiAiEcosystemGraphSourceFreshnessStatus.Fresh) ? "Fresh" : "Qualified";
            if (!string.Equals(_payload.CurrentObservationReadiness, expectedReadiness, StringComparison.Ordinal))
                throw new InvalidDataException("Projection current-observation readiness does not match its freshness facts.");
        }
        if (_payload.OutOfScopeSourceRepositories.Any(repository => !RepositoryIdentity.IsValid(repository)) ||
            _payload.OutOfScopeSourceRepositories.Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.OutOfScopeSourceRepositories.Length ||
            _payload.OutOfScopeSourceRepositories.Any(repository =>
                _payload.ObservedSourceRepositories.Contains(repository, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("Projection out-of-scope source identities must be canonical, unique, and disjoint.");
        if (_payload.Diagnostics.Any(diagnostic => diagnostic is null ||
                string.IsNullOrWhiteSpace(diagnostic.Code) ||
                diagnostic.Severity is not ("Information" or "Warning" or "Error") ||
                string.IsNullOrWhiteSpace(diagnostic.Subject) ||
                string.IsNullOrWhiteSpace(diagnostic.Message)) ||
            _payload.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Subject))
                .Distinct().Count() != _payload.Diagnostics.Length ||
            !_payload.Diagnostics.SequenceEqual(BuildDiagnostics(_payload)))
            throw new InvalidDataException("Projection diagnostics must be safe, unique, deterministic, and canonically ordered.");

        if (_payload.Coverage == nameof(CiAiEcosystemGraphCoverage.Partial))
        {
            if (_payload.Inventory is not null || _payload.OutOfScopeSourceRepositories.Length != 0)
                throw new InvalidDataException("Partial coverage cannot carry authoritative inventory provenance.");
        }
        else if (_payload.Inventory is null ||
                 string.IsNullOrWhiteSpace(_payload.Inventory.ProviderIdentity) ||
                 _payload.Inventory.Revision < 1 ||
                 _payload.Inventory.EvidencePayloadSha256 is not { Length: 64 } ||
                 !_payload.Inventory.EvidencePayloadSha256.All(Uri.IsHexDigit) ||
                 !_payload.ObservedSourceRepositories.Contains(_payload.FocalRepository, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Complete-for-inventory coverage requires matching inventory provenance and an observed focal source.");
        }
    }

    private static ProjectionPayload FromSnapshot(
        CiAiEcosystemGraphSnapshot snapshot,
        CiAiEcosystemGraphFreshnessPolicy? freshnessPolicy,
        DateTimeOffset? evaluatedAt)
    {
        var complete = snapshot.Coverage == CiAiEcosystemGraphCoverage.CompleteForInventory;
        var inventory = complete
            ? new InventoryFact(snapshot.InventoryProviderIdentity!, snapshot.InventoryRevision!.Value,
                snapshot.InventoryEvidencePayloadSha256!)
            : null;
        var coverage = snapshot.Coverage.ToString();
        var explanation = complete
            ? $"Source coverage is complete for installation inventory '{inventory!.ProviderIdentity}' at revision {inventory.Revision}; this is not global GitHub coverage."
            : "Partial: only the supplied, accepted source ledgers are represented; unobserved territory is unknown.";
        var sources = snapshot.SourceManifest.OrderBy(x => x.SourceRepository, StringComparer.OrdinalIgnoreCase)
            .Select(x => new SourceFact(x.SourceRepository, x.SourceCommitSha, x.SourceRevision,
                Array.AsReadOnly(x.AcceptedRegistrationIds.OrderBy(id => id, StringComparer.Ordinal).ToArray()), x.ObservedAt))
            .ToArray();
        var freshnessFacts = freshnessPolicy is null
            ? Array.Empty<FreshnessFact>()
            : sources.Select(source => freshnessPolicy.Evaluate(source.SourceRepository, source.SourceCommitSha,
                source.SourceRevision, source.ObservedAt, evaluatedAt!.Value))
                .Select(fact => new FreshnessFact(fact.SourceRepository, fact.SourceCommitSha, fact.SourceRevision,
                    fact.ObservedAt, fact.EvaluatedAt, fact.PolicyId, fact.MaximumObservationAgeTicks, fact.Status))
                .OrderBy(fact => fact.SourceRepository, StringComparer.OrdinalIgnoreCase).ToArray();
        var readiness = freshnessPolicy is null ? "NotEvaluated" :
            freshnessFacts.Length == 0 ? "NoObservedSources" :
            freshnessFacts.All(fact => fact.Status == CiAiEcosystemGraphSourceFreshnessStatus.Fresh) ? "Fresh" : "Qualified";
        var policyFact = freshnessPolicy is null ? null :
            new FreshnessPolicyFact(freshnessPolicy.PolicyId, freshnessPolicy.MaximumObservationAgeTicks, evaluatedAt!.Value.ToUniversalTime());
        var payload = new ProjectionPayload(
            snapshot.SchemaVersion,
            snapshot.FocalRepository,
            coverage,
            explanation,
            inventory,
            snapshot.ObservedSourceRepositories.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            snapshot.OutOfScopeSourceRepositories.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            sources,
            policyFact,
            freshnessFacts,
            readiness,
            snapshot.Nodes.OrderBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray(),
            snapshot.Edges.OrderBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.SourceNodeId, StringComparer.Ordinal)
                .ThenBy(x => x.DeclarationOrder).ThenBy(x => x.CandidateOrder).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray(),
            Array.Empty<DiagnosticFact>());
        return payload with { Diagnostics = BuildDiagnostics(payload) };
    }

    private static DiagnosticFact[] BuildDiagnostics(ProjectionPayload payload)
    {
        var diagnostics = new List<DiagnosticFact>();
        if (payload.Coverage == nameof(CiAiEcosystemGraphCoverage.Partial))
            diagnostics.Add(new DiagnosticFact("coverage.partial", "Information", payload.FocalRepository,
                "Only supplied accepted source ledgers are represented; unobserved territory remains unknown."));

        if (payload.FreshnessPolicy is null)
        {
            diagnostics.Add(new DiagnosticFact("freshness.not-evaluated", "Information", payload.FocalRepository,
                "Current observation freshness was not evaluated under an explicit policy."));
        }
        else if (payload.FreshnessFacts.Length == 0)
        {
            diagnostics.Add(new DiagnosticFact("freshness.no-observed-sources", "Information", payload.FocalRepository,
                "No accepted source observations are available to assess."));
        }

        foreach (var fact in payload.FreshnessFacts)
        {
            var diagnostic = fact.Status switch
            {
                CiAiEcosystemGraphSourceFreshnessStatus.Stale =>
                    new DiagnosticFact("source.freshness.stale", "Warning", fact.SourceRepository,
                        "Source observation exceeds the configured maximum age."),
                CiAiEcosystemGraphSourceFreshnessStatus.Unknown =>
                    new DiagnosticFact("source.freshness.unknown", "Warning", fact.SourceRepository,
                        "Source observation time is unknown."),
                CiAiEcosystemGraphSourceFreshnessStatus.FutureDated =>
                    new DiagnosticFact("source.freshness.future-dated", "Warning", fact.SourceRepository,
                        "Source observation time is later than the explicit evaluation time."),
                _ => null
            };
            if (diagnostic is not null)
                diagnostics.Add(diagnostic);
        }

        foreach (var repository in payload.OutOfScopeSourceRepositories)
            diagnostics.Add(new DiagnosticFact("source.out-of-scope", "Warning", repository,
                "Accepted source ledger is outside the selected installation inventory and is excluded from this projection."));

        return diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal)
            .ThenBy(item => item.Subject, StringComparer.Ordinal).ToArray();
    }

    private static string ComputeDigest(ProjectionPayload payload)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException($"Duplicate JSON property '{property.Name}' is not permitted.");
                RejectDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                RejectDuplicateProperties(item);
        }
    }

    private sealed record EnvelopeDocument(
        string Schema,
        DateTimeOffset ProjectedAt,
        string SemanticSha256,
        ProjectionPayload Payload);

    private sealed record ProjectionPayload(
        string GraphSchema,
        string FocalRepository,
        string Coverage,
        string CoverageExplanation,
        InventoryFact? Inventory,
        string[] ObservedSourceRepositories,
        string[] OutOfScopeSourceRepositories,
        SourceFact[] Sources,
        FreshnessPolicyFact? FreshnessPolicy,
        FreshnessFact[] FreshnessFacts,
        string CurrentObservationReadiness,
        CiAiEcosystemGraphNode[] Nodes,
        CiAiEcosystemGraphEdge[] Edges,
        DiagnosticFact[] Diagnostics);

    private sealed record InventoryFact(string ProviderIdentity, long Revision, string EvidencePayloadSha256);
    private sealed record FreshnessPolicyFact(string PolicyId, long MaximumObservationAgeTicks, DateTimeOffset EvaluatedAt);

    /// <summary>Stable, public-safe diagnostic derived from accepted projection facts.</summary>
    public sealed record DiagnosticFact(string Code, string Severity, string Subject, string Message);

    /// <summary>Policy-bound freshness classification for one exact source revision.</summary>
    public sealed record FreshnessFact(
        string SourceRepository,
        string SourceCommitSha,
        long SourceRevision,
        DateTimeOffset? ObservedAt,
        DateTimeOffset EvaluatedAt,
        string PolicyId,
        long MaximumObservationAgeTicks,
        CiAiEcosystemGraphSourceFreshnessStatus Status);

    /// <summary>Public-safe source identity facts; excludes raw evidence and protected-workflow trust details.</summary>
    public sealed class SourceFact
    {
        public SourceFact(
            string sourceRepository,
            string sourceCommitSha,
            long sourceRevision,
            IReadOnlyList<string> acceptedRegistrationIds,
            DateTimeOffset observedAt)
        {
            SourceRepository = sourceRepository;
            SourceCommitSha = sourceCommitSha;
            SourceRevision = sourceRevision;
            AcceptedRegistrationIds = Array.AsReadOnly(acceptedRegistrationIds.ToArray());
            ObservedAt = observedAt;
        }

        public string SourceRepository { get; }
        public string SourceCommitSha { get; }
        public long SourceRevision { get; }
        public IReadOnlyList<string> AcceptedRegistrationIds { get; }
        public DateTimeOffset ObservedAt { get; }
    }
}
