using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Documentation;
using SailNexus.Models.Common;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete.Documentation;

/// <summary>
/// Document-verification workflow — run a verification + update the
/// stored verification result. Replaces the Document Verification
/// region of the <c>DocumentationManager.BulkAndVerification</c>
/// partial fragment (T-0688).
/// </summary>
public sealed class DocumentVerificationManager : IDocumentVerificationManager
{
    private readonly IDocumentationEngine _documentationEngine;
    private readonly IAuditTrailService _auditTrailService;

    public DocumentVerificationManager(
        IDocumentationEngine documentationEngine,
        IAuditTrailService auditTrailService)
    {
        _documentationEngine = documentationEngine;
        _auditTrailService = auditTrailService;
    }

    public async Task<DocumentVerificationResult> VerifyDocumentAsync(int documentId, string verifiedBy)
    {
        // Business validation
        if (documentId <= 0) throw new ArgumentException("Invalid document ID");
        if (string.IsNullOrWhiteSpace(verifiedBy)) throw new ArgumentException("Verified by is required");

        // Call engine for heavy processing
        var result = await _documentationEngine.VerifyDocumentAsync(documentId);

        // Audit trail
        await _auditTrailService.LogActionAsync("VERIFY_DOCUMENT", "BoatDocument", documentId, verifiedBy, new object(), new { result.IsVerified }, $"Document verification: {(result.IsVerified ? "Passed" : "Failed")}");

        return result;
    }

    public async Task<bool> UpdateDocumentVerificationAsync(int documentId, DocumentVerificationResult result, string verifiedBy)
    {
        // Business validation
        if (documentId <= 0 || result == null) return false;

        // Call engine for heavy processing
        return await _documentationEngine.UpdateDocumentVerificationAsync(documentId, result, verifiedBy);
    }
}
