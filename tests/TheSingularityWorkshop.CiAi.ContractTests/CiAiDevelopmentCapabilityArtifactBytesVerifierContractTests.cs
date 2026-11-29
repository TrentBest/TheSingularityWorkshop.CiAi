using System.Buffers.Binary;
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
        var manifestPath = binding.ExpectedSourcePaths.Single(path =>
            path.EndsWith("/microbundle.json", StringComparison.Ordinal));
        var manifestBytes = CreateManifest(binding, binding.BundleId);
        var source = binding.ExpectedSourcePaths.ToDictionary(
            path => path,
            path => new CiAiTrustedSourceFile(
                path,
                path == manifestPath
                    ? manifestBytes
                    : System.Text.Encoding.UTF8.GetBytes("trusted:" + path)),
            StringComparer.Ordinal);
        var artifactBytes = binding.RequiredArtifactKinds.ToDictionary(
            kind => kind,
            kind => kind == "microbundle"
                ? CreateBundleBytes(binding)
                : System.Text.Encoding.UTF8.GetBytes("artifact:" + kind),
            StringComparer.Ordinal);
        var bundlePath = binding.BundleFile;
        var payload = CreatePayload(binding, artifactBytes, source);
        var archive = CreateArchive(binding, artifactBytes, payload);
        var digest = Convert.ToHexString(SHA256.HashData(archive)).ToLowerInvariant();
        var exactBinding = binding with
        {
            ArtifactDigest = "sha256:" + digest,
            ArtifactSizeBytes = archive.Length
        };
        var exactEnvelope =
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(exactBinding);

        var valid = CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, exactBinding, exactEnvelope, archive, source);
        Check(valid.IsValid && valid.MicroBundleBytes.Span.SequenceEqual(artifactBytes["microbundle"]),
            "exact-archive-and-source-blobs-are-verified");

        var alteredEmbeddedEnvelope = payload.ToArray();
        alteredEmbeddedEnvelope[^1] ^= 0x01;
        var envelopeMismatchArchive = CreateArchive(binding, artifactBytes, alteredEmbeddedEnvelope);
        var envelopeMismatchBinding = exactBinding with
        {
            ArtifactDigest = "sha256:" + Convert.ToHexString(SHA256.HashData(envelopeMismatchArchive)).ToLowerInvariant(),
            ArtifactSizeBytes = envelopeMismatchArchive.Length
        };
        var envelopeMismatchValidation =
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(envelopeMismatchBinding);
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, envelopeMismatchBinding, envelopeMismatchValidation,
            envelopeMismatchArchive, source).ErrorCode == "devcap.bytes-envelope-entry-mismatch",
            "embedded-evidence-envelope-must-match-the-envelope-being-validated");

        var wrongIdentityArtifacts = artifactBytes.ToDictionary(
            pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal);
        BinaryPrimitives.WriteUInt64LittleEndian(
            wrongIdentityArtifacts["microbundle"].AsSpan(8, 8),
            (ulong)binding.BundleId + 1);
        var wrongIdentityPayload = CreatePayload(binding, wrongIdentityArtifacts, source);
        var wrongIdentityArchive = CreateArchive(binding, wrongIdentityArtifacts, wrongIdentityPayload);
        var wrongIdentityBinding = exactBinding with
        {
            ArtifactDigest = "sha256:" + Convert.ToHexString(SHA256.HashData(wrongIdentityArchive)).ToLowerInvariant(),
            ArtifactSizeBytes = wrongIdentityArchive.Length
        };
        var wrongIdentityEnvelope =
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(wrongIdentityBinding);
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            wrongIdentityPayload, wrongIdentityBinding, wrongIdentityEnvelope,
            wrongIdentityArchive, source).ErrorCode == "devcap.bytes-microbundle-id-mismatch",
            "microbundle-identity-is-parsed-from-the-artifact-not-trusted-from-the-envelope");

        var wrongManifestSource = source.ToDictionary(
            pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        wrongManifestSource[manifestPath] = new CiAiTrustedSourceFile(
            manifestPath, CreateManifest(binding, binding.BundleId + 1));
        var wrongManifestPayload = CreatePayload(binding, artifactBytes, wrongManifestSource);
        var wrongManifestArchive = CreateArchive(binding, artifactBytes, wrongManifestPayload);
        var wrongManifestBinding = exactBinding with
        {
            ArtifactDigest = "sha256:" + Convert.ToHexString(SHA256.HashData(wrongManifestArchive)).ToLowerInvariant(),
            ArtifactSizeBytes = wrongManifestArchive.Length
        };
        var wrongManifestEnvelope =
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(wrongManifestBinding);
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            wrongManifestPayload, wrongManifestBinding, wrongManifestEnvelope,
            wrongManifestArchive, wrongManifestSource).ErrorCode ==
            "devcap.bytes-microbundle-manifest-id-mismatch",
            "manifest-identity-is-bound-to-the-exact-source-commit");

        var trxVerified = new CiAiDevelopmentCapabilityEvidenceValidation(
            true, true, false, null, exactEnvelope.Evidence);
        var admitted = CiAiDevelopmentCapabilityEvidenceVerifier.VerifyArtifactBytes(
            payload, exactBinding, trxVerified, archive, source);
        Check(admitted.IsValid && admitted.ArtifactBytesVerified,
            "full-evidence-validation-is-admitted-only-after-archive-and-source-byte-verification");

        var admittedGate = CiAiRepositoryGateEvaluation.FromDevelopmentCapability(exactBinding, admitted);
        Check(admittedGate.State == CiAiPipelineGateState.Satisfied &&
            CiAiPipelineGateAdmissionPolicy.Evaluate(admittedGate.State).MayAllocateLlm,
            "only-the-combined-envelope-trx-and-byte-verification-result-can-admit-consumer-work");

        var waiting = CiAiDevelopmentCapabilityEvidenceVerifier.VerifyArtifactBytes(
            payload, exactBinding, exactEnvelope, archive, source);
        Check(!waiting.IsValid && !waiting.TestResultsVerified && !waiting.ArtifactBytesVerified,
            "byte-verification-cannot-bypass-unverified-test-results");

        var substitutedArtifacts = artifactBytes.ToDictionary(
            pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal);
        substitutedArtifacts["microbundle"][0] ^= 0x01;
        var substitutedInnerArchive = CreateArchive(binding, substitutedArtifacts, payload);
        var substitutedInnerBinding = exactBinding with
        {
            ArtifactDigest = "sha256:" + Convert.ToHexString(SHA256.HashData(substitutedInnerArchive)).ToLowerInvariant(),
            ArtifactSizeBytes = substitutedInnerArchive.Length
        };
        var substitutedInnerEnvelope =
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(substitutedInnerBinding);
        var substitutedInnerValidation = new CiAiDevelopmentCapabilityEvidenceValidation(
            true, true, false, null, substitutedInnerEnvelope.Evidence);
        var innerMismatch = CiAiDevelopmentCapabilityEvidenceVerifier.VerifyArtifactBytes(
            payload, substitutedInnerBinding, substitutedInnerValidation, substitutedInnerArchive, source);
        Check(!innerMismatch.IsValid &&
            innerMismatch.ErrorCode == "devcap.bytes-artifact-digest-mismatch:microbundle",
            "recomputed-outer-zip-digest-does-not-hide-inner-artifact-substitution");

        var substitutedArchive = archive.ToArray();
        substitutedArchive[^1] ^= 0x01;
        Check(CiAiDevelopmentCapabilityArtifactBytesVerifier.Verify(
            payload, exactBinding, exactEnvelope, substitutedArchive, source).ErrorCode ==
            "devcap.bytes-provider-digest-mismatch", "provider-api-digest-mismatch-blocks");

        var wrongSource = source.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var substitutedSourceBytes = source[binding.ExpectedSourcePaths[0]].Content.ToArray();
        substitutedSourceBytes[^1] ^= 0x01;
        wrongSource[binding.ExpectedSourcePaths[0]] = new CiAiTrustedSourceFile(
            binding.ExpectedSourcePaths[0], substitutedSourceBytes);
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
            payload, traversalBinding,
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(traversalBinding),
            traversalArchive, source).ErrorCode ==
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
            payload, duplicateBinding,
            CiAiDevelopmentCapabilityEvidenceContractTests.ParseValidationForArtifactBytesTests(duplicateBinding),
            duplicateArchive, source).ErrorCode ==
            "devcap.bytes-archive-entry-duplicate", "duplicate-archive-path-blocks");

        Check(!string.IsNullOrWhiteSpace(bundlePath), "bundle-path-is-explicitly-bound");
        return passed;
    }

    private static byte[] CreateBundleBytes(CiAiDevelopmentCapabilityArtifactBinding binding)
    {
        var assembly = System.Text.Encoding.UTF8.GetBytes("contract-test-managed-assembly");
        var bytes = new byte[20 + assembly.Length];
        "FSMB"u8.CopyTo(bytes.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 1);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8, 8), (ulong)binding.BundleId);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16, 4), (uint)assembly.Length);
        assembly.CopyTo(bytes.AsSpan(20));
        return bytes;
    }

    private static byte[] CreateManifest(
        CiAiDevelopmentCapabilityArtifactBinding binding,
        long bundleId) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = "1.0",
            bundle = new
            {
                id = (ulong)bundleId,
                version = binding.BundleVersion,
                name = "Contract Test Bundle",
                providerIds = new[] { binding.CapabilityId }
            },
            capability = new { id = binding.CapabilityId }
        });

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
        IReadOnlyDictionary<string, byte[]> artifacts,
        byte[] envelopePayload)
    {
        var entries = binding.RequiredArtifactKinds.ToDictionary(
            kind => kind == "microbundle" ? binding.BundleFile : kind + ".bin",
            kind => artifacts[kind],
            StringComparer.Ordinal);
        entries.Add("evidence.json", envelopePayload);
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
