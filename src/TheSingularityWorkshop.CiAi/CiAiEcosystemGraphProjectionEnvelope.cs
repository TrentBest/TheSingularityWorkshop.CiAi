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

    /// <summary>Creates a safe projection from a graph snapshot without retaining audit payloads or trust internals.</summary>
    public static CiAiEcosystemGraphProjectionEnvelope Create(
        CiAiEcosystemGraphSnapshot snapshot,
        DateTimeOffset projectedAt)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (projectedAt == default)
            throw new ArgumentException("Projection time is required.", nameof(projectedAt));

        var payload = FromSnapshot(snapshot);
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
            _payload.Sources is null)
            throw new InvalidDataException("Projection collections cannot be null.");
        if (_payload.Nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != _payload.Nodes.Length ||
            _payload.Edges.Select(edge => edge.Id).Distinct(StringComparer.Ordinal).Count() != _payload.Edges.Length)
            throw new InvalidDataException("Projection node and edge identities must be unique.");
        var nodeIds = _payload.Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        if (_payload.Edges.Any(edge => !nodeIds.Contains(edge.SourceNodeId) || !nodeIds.Contains(edge.TargetNodeId)))
            throw new InvalidDataException("Projection edge references a missing node.");
        if (_payload.ObservedSourceRepositories.Any(repository => !RepositoryIdentity.IsValid(repository)) ||
            _payload.ObservedSourceRepositories.Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.ObservedSourceRepositories.Length)
            throw new InvalidDataException("Projection observed sources must be canonical and unique.");
        if (_payload.Sources.Any(source =>
                !RepositoryIdentity.IsValid(source.SourceRepository) ||
                source.SourceCommitSha is not { Length: 40 } || !source.SourceCommitSha.All(Uri.IsHexDigit) ||
                source.SourceRevision < 1 || source.ObservedAt == default ||
                source.AcceptedRegistrationIds is null ||
                source.AcceptedRegistrationIds.Any(string.IsNullOrWhiteSpace) ||
                source.AcceptedRegistrationIds.Distinct(StringComparer.Ordinal).Count() != source.AcceptedRegistrationIds.Count) ||
            _payload.Sources.Select(source => source.SourceRepository).Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.Sources.Length ||
            !_payload.Sources.Select(source => source.SourceRepository).ToHashSet(StringComparer.OrdinalIgnoreCase)
                .SetEquals(_payload.ObservedSourceRepositories))
            throw new InvalidDataException("Projection source facts must be valid and match observed source identities exactly.");
        if (_payload.OutOfScopeSourceRepositories.Any(repository => !RepositoryIdentity.IsValid(repository)) ||
            _payload.OutOfScopeSourceRepositories.Distinct(StringComparer.OrdinalIgnoreCase).Count() != _payload.OutOfScopeSourceRepositories.Length ||
            _payload.OutOfScopeSourceRepositories.Any(repository =>
                _payload.ObservedSourceRepositories.Contains(repository, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("Projection out-of-scope source identities must be canonical, unique, and disjoint.");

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

    private static ProjectionPayload FromSnapshot(CiAiEcosystemGraphSnapshot snapshot)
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
        return new ProjectionPayload(
            snapshot.SchemaVersion,
            snapshot.FocalRepository,
            coverage,
            explanation,
            inventory,
            snapshot.ObservedSourceRepositories.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            snapshot.OutOfScopeSourceRepositories.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            snapshot.SourceManifest.OrderBy(x => x.SourceRepository, StringComparer.OrdinalIgnoreCase)
                .Select(x => new SourceFact(x.SourceRepository, x.SourceCommitSha, x.SourceRevision,
                    Array.AsReadOnly(x.AcceptedRegistrationIds.OrderBy(id => id, StringComparer.Ordinal).ToArray()), x.ObservedAt))
                .ToArray(),
            snapshot.Nodes.OrderBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray(),
            snapshot.Edges.OrderBy(x => x.Kind, StringComparer.Ordinal).ThenBy(x => x.SourceNodeId, StringComparer.Ordinal)
                .ThenBy(x => x.DeclarationOrder).ThenBy(x => x.CandidateOrder).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray());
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
        CiAiEcosystemGraphNode[] Nodes,
        CiAiEcosystemGraphEdge[] Edges);

    private sealed record InventoryFact(string ProviderIdentity, long Revision, string EvidencePayloadSha256);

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
