using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi;

/// <summary>One exact source file fetched from the provider's immutable commit.</summary>
public sealed record CiAiTrustedSourceFile
{
    internal CiAiTrustedSourceFile(string path, ReadOnlyMemory<byte> content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
        Content = content;
    }

    public string Path { get; }
    public ReadOnlyMemory<byte> Content { get; }
}

/// <summary>Result of validating downloaded capability-artifact bytes against GitHub metadata and trusted source blobs.</summary>
public sealed record CiAiDevelopmentCapabilityArtifactBytesValidation(
    bool IsValid,
    string? ErrorCode,
    ReadOnlyMemory<byte> MicroBundleBytes,
    string? MicroBundleSha256);

/// <summary>
/// Independently verifies the downloaded capability ZIP and source-file claims.
/// The JSON envelope and every value inside it are untrusted; expected run/artifact
/// identity comes from <see cref="CiAiDevelopmentCapabilityArtifactBinding"/> and
/// source bytes must be fetched separately from the exact provider commit.
/// </summary>
public static class CiAiDevelopmentCapabilityArtifactBytesVerifier
{
    public const int DefaultMaximumArchiveBytes = 32 * 1024 * 1024;
    public const long DefaultMaximumEntryBytes = 8 * 1024 * 1024;
    public const long DefaultMaximumExpandedBytes = 24 * 1024 * 1024;

    public static CiAiDevelopmentCapabilityArtifactBytesValidation Verify(
        ReadOnlyMemory<byte> envelopePayload,
        CiAiDevelopmentCapabilityArtifactBinding binding,
        CiAiDevelopmentCapabilityEvidenceValidation envelopeValidation,
        ReadOnlyMemory<byte> downloadedArchive,
        IReadOnlyDictionary<string, CiAiTrustedSourceFile> trustedSourceFiles,
        int maximumArchiveBytes = DefaultMaximumArchiveBytes,
        long maximumEntryBytes = DefaultMaximumEntryBytes,
        long maximumExpandedBytes = DefaultMaximumExpandedBytes)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(envelopeValidation);
        ArgumentNullException.ThrowIfNull(trustedSourceFiles);

        try
        {
            Ensure(envelopeValidation.IsEnvelopeValid && envelopeValidation.Evidence is not null,
                "devcap.bytes-envelope-not-valid");
            var evidence = envelopeValidation.Evidence!;
            Ensure(string.Equals(evidence.ProviderRepository, binding.ProviderRepository, StringComparison.Ordinal) &&
                string.Equals(evidence.ArtifactName, binding.ArtifactName, StringComparison.Ordinal) &&
                evidence.ProviderArtifactId == binding.ProviderArtifactId &&
                string.Equals(evidence.ArtifactDigest, binding.ArtifactDigest, StringComparison.OrdinalIgnoreCase) &&
                evidence.ArtifactSizeBytes == binding.ArtifactSizeBytes,
                "devcap.bytes-envelope-binding-mismatch");
            Ensure(maximumArchiveBytes > 0 && maximumArchiveBytes <= DefaultMaximumArchiveBytes &&
                maximumEntryBytes > 0 && maximumEntryBytes <= DefaultMaximumEntryBytes &&
                maximumExpandedBytes > 0 && maximumExpandedBytes <= DefaultMaximumExpandedBytes,
                "devcap.bytes-limit-invalid");
            Ensure(!downloadedArchive.IsEmpty && downloadedArchive.Length <= maximumArchiveBytes,
                "devcap.bytes-archive-size-invalid");
            Ensure(downloadedArchive.Length == binding.ArtifactSizeBytes,
                "devcap.bytes-provider-size-mismatch");

            var archiveDigest = Convert.ToHexString(SHA256.HashData(downloadedArchive.Span)).ToLowerInvariant();
            Ensure(string.Equals("sha256:" + archiveDigest, binding.ArtifactDigest, StringComparison.OrdinalIgnoreCase),
                "devcap.bytes-provider-digest-mismatch");

            using var stream = new MemoryStream(downloadedArchive.ToArray(), writable: false);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
            long expandedBytes = 0;
            foreach (var entry in archive.Entries)
            {
                var path = NormalizeArchivePath(entry.FullName);
                Ensure(!string.IsNullOrEmpty(path), "devcap.bytes-archive-entry-path-invalid");
                Ensure(entries.TryAdd(path, entry), "devcap.bytes-archive-entry-duplicate");
                Ensure(entry.Length >= 0 && entry.Length <= maximumEntryBytes,
                    "devcap.bytes-archive-entry-size-invalid");
                expandedBytes = checked(expandedBytes + entry.Length);
                Ensure(expandedBytes <= maximumExpandedBytes, "devcap.bytes-archive-expanded-size-invalid");
            }

            using var document = JsonDocument.Parse(envelopePayload, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 32
            });
            var root = document.RootElement;
            var declaredArtifacts = ReadDeclaredArtifacts(root);
            Ensure(declaredArtifacts.Count > 0, "devcap.bytes-artifacts-missing");
            Ensure(entries.Count == declaredArtifacts.Count + 1,
                "devcap.bytes-archive-entry-set-mismatch");
            Ensure(entries.TryGetValue("evidence.json", out var envelopeEntry),
                "devcap.bytes-envelope-entry-missing");
            var archivedEnvelope = ReadBoundedEntry(envelopeEntry!, maximumEntryBytes);
            Ensure(archivedEnvelope.AsSpan().SequenceEqual(envelopePayload.Span),
                "devcap.bytes-envelope-entry-mismatch");

            byte[]? microBundleBytes = null;
            string? microBundleDigest = null;
            foreach (var artifact in declaredArtifacts)
            {
                Ensure(entries.TryGetValue(artifact.Path, out var entry),
                    "devcap.bytes-artifact-entry-missing:" + artifact.Kind);
                var bytes = ReadBoundedEntry(entry!, maximumEntryBytes);
                Ensure(bytes.LongLength == artifact.SizeBytes,
                    "devcap.bytes-artifact-size-mismatch:" + artifact.Kind);
                var digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                Ensure(string.Equals(digest, artifact.Sha256, StringComparison.OrdinalIgnoreCase),
                    "devcap.bytes-artifact-digest-mismatch:" + artifact.Kind);
                if (string.Equals(artifact.Kind, "microbundle", StringComparison.Ordinal))
                {
                    Ensure(string.Equals(artifact.Path, binding.BundleFile, StringComparison.Ordinal),
                        "devcap.bytes-bundle-path-mismatch");
                    microBundleBytes = bytes;
                    microBundleDigest = digest;
                }
            }

            Ensure(microBundleBytes is not null, "devcap.bytes-bundle-artifact-missing");
            VerifyMicroBundleIdentity(microBundleBytes, binding, trustedSourceFiles);
            VerifyTrustedSourceFiles(root, binding, trustedSourceFiles);
            return new CiAiDevelopmentCapabilityArtifactBytesValidation(
                true, null, microBundleBytes, microBundleDigest);
        }
        catch (InvalidDataException exception)
        {
            return Invalid(exception.Message);
        }
        catch (JsonException)
        {
            return Invalid("devcap.bytes-envelope-json-invalid");
        }
        catch (InvalidOperationException)
        {
            return Invalid("devcap.bytes-envelope-shape-invalid");
        }
        catch (KeyNotFoundException)
        {
            return Invalid("devcap.bytes-envelope-field-missing");
        }
        catch (OverflowException)
        {
            return Invalid("devcap.bytes-size-overflow");
        }
        catch (IOException)
        {
            return Invalid("devcap.bytes-archive-invalid");
        }
    }

    /// <summary>
    /// Validates the real FSMB binary container header, then validates the separate JSON
    /// manifest retrieved from the same immutable source commit. The packer stores ID in
    /// the binary header; version and provider identity are declared by the source manifest.
    /// </summary>
    private static void VerifyMicroBundleIdentity(
        ReadOnlyMemory<byte> microBundleBytes,
        CiAiDevelopmentCapabilityArtifactBinding binding,
        IReadOnlyDictionary<string, CiAiTrustedSourceFile> trustedSourceFiles)
    {
        const int headerSize = 20;
        Ensure(microBundleBytes.Length >= headerSize,
            "devcap.bytes-microbundle-header-truncated");
        var header = microBundleBytes.Span;
        Ensure(header[..4].SequenceEqual("FSMB"u8),
            "devcap.bytes-microbundle-magic-mismatch");
        Ensure(BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4)) == 1,
            "devcap.bytes-microbundle-schema-version-mismatch");
        Ensure(BinaryPrimitives.ReadUInt64LittleEndian(header.Slice(8, 8)) == (ulong)binding.BundleId,
            "devcap.bytes-microbundle-id-mismatch");
        var assemblySize = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(16, 4));
        Ensure(assemblySize > 0 && assemblySize == microBundleBytes.Length - headerSize,
            "devcap.bytes-microbundle-assembly-size-mismatch");

        var manifestPath = binding.ExpectedSourcePaths.SingleOrDefault(path =>
            string.Equals(path, "microbundle.json", StringComparison.Ordinal) ||
            path.EndsWith("/microbundle.json", StringComparison.Ordinal));
        Ensure(manifestPath is not null,
            "devcap.bytes-bundle-manifest-source-missing");
        Ensure(trustedSourceFiles.TryGetValue(manifestPath!, out var manifestSource),
            "devcap.bytes-bundle-manifest-source-unobserved");

        using var document = JsonDocument.Parse(manifestSource!.Content, new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 32
        });
        var root = document.RootElement;
        Ensure(root.ValueKind == JsonValueKind.Object,
            "devcap.bytes-microbundle-manifest-invalid");
        EnsureUniqueProperties(root, "devcap.bytes-microbundle-manifest-duplicate-property");
        Ensure(RequiredString(root, "schemaVersion") == "1.0",
            "devcap.bytes-microbundle-manifest-schema-mismatch");

        var bundle = root.GetProperty("bundle");
        Ensure(bundle.ValueKind == JsonValueKind.Object,
            "devcap.bytes-microbundle-manifest-bundle-invalid");
        EnsureUniqueProperties(bundle, "devcap.bytes-microbundle-manifest-bundle-duplicate-property");
        Ensure(bundle.TryGetProperty("id", out var id) &&
            id.ValueKind == JsonValueKind.Number && id.TryGetUInt64(out var bundleId) &&
            bundleId == (ulong)binding.BundleId,
            "devcap.bytes-microbundle-manifest-id-mismatch");
        Ensure(RequiredString(bundle, "version") == binding.BundleVersion,
            "devcap.bytes-microbundle-manifest-version-mismatch");
        _ = RequiredString(bundle, "name");

        var providers = bundle.GetProperty("providerIds");
        Ensure(providers.ValueKind == JsonValueKind.Array,
            "devcap.bytes-microbundle-manifest-providers-invalid");
        var providerIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers.EnumerateArray())
        {
            Ensure(provider.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(provider.GetString()),
                "devcap.bytes-microbundle-manifest-provider-invalid");
            Ensure(providerIds.Add(provider.GetString()!),
                "devcap.bytes-microbundle-manifest-provider-duplicate");
        }
        Ensure(providerIds.Contains(binding.CapabilityId),
            "devcap.bytes-microbundle-manifest-provider-mismatch");

        var capability = root.GetProperty("capability");
        Ensure(capability.ValueKind == JsonValueKind.Object,
            "devcap.bytes-microbundle-manifest-capability-invalid");
        EnsureUniqueProperties(capability, "devcap.bytes-microbundle-manifest-capability-duplicate-property");
        Ensure(RequiredString(capability, "id") == binding.CapabilityId,
            "devcap.bytes-microbundle-manifest-capability-id-mismatch");
    }

    private static void EnsureUniqueProperties(JsonElement element, string errorCode)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            Ensure(names.Add(property.Name), errorCode);
    }

    private static void VerifyTrustedSourceFiles(
        JsonElement root,
        CiAiDevelopmentCapabilityArtifactBinding binding,
        IReadOnlyDictionary<string, CiAiTrustedSourceFile> trustedSourceFiles)
    {
        var declared = root.GetProperty("sourceFiles");
        Ensure(declared.ValueKind == JsonValueKind.Array, "devcap.bytes-source-files-invalid");
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in declared.EnumerateArray())
        {
            var path = RequiredString(item, "path");
            Ensure(found.Add(path), "devcap.bytes-source-file-duplicate");
            if (!trustedSourceFiles.TryGetValue(path, out var trusted))
                throw new InvalidDataException("devcap.bytes-source-file-not-independently-observed:" + path);
            Ensure(string.Equals(trusted.Path, path, StringComparison.Ordinal),
                "devcap.bytes-source-file-path-mismatch:" + path);
            var declaredSize = RequiredInt64(item, "sizeBytes");
            var declaredDigest = RequiredString(item, "sha256");
            Ensure(trusted.Content.Length == declaredSize,
                "devcap.bytes-source-file-size-mismatch:" + path);
            var actualDigest = Convert.ToHexString(SHA256.HashData(trusted.Content.Span)).ToLowerInvariant();
            Ensure(string.Equals(actualDigest, declaredDigest, StringComparison.OrdinalIgnoreCase),
                "devcap.bytes-source-file-digest-mismatch:" + path);
        }
        Ensure(found.SetEquals(binding.ExpectedSourcePaths),
            "devcap.bytes-source-file-set-mismatch");
        Ensure(trustedSourceFiles.Count == binding.ExpectedSourcePaths.Count,
            "devcap.bytes-trusted-source-file-count-mismatch");
    }

    private static List<DeclaredArtifact> ReadDeclaredArtifacts(JsonElement root)
    {
        var array = root.GetProperty("artifacts");
        Ensure(array.ValueKind == JsonValueKind.Array, "devcap.bytes-artifact-list-invalid");
        var results = new List<DeclaredArtifact>();
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in array.EnumerateArray())
        {
            var kind = RequiredString(item, "kind");
            var path = NormalizeArchivePath(RequiredString(item, "path"));
            var digest = RequiredString(item, "sha256");
            var size = RequiredInt64(item, "sizeBytes");
            Ensure(kinds.Add(kind), "devcap.bytes-artifact-kind-duplicate");
            Ensure(paths.Add(path), "devcap.bytes-artifact-path-duplicate");
            Ensure(digest.Length == 64 && digest.All(Uri.IsHexDigit),
                "devcap.bytes-artifact-digest-invalid");
            Ensure(size > 0, "devcap.bytes-artifact-size-invalid");
            results.Add(new DeclaredArtifact(kind, path, digest, size));
        }
        return results;
    }

    private static byte[] ReadBoundedEntry(ZipArchiveEntry entry, long maximumBytes)
    {
        using var input = entry.Open();
        using var output = new MemoryStream(entry.Length <= int.MaxValue ? (int)entry.Length : 0);
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = input.Read(buffer, 0, buffer.Length);
            if (read == 0) break;
            total = checked(total + read);
            Ensure(total <= maximumBytes && total <= entry.Length,
                "devcap.bytes-archive-entry-expanded-size-invalid");
            output.Write(buffer, 0, read);
        }
        Ensure(total == entry.Length, "devcap.bytes-archive-entry-truncated");
        return output.ToArray();
    }

    private static string NormalizeArchivePath(string path)
    {
        Ensure(!string.IsNullOrWhiteSpace(path), "devcap.bytes-archive-entry-path-empty");
        Ensure(!path.StartsWith("/", StringComparison.Ordinal) &&
            !path.StartsWith("\\", StringComparison.Ordinal) &&
            !path.Contains(':') &&
            !path.Contains('\\'),
            "devcap.bytes-archive-entry-path-rooted");
        var segments = path.Split('/');
        Ensure(segments.All(segment => segment.Length > 0 && segment != "." && segment != ".."),
            "devcap.bytes-archive-entry-path-traversal");
        return string.Join("/", segments);
    }

    private static string RequiredString(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException("devcap.bytes-field-invalid:" + name);
        return value.GetString()!;
    }

    private static long RequiredInt64(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(name, out var value) ||
            !value.TryGetInt64(out var number))
            throw new InvalidDataException("devcap.bytes-field-invalid:" + name);
        return number;
    }

    private static void Ensure(bool condition, string errorCode)
    {
        if (!condition) throw new InvalidDataException(errorCode);
    }

    private static CiAiDevelopmentCapabilityArtifactBytesValidation Invalid(string errorCode) =>
        new(false, errorCode, ReadOnlyMemory<byte>.Empty, null);

    private sealed record DeclaredArtifact(string Kind, string Path, string Sha256, long SizeBytes);
}
