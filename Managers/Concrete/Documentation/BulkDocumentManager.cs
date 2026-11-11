using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Common;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Bulk document operations (multi-upload, multi-delete, archive).
/// Replaces the Bulk Operations region of the
/// <c>DocumentationManager.BulkAndVerification</c> partial fragment
/// (T-0688). Validates per-document inputs by delegating to
/// <see cref="IBoatDocumentManager.ValidateDocumentUploadAsync"/> — the
/// only cross-interface call required by the split.
/// </summary>
public sealed class BulkDocumentManager : IBulkDocumentManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;
    private readonly IBoatDocumentManager _boatDocumentManager;

    public BulkDocumentManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService,
        IBoatDocumentManager boatDocumentManager)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
        _boatDocumentManager = boatDocumentManager;
    }

    public async Task<bool> BulkUploadDocumentsAsync(string userId, int boatId, List<BoatDocument> documents)
    {
        // Business validation
        if (!await ValidateBulkDocumentUploadAsync(userId, boatId, documents))
            return false;

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var result = await _documentationEngine.BulkUploadDocumentsAsync(userId, boatId, documents);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("BULK_UPLOAD_DOCUMENTS", "BoatDocument", boatId, userId, new object(), new { DocumentCount = documents.Count }, $"Bulk uploaded {documents.Count} documents");
        }

        return result;
    }

    public async Task<bool> ValidateBulkDocumentUploadAsync(string userId, int boatId, List<BoatDocument> documents)
    {
        // Business validation
        if (string.IsNullOrWhiteSpace(userId)) return false;
        if (boatId <= 0) return false;
        if (documents == null || !documents.Any()) return false;
        if (documents.Count > 50) return false; // Max 50 documents in bulk

        // Validate each document — delegates to the per-document validator
        // owned by IBoatDocumentManager (cross-interface dependency).
        foreach (var document in documents)
        {
            if (!await _boatDocumentManager.ValidateDocumentUploadAsync(userId, boatId, document))
                return false;
        }

        return true;
    }

    public async Task<bool> BulkDeleteDocumentsAsync(List<int> documentIds, string userId)
    {
        // Business validation
        if (documentIds == null || !documentIds.Any()) return false;
        if (documentIds.Count > 100) return false; // Max 100 deletions in bulk

        // Call engine for heavy processing
        var result = await _documentationEngine.BulkDeleteDocumentsAsync(documentIds, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("BULK_DELETE_DOCUMENTS", "BoatDocument", 0, userId, new object(), new { DocumentCount = documentIds.Count }, $"Bulk deleted {documentIds.Count} documents");
        }

        return result;
    }

    public async Task<bool> ArchiveOldDocumentsAsync(DateTime beforeDate)
    {
        // Business validation - only allow archiving documents older than 1 year
        if (beforeDate > DateTime.UtcNow.AddYears(-1))
            throw new ArgumentException("Can only archive documents older than 1 year");

        // Call engine for heavy processing
        return await _documentationEngine.ArchiveOldDocumentsAsync(beforeDate);
    }
}
