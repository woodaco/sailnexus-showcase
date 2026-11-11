using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Atlas;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Abstract.Atlas;
using SailNexus.Models.Atlas;
using SailNexus.Services;
using SailNexus.Services.Atlas;
using SailNexus.Services.Journey;

namespace SailNexus.Managers.Concrete.Atlas;

/// <inheritdoc/>
public class AtlasQuizManager : IAtlasQuizManager
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly AtlasProgressionEngine _progression;
    private readonly IAtlasProgressionWriter _progressionWriter;
    private readonly IAtlasLiveBroadcaster _liveBroadcaster;
    private readonly IJourneyLiveBroadcaster _journeyBroadcaster;

    public AtlasQuizManager(
        SailboatNexusContext context,
        IUserService userService,
        AtlasProgressionEngine progression,
        IAtlasProgressionWriter progressionWriter,
        IAtlasLiveBroadcaster liveBroadcaster,
        IJourneyLiveBroadcaster journeyBroadcaster)
    {
        _context = context;
        _userService = userService;
        _progression = progression;
        _progressionWriter = progressionWriter;
        _liveBroadcaster = liveBroadcaster;
        _journeyBroadcaster = journeyBroadcaster;
    }

    public async Task<QuizDto> GetQuizAsync(string quizSlug, CancellationToken ct = default)
    {
        var quiz = await _context.AtlasQuizzes
            .AsNoTracking()
            .Include(q => q.CodexEntry)
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Slug == quizSlug && q.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Quiz '{quizSlug}' not found");

        var pool = quiz.Questions
            .OrderBy(_ => Guid.NewGuid())
            .Take(Math.Max(1, quiz.QuestionsPerAttempt))
            .Select(q => new QuizQuestionDto
            {
                Id = q.Id,
                Prompt = q.Prompt,
                Choices = AtlasJsonHelpers.DeserializeStringList(q.ChoicesJson),
                ImageUrl = q.ImageUrl,
            })
            .ToList();

        return new QuizDto
        {
            Id = quiz.Id,
            Slug = quiz.Slug,
            Title = quiz.Title,
            Description = quiz.Description,
            CodexEntryId = quiz.CodexEntryId,
            CodexEntrySlug = quiz.CodexEntry?.Slug,
            QuestionsPerAttempt = quiz.QuestionsPerAttempt,
            PassingScorePct = quiz.PassingScorePct,
            Questions = pool,
        };
    }

    public async Task<QuizGradeResultDto> GradeQuizAsync(
        string quizSlug,
        QuizSubmissionDto submission,
        string aspNetUserId,
        CancellationToken ct = default)
    {
        var quiz = await _context.AtlasQuizzes
            .Include(q => q.CodexEntry)
            .Include(q => q.Questions)
            .FirstOrDefaultAsync(q => q.Slug == quizSlug && q.Status == CodexStatus.Published, ct)
            ?? throw new KeyNotFoundException($"Quiz '{quizSlug}' not found");

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var now = DateTime.UtcNow;

        var answers = new List<QuizAnswerResultDto>();
        var correct = 0;
        var total = 0;

        foreach (var q in quiz.Questions)
        {
            if (!submission.Answers.TryGetValue(q.Id, out var submittedIdx))
            {
                continue;
            }
            total += 1;
            var isCorrect = submittedIdx == q.CorrectChoiceIndex;
            if (isCorrect) correct += 1;

            answers.Add(new QuizAnswerResultDto
            {
                QuestionId = q.Id,
                Prompt = q.Prompt,
                SubmittedChoiceIndex = submittedIdx,
                CorrectChoiceIndex = q.CorrectChoiceIndex,
                IsCorrect = isCorrect,
                Explanation = q.Explanation,
            });
        }

        var scorePct = total == 0 ? 0 : (int)Math.Round(correct * 100.0 / total);
        var passed = scorePct >= quiz.PassingScorePct;

        var isNewBest = false;
        var didMaster = false;
        var xpAwarded = 0;

        if (quiz.CodexEntryId is int entryId)
        {
            var state = await _context.AtlasUserCodexEntryStates
                .FirstOrDefaultAsync(s => s.UserId == userId && s.CodexEntryId == entryId, ct);

            var entry = await _context.AtlasCodexEntries
                .FirstOrDefaultAsync(e => e.Id == entryId, ct);

            if (state is null)
            {
                state = new UserCodexEntryState
                {
                    UserId = userId,
                    CodexEntryId = entryId,
                    State = CodexEntryStateKind.InProgress,
                    FirstReadAt = now,
                    LastReadAt = now,
                    ReadCount = 0,
                    CreatedDate = now,
                    UpdatedDate = now,
                };
                _context.AtlasUserCodexEntryStates.Add(state);
            }

            state.QuizAttempts += 1;
            state.LastQuizScorePct = scorePct;
            if (scorePct > state.BestQuizScorePct)
            {
                state.BestQuizScorePct = scorePct;
                isNewBest = true;
            }
            state.UpdatedDate = now;

            if (passed && state.State != CodexEntryStateKind.Mastered)
            {
                state.State = CodexEntryStateKind.Mastered;
                state.MasteredAt = now;
                didMaster = true;
            }

            if (didMaster && entry is not null)
            {
                var progress = await _progressionWriter.GetOrCreateProgressRowAsync(userId, ct);
                var rankBefore = progress.CurrentRank;
                var bonus = _progression.GetMasteryBonus(entry.Difficulty);
                xpAwarded = _progression.ApplyStreakMultiplier(bonus, progress.StreakDays);
                progress.XpTotal += xpAwarded;
                progress.EntriesMastered += 1;
                _progressionWriter.ApplyStreakBump(progress, now);
                _progressionWriter.RecomputeRank(progress, now);
                progress.UpdatedDate = now;

                _ = _liveBroadcaster.BroadcastEntryMasteredAsync(
                    aspNetUserId, entry.Id, entry.Slug, entry.Title, scorePct, xpAwarded, ct);
                _ = _liveBroadcaster.BroadcastXpAwardedAsync(
                    aspNetUserId, xpAwarded, progress.XpTotal, $"Mastered: {entry.Title}", ct);
                _ = _liveBroadcaster.BroadcastStreakUpdatedAsync(
                    aspNetUserId, progress.StreakDays, progress.LongestStreakDays, ct);

                // Journey feed fan-out so the Voyage globe flashes a mastery waypoint.
                var journeyEvt = new JourneyEvent
                {
                    Id = $"atlas-master:{state.Id}",
                    Type = JourneyEventType.CodexEntryMastered,
                    Timestamp = now,
                    Title = $"Mastered: {entry.Title}",
                    Subtitle = $"{scorePct}% on the quiz · +{xpAwarded} XP",
                    ThreadKey = $"atlas:{entry.Slug}",
                    ActionUrl = $"/app/atlas/entry/{entry.Slug}",
                    IsMilestone = scorePct == 100,
                    Metadata = new Dictionary<string, object?>
                    {
                        ["codexEntryId"] = entry.Id,
                        ["codexEntrySlug"] = entry.Slug,
                        ["quizScorePct"] = scorePct,
                    },
                };
                _ = _journeyBroadcaster.BroadcastEventAsync(aspNetUserId, journeyEvt, ct);

                if (progress.CurrentRank > rankBefore)
                {
                    var bandName = AtlasProgressionEngine.Bands
                        .First(b => b.Rank == progress.CurrentRank).Name;
                    _ = _liveBroadcaster.BroadcastRankAdvancedAsync(
                        aspNetUserId, progress.CurrentRank, bandName, progress.XpTotal, ct);
                }
            }
        }

        await _context.SaveChangesAsync(ct);

        // Broadcast quiz pass/perfect events (separate from mastery).
        if (passed && quiz.CodexEntry is not null)
        {
            var qEntry = quiz.CodexEntry;
            _ = _liveBroadcaster.BroadcastQuizPassedAsync(
                aspNetUserId, qEntry.Id, qEntry.Slug, qEntry.Title, scorePct, xpAwarded, ct);

            if (scorePct == 100)
            {
                _ = _liveBroadcaster.BroadcastQuizPerfectScoredAsync(
                    aspNetUserId, qEntry.Id, qEntry.Slug, qEntry.Title, xpAwarded, ct);
            }
        }

        return new QuizGradeResultDto
        {
            QuizId = quiz.Id,
            QuizSlug = quiz.Slug,
            TotalQuestions = total,
            CorrectAnswers = correct,
            ScorePct = scorePct,
            PassingScorePct = quiz.PassingScorePct,
            Passed = passed,
            IsNewBest = isNewBest,
            DidMasterEntry = didMaster,
            XpAwarded = xpAwarded,
            Answers = answers,
        };
    }
}
