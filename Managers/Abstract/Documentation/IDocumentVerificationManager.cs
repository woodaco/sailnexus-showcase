using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Documentation;

/// <summary>
/// Document-verification workflow — run a verification + update the
/// stored verification result. Narrow slice of the old
/// <c>IDocumentationManager</c> god-interface (T-0688). Matches the
/// Document Verification region previously hosted in
/// <c>Managers/Concrete/Documentation/DocumentationManager.BulkAndVerification.cs</c>.
/// </summary>
public interface IDocumentVerificationManager
{
    Task<DocumentVerificationResult> VerifyDocumentAsync(int documentId, string verifiedBy);
    Task<bool> UpdateDocumentVerificationAsync(int documentId, DocumentVerificationResult result, string verifiedBy);
}
