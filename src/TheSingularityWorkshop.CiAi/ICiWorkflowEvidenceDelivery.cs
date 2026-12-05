namespace TheSingularityWorkshop.CiAi;

/// <summary>
/// Transport-neutral identity for a durable workflow-evidence payload. The same receipt ledger
/// acknowledges the exact unnumbered payload without treating it as authority.
/// </summary>
public interface ICiWorkflowEvidenceDelivery
{
    string DeliveryId { get; }
    string IdempotencyKey { get; }
    string Payload { get; }
    string PayloadSha256 { get; }
}
