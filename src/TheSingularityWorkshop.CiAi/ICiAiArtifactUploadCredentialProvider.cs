namespace TheSingularityWorkshop.CiAi;

/// <summary>Host-owned source of short-lived credentials for the registered CiAi artifact endpoint.</summary>
/// <remarks>Implementations must obtain credentials from host configuration or a secret provider; credentials must never be stored in CiAi source, evidence packets, or logs.</remarks>
public interface ICiAiArtifactUploadCredentialProvider
{
    ValueTask<string> GetBearerTokenAsync(CancellationToken cancellationToken = default);
}
