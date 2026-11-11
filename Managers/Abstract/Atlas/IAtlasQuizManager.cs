using SailNexus.DTOs.Atlas;

namespace SailNexus.Managers.Abstract.Atlas;

/// <summary>
/// Atlas quiz fetch + grading. One of the six narrow interfaces that
/// replaced the <c>IAtlasManager</c> god-interface (T-0688).
/// </summary>
public interface IAtlasQuizManager
{
    /// <summary>
    /// Fetch a gradable quiz (correct answers stripped) for a slug.
    /// Shuffles and trims to the quiz's <c>QuestionsPerAttempt</c>.
    /// </summary>
    Task<QuizDto> GetQuizAsync(
        string quizSlug,
        CancellationToken ct = default);

    /// <summary>
    /// Grade a quiz submission. Returns the per-question breakdown
    /// with correct answers + explanations, updates the user's
    /// best-score state, and if the passing threshold is crossed
    /// for the first time, upgrades the linked entry to Mastered
    /// and awards the mastery XP bonus.
    /// </summary>
    Task<QuizGradeResultDto> GradeQuizAsync(
        string quizSlug,
        QuizSubmissionDto submission,
        string aspNetUserId,
        CancellationToken ct = default);
}
