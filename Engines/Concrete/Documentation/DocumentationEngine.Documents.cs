using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using System.Text.Json;

namespace SailNexus.Engines.Concrete;

public partial class DocumentationEngine
{

    public async Task<int> UploadDocumentAsync(string aspNetUserId, int boatId, BoatDocument document)
    {
        try
        {
            // Convert AspNetUserId to internal User.Id
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var documentEntity = new BoatDocumentEntity
            {
                BoatId = boatId,
                UserId = userId,
                Title = document.Title,
                Description = document.Description,
                Category = document.Category,
                FileName = document.FileName,
                FilePath = document.FilePath,
                ContentType = document.ContentType,
                FileSize = document.FileSize,
                DocumentDate = document.DocumentDate,
                UploadedAt = DateTime.UtcNow,
                UploadedBy = aspNetUserId,
                IsPublic = document.IsPublic,
                MetadataJson = JsonSerializer.Serialize(document.Metadata),
                TagsJson = JsonSerializer.Serialize(document.Tags),
                RelatedCost = document.RelatedCost,
                RelatedVendor = document.RelatedVendor,
                ExpirationDate = document.ExpirationDate
            };

            var id = await _repository.AddDocumentAsync(documentEntity);

            _logger.LogInformation("Document uploaded for boat {BoatId}: {Title}", boatId, document.Title);
            return id;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading document for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<bool> DeleteDocumentAsync(int documentId, string aspNetUserId)
    {
        try
        {
            // Convert AspNetUserId to internal User.Id
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var document = await _repository.FindDocumentAsync(documentId);
            if (document == null || document.UserId != userId) return false;

            if (FileExistsCheck(document.FilePath))
            {
                FileDeleteAction(document.FilePath);
            }

            await _repository.RemoveDocumentAsync(document);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting document {DocumentId}", documentId);
            return false;
        }
    }

    public async Task<List<BoatDocument>> GetBoatDocumentsAsync(int boatId, string? category = null)
    {
        try
        {
            var documents = await _repository.GetDocumentsByBoatAsync(boatId, category);
            return documents.Select(d => MapToBoatDocument(d)).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting documents for boat {BoatId}", boatId);
            return new List<BoatDocument>();
        }
    }

    public async Task<BoatDocument?> GetDocumentAsync(int documentId)
    {
        try
        {
            var document = await _repository.FindDocumentAsync(documentId);
            return document != null ? MapToBoatDocument(document) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting document {DocumentId}", documentId);
            return null;
        }
    }

    public async Task<bool> UpdateDocumentAsync(int documentId, BoatDocument document, string aspNetUserId)
    {
        try
        {
            // Convert AspNetUserId to internal User.Id
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var existingDoc = await _repository.FindDocumentAsync(documentId);
            if (existingDoc == null || existingDoc.UserId != userId) return false;

            existingDoc.Title = document.Title;
            existingDoc.Description = document.Description;
            existingDoc.Category = document.Category;
            existingDoc.MetadataJson = JsonSerializer.Serialize(document.Metadata);
            existingDoc.TagsJson = JsonSerializer.Serialize(document.Tags);
            existingDoc.RelatedCost = document.RelatedCost;
            existingDoc.RelatedVendor = document.RelatedVendor;
            existingDoc.ExpirationDate = document.ExpirationDate;

            await _repository.UpdateDocumentAsync(existingDoc);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating document {DocumentId}", documentId);
            return false;
        }
    }

}
