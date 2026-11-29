using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace TheSingularityWorkshop.CiAi.ContractTests;

public static class CiAiDevelopmentCapabilityArtifactBytesVerifierContractTests
{
    public static int Run()
    {
        var passed = 0;
        void Check(bool condition, string name)
        {
            if (!condition)
                throw new InvalidOperationException("CiAiDevelopmentCapabilityArtifactBytesVerifierContractTests failed: " + name);
            passed++;
        }

        var binding = CiAiDevelopmentCapabilityEvidenceContractTests.CreateBindingForGateTests();
        var envelope = CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForGateTests();
        var source = binding.ExpectedSourcePaths.ToDictionary(
            path => path,
            path => new CiAiTrustedSourceFile(path, System.Text.Encoding.UTF8.GetBytes("trusted:" + path)),
            StringComparer.Ordinal);
        var artifactBytes = binding.RequiredArtifactKinds.ToDictionary(
            kind => kind,
            kind => System.Text.Encoding.UTF8.GetBytes("artifact:" + kind),
            StringComparer.Ordinal);
        var bundlePath = binding.BundleFile;
        var archive = CreateArchive(binding, artifactBytes);
        var payload = CreatePayload(binding, artifactBytes, source);
        var digest = Convert.ToHexString(SHA256.HashData(archive)).ToLowerInvariant();
        var exactBinding = binding with
        {
            ArtifactDigest = "sha256:" + digest,
            ArtifactSizeBytes = archive.Length
        };
        var exactEvidence = envelope.Evidence! with
        {
            ArtifactDigest = exactBinding.ArtifactDigest,
            ArtifactSizeBytes = exactBinding.ArtifactSizeBytes
        };
        var exactEnvelope = new CiAiDevelopmentCapabilityEvidenceValidation(
            true, false, null, exactEvidence);

        var valid = CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, exactBinding, exactEnvelope, archive, source);
        Check(valid.IsValid && valid.MicroBundleBytes.Span.SequenceEqual(artifactBytes["microbundle"]),
            "exact-archive-and-source-blobs-are-verified");

        var wrongArchiveBinding = exactBinding with { ArtifactDigest = "sha256:" + new string('0', 64) };
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, wrongArchiveBinding, exactEnvelope, archive, source).ErrorCode ==
            "devcap.bytes-provider-digest-mismatch", "provider-api-digest-mismatch-blocks");

        var wrongSource = source.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        wrongSource[binding.ExpectedSourcePaths[0]] = new CiAiTrustedSourceFile(
            binding.ExpectedSourcePaths[0], System.Text.Encoding.UTF8.GetBytes("substituted"));
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, exactBinding, exactEnvelope, archive, wrongSource).ErrorCode ==
            "devcap.bytes-source-file-digest-mismatch:" + binding.ExpectedSourcePaths[0],
            "source-blob-substitution-blocks");

        var oversized = CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, exactBinding, exactEnvelope, archive, source,
            maximumArchiveBytes: archive.Length - 1);
        Check(oversized.ErrorCode == "devcap.bytes-archive-size-invalid",
            "archive-size-limit-is-enforced");

        var traversalArchive = CreateRawArchive(new Dictionary<string, byte[]>
        {
            ["../escape"] = [1]
        });
        var traversalBinding = exactBinding with
        {
            ArtifactDigest = "sha256:" + Convert.ToHexString(SHA256.HashData(traversalArchive)).ToLowerInvariant(),
            ArtifactSizeBytes = traversalArchive.Length
        };
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, traversalBinding, exactEnvelope, traversalArchive, source).ErrorCode ==
            "devcap.bytes-archive-entry-path-traversal", "archive-path-traversal-blocks");

        var duplicateArchive = CreateRawArchive(new[]
        {
            new KeyValuePair<string, byte[]>("same.bin", [1]),
            new KeyValuePair<string, byte[]>("same.bin", [2])
        });
        var duplicateBinding = exactBinding with
        {
            ArtifactDigest = "sha256:" + Convert.ToHexString(SHA256.HashData(duplicateArchive)).ToLowerInvariant(),
            ArtifactSizeBytes = duplicateArchive.Length
        };
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, duplicateBinding, exactEnvelope, duplicateArchive, source).ErrorCode ==
            "devcap.bytes-archive-entry-duplicate", "duplicate-archive-path-blocks");

        Check(!string.IsNullOrWhiteSpace(bundlePath), "bundle-path-is-explicitly-bound");
        return passed;
    }

    private static byte[] CreatePayload(
        CiAiDevelopmentCapabilityArtifactBinding binding,
        IReadOnlyDictionary<string, byte[]> artifacts,
        IReadOnlyDictionary<string, CiAiTrustedSourceFile> sourceFiles)
    {
        var declaredArtifacts = binding.RequiredArtifactKinds.Select(kind => new
        {
            kind,
            path = kind == "microbundle" ? binding.BundleFile : kind + ".bin",
            sha256 = Convert.ToHexString(SHA256.HashData(artifacts[kind])).ToLowerInvariant(),
            sizeBytes = artifacts[kind].LongLength
        }).ToArray();
        var declaredSources = binding.ExpectedSourcePaths.Select(path => new
        {
            path,
            sha256 = Convert.ToHexString(SHA256.HashData(sourceFiles[path].Content.Span)).ToLowerInvariant(),
            sizeBytes = sourceFiles[path].Content.Length
        }).ToArray();
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            artifacts = declaredArtifacts,
            sourceFiles = declaredSources
        });
    }

    private static byte[] CreateArchive(
        CiAiDevelopmentCapabilityArtifactBinding binding,
        IReadOnlyDictionary<string, byte[]> artifacts)
    {
        var entries = binding.RequiredArtifactKinds.ToDictionary(
            kind => kind == "microbundle" ? binding.BundleFile : kind + ".bin",
            kind => artifacts[kind],
            StringComparer.Ordinal);
        return CreateRawArchive(entries);
    }

    private static byte[] CreateRawArchive(IReadOnlyDictionary<string, byte[]> entries) =>
        CreateRawArchive(entries.Select(pair => pair).ToArray());

    private static byte[] CreateRawArchive(IReadOnlyList<KeyValuePair<string, byte[]>> entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var pair in entries)
            {
                var entry = archive.CreateEntry(pair.Key, CompressionLevel.NoCompression);
                using var output = entry.Open();
                output.Write(pair.Value);
            }
        }
        return stream.ToArray();
    }
}
