// GitHub Copilot: J21-5G Append Contract Models
// ElectronicJournalModels.cs
// Domain models for RMO electronic journal (C08 / C12) evidence storage.
// These are contract-only models; no persistence or orchestration behavior belongs here.

namespace Salryn.Core.Models;

/// <summary>
/// GitHub Copilot: J21-5G Append Contract Models
/// ElectronicJournalEntry represents a single RMO C08 journal anchor.
/// This is the compliance evidence root for an official document (receipt/invoice).
/// One entry should be created per sale that is approved for official output.
/// Entries are append-only and cannot be updated or deleted after creation.
/// </summary>
public sealed class ElectronicJournalEntry
{
    /// <summary>
    /// Unique journal entry identifier. Typically a GUID.
    /// GitHub Copilot: J21-5G Append Contract Models
    /// </summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// References the BIR machine profile (taxpayer, branch, machine serial).
    /// Must be active and accreditation-ready before official output is allowed.
    /// </summary>
    public Guid BirMachineProfileId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// References the completed sale in the POS system.
    /// This ties journal evidence to the original transaction.
    /// </summary>
    public Guid SaleId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// References the official document sequence (receipt or invoice range).
    /// Used to verify which numbered range this entry belongs to.
    /// </summary>
    public Guid OfficialDocumentSequenceId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// The allocated official document number (e.g., "RCP-2024-000001").
    /// Must be deterministic and non-repeating within its sequence range.
    /// </summary>
    public string OfficialDocumentNumber { get; init; } = default!;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Document kind: OFFICIAL_RECEIPT or OFFICIAL_INVOICE.
    /// Determines which sequence range and RMO requirement applies.
    /// </summary>
    public string DocumentKind { get; init; } = default!;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Timestamp of the original transaction (UTC).
    /// Preserved for audit and retention compliance.
    /// </summary>
    public DateTimeOffset TransactionTimestamp { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Cashier/user who created the original transaction.
    /// Used for accountability and shift/daily close reports.
    /// </summary>
    public Guid CashierUserId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Terminal or POS machine identifier (nullable for single-terminal MVP).
    /// May be required by future multi-terminal accreditation rules.
    /// </summary>
    public string? TerminalId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Official receipt/invoice snapshot in JSON format (nullable in J21-5G).
    /// Contains RMO-required fields: items, amounts, VAT buckets, totals.
    /// Populated by a later approved renderer and persistence phase.
    /// </summary>
    public string? SnapshotPayloadJson { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Cryptographic hash of the snapshot payload (nullable in J21-5G).
    /// Protects snapshot evidence integrity.
    /// Must be populated together with SnapshotPayloadJson or both null.
    /// </summary>
    public string? SnapshotPayloadHash { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Hash algorithm name (e.g., "SHA256") if SnapshotPayloadHash is set.
    /// Must be populated together with SnapshotPayloadHash or both null.
    /// </summary>
    public string? SnapshotHashAlgorithm { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Journal entry creation timestamp (UTC).
    /// Marks the moment the entry was appended to the journal.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Optional metadata in JSON format for future extensions.
    /// May store additional RMO or accreditation context.
    /// </summary>
    public string? MetadataJson { get; init; }
}

/// <summary>
/// GitHub Copilot: J21-5G Append Contract Models
/// ElectronicJournalEntryEvent represents an event linked to a journal entry.
/// Events are append-only corrections/markers for ORIGINAL, REPRINT, VOID, REFUND, CANCEL, EXPORT, PRESERVATION, or BACKUP_RECOVERY.
/// One ORIGINAL event must exist per journal entry.
/// Additional events record subsequent actions and must include a reason if they are reversals.
/// </summary>
public sealed class ElectronicJournalEntryEvent
{
    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Unique event identifier. Typically a GUID.
    /// </summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// References the journal entry this event belongs to.
    /// Multiple events can exist per entry (ORIGINAL + REPRINT/VOID/EXPORT/etc).
    /// </summary>
    public Guid JournalEntryId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Event type: ORIGINAL, REPRINT, VOID, REFUND, CANCEL, EXPORT, PRESERVATION, or BACKUP_RECOVERY.
    /// Only one ORIGINAL event is allowed per journal entry (enforced by unique index).
    /// </summary>
    public string EventType { get; init; } = default!;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Marker for ORIGINAL event (1 = true, 0 = false).
    /// Only set if event_type is ORIGINAL.
    /// Constraint ensures exactly one combination of markers is active per event type.
    /// </summary>
    public int OriginalMarker { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Marker for REPRINT event (1 = true, 0 = false).
    /// Only set if event_type is REPRINT.
    /// </summary>
    public int ReprintMarker { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Marker for VOID event (1 = true, 0 = false).
    /// Only set if event_type is VOID.
    /// Void events require a non-blank reason.
    /// </summary>
    public int VoidMarker { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Marker for REFUND event (1 = true, 0 = false).
    /// Only set if event_type is REFUND.
    /// Refund events require a non-blank reason.
    /// </summary>
    public int RefundMarker { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Marker for CANCEL event (1 = true, 0 = false).
    /// Only set if event_type is CANCEL.
    /// Cancel events require a non-blank reason.
    /// </summary>
    public int CancelMarker { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Cashier/user who created this event.
    /// Used for accountability and event source identification.
    /// </summary>
    public Guid CashierUserId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Reason for reversal (VOID/REFUND/CANCEL) or correction event.
    /// Required (non-null, non-empty) for reversal events.
    /// Database trigger enforces this rule at insert time.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// References the preservation batch if this is an EXPORT, PRESERVATION, or BACKUP_RECOVERY event.
    /// Required (non-null, non-empty) for preservation events.
    /// Database trigger enforces this rule at insert time.
    /// </summary>
    public Guid? PreservationBatchId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Event creation timestamp (UTC).
    /// Marks the moment the event was appended.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Optional metadata in JSON format for future extensions.
    /// May store additional audit or compliance context.
    /// </summary>
    public string? MetadataJson { get; init; }
}

/// <summary>
/// GitHub Copilot: J21-5G Append Contract Models
/// ElectronicJournalPreservationBatch represents a C12 preservation/export evidence anchor.
/// Preservation batches are created when journal entries are exported, preserved, or recovered.
/// They are append-only and link to journal entry events that triggered the preservation action.
/// </summary>
public sealed class ElectronicJournalPreservationBatch
{
    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Unique batch identifier. Typically a GUID.
    /// </summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Batch type: EXPORT, PRESERVATION, or BACKUP_RECOVERY.
    /// EXPORT: Manual export to external storage (file, USB, cloud, etc).
    /// PRESERVATION: Automatic/periodic archival to meet C12 retention compliance.
    /// BACKUP_RECOVERY: Restore from backup during disaster recovery.
    /// </summary>
    public string BatchType { get; init; } = default!;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Start timestamp of the journal entry range included in this batch (nullable).
    /// Helps identify which portion of the journal was preserved.
    /// </summary>
    public DateTimeOffset? RangeStartedAt { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// End timestamp of the journal entry range included in this batch (nullable).
    /// Helps identify which portion of the journal was preserved.
    /// </summary>
    public DateTimeOffset? RangeEndedAt { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Count of journal entries included in this preservation batch.
    /// Used for audit, verification, and retention reporting.
    /// </summary>
    public int JournalEntryCount { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Storage reference path or identifier where the preserved data is kept.
    /// May be a file path, S3 bucket URI, backup ID, or other storage reference.
    /// Nullable for batches that store metadata-only without external persistence yet.
    /// </summary>
    public string? StorageReference { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Cryptographic hash of the preserved data (nullable).
    /// Protects preservation evidence integrity.
    /// Populated when external storage is written.
    /// </summary>
    public string? FileHash { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// User who created this preservation batch.
    /// Used for audit and accountability.
    /// </summary>
    public Guid CreatedByUserId { get; init; }

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Batch creation timestamp (UTC).
    /// Marks the moment the batch record was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// GitHub Copilot: J21-5G Append Contract Models
    /// Optional metadata in JSON format for future extensions.
    /// May store batch parameters, compression info, encryption flags, or audit context.
    /// </summary>
    public string? MetadataJson { get; init; }
}
