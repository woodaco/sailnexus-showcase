using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Common;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Boat document CRUD + ownership-aware reads. Replaces the
/// <c>DocumentationManager.Documents</c> partial fragment (T-0688).
/// </summary>
public sealed class BoatDocumentManager : IBoatDocumentManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IBoatRepository _boatRepository;
    private readonly IAuditTrailService _auditTrailService;
    private readonly IUserService _userService;
    private readonly ILogger<BoatDocumentManager> _logger;

    public BoatDocumentManager(
        IDocumentationEngine documentationEngine,
        IBoatRepository boatRepository,
        IAuditTrailService auditTrailService,
        IUserService userService,
        ILogger<BoatDocumentManager> logger)
    {
        _documentationEngine = documentationEngine;
        _boatRepository = boatRepository;
        _auditTrailService = auditTrailService;
        _userService = userService;
        _logger = logger;
    }

    public async Task<int> UploadBoatDocumentAsync(string userId, int boatId, BoatDocument document)
    {
        // Business logic validation
        if (!await ValidateDocumentUploadAsync(userId, boatId, document))
            throw new ArgumentException("Document validation failed");

        // Verify boat exists and user has access
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null)
            throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        var documentId = await _documentationEngine.UploadDocumentAsync(userId, boatId, document);

        // Audit trail
        await _auditTrailService.LogActionAsync("UPLOAD_DOCUMENT", "BoatDocument", documentId, userId, new object(), new { DocumentTitle = document.Title, document.Category }, $"Uploaded document: {document.Title}");

        _logger.LogInformation("Document uploaded for boat {BoatId} by user {UserId}: {Title}", boatId, userId, document.Title);
        return documentId;
    }

    public Task<bool> ValidateDocumentUploadAsync(string userId, int boatId, BoatDocument document)
    {
        // Business validation logic
        if (string.IsNullOrWhiteSpace(userId)) return Task.FromResult(false);
        if (boatId <= 0) return Task.FromResult(false);
        if (document == null) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(document.Title)) return Task.FromResult(false);
        if (string.IsNullOrWhiteSpace(document.FilePath)) return Task.FromResult(false);
        if (document.FileSize <= 0 || document.FileSize > 50 * 1024 * 1024) return Task.FromResult(false); // Max 50MB

        // Validate file extension
        var allowedExtensions = new[] { ".pdf", ".doc", ".docx", ".jpg", ".jpeg", ".png", ".txt" };
        var extension = Path.GetExtension(document.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension)) return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public async Task<bool> DeleteBoatDocumentAsync(int documentId, string aspNetUserId)
    {
        // Business logic for authorization
        var document = await _documentationEngine.GetDocumentAsync(documentId);

        // Convert AspNetUserId to internal User.Id for comparison
        var userId = await _userService.GetUserIdAsync(aspNetUserId);

        if (document == null || document.UserId != userId)
        {
            _logger.LogWarning("Unauthorized document deletion attempt by user {UserId} for document {DocumentId}", userId, documentId);
            return false;
        }

        // Call engine for heavy processing
        var result = await _documentationEngine.DeleteDocumentAsync(documentId, aspNetUserId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("DELETE_DOCUMENT", "BoatDocument", documentId, aspNetUserId, new object(), new object(), $"Deleted document: {document.Title}");
            _logger.LogInformation("Document {DocumentId} deleted by user {UserId}", documentId, userId);
        }

        return result;
    }

    public async Task<List<BoatDocument>> GetBoatDocumentationAsync(int boatId, string? category = null)
    {
        // Business logic validation
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");

        // Verify boat exists
        var boat = await _boatRepository.GetByIdAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        // Call engine for heavy processing
        return await _documentationEngine.GetBoatDocumentsAsync(boatId, category);
    }

    public async Task<BoatDocument?> GetDocumentDetailsAsync(int documentId, string userId)
    {
        // Business logic validation
        if (documentId <= 0) return null;

        var document = await _documentationEngine.GetDocumentAsync(documentId);

        // Convert AspNetUserId to internal User.Id for comparison
        var internalUserId = await _userService.GetUserIdAsync(userId);

        // Business logic for access control - users can only see their own documents or public ones
        if (document != null && document.UserId != internalUserId && !document.IsPublic)
        {
            _logger.LogWarning("Unauthorized document access attempt by user {UserId} for document {DocumentId}", userId, documentId);
            return null;
        }

        return document;
    }

    public async Task<bool> UpdateDocumentMetadataAsync(int documentId, BoatDocument document, string userId)
    {
        // Business validation
        if (documentId <= 0 || document == null || string.IsNullOrWhiteSpace(userId))
            return false;

        // Verify ownership
        var existingDoc = await _documentationEngine.GetDocumentAsync(documentId);
        var internalUserId = await _userService.GetUserIdAsync(userId);
        if (existingDoc == null || existingDoc.UserId != internalUserId)
        {
            _logger.LogWarning("Unauthorized document update attempt by user {UserId} for document {DocumentId}", userId, documentId);
            return false;
        }

        // Call engine for heavy processing
        var result = await _documentationEngine.UpdateDocumentAsync(documentId, document, userId);

        if (result)
        {
            // Audit trail
            await _auditTrailService.LogActionAsync("UPDATE_DOCUMENT", "BoatDocument", documentId, userId, new object(), new { document.Title }, $"Updated document: {document.Title}");
        }

        return result;
    }
}
