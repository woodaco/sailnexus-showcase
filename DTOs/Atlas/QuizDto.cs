namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Public quiz shape — the correct answer index is stripped; only the
/// server can grade. Questions are pre-shuffled and trimmed to the
/// <c>QuestionsPerAttempt</c> count before delivery.
/// </summary>
public class QuizDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? CodexEntryId { get; set; }
    public string? CodexEntrySlug { get; set; }
    public int QuestionsPerAttempt { get; set; }
    public int PassingScorePct { get; set; }
    public List<QuizQuestionDto> Questions { get; set; } = new();
}

public class QuizQuestionDto
{
    public int Id { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public List<string> Choices { get; set; } = new();
    public string? ImageUrl { get; set; }
    // Correct answer + explanation intentionally omitted — revealed only
    // in the grade response.
}

public class QuizSubmissionDto
{
    /// <summary>Map of <c>questionId → selectedChoiceIndex (0-based)</c>.</summary>
    public Dictionary<int, int> Answers { get; set; } = new();
}

public class QuizGradeResultDto
{
    public int QuizId { get; set; }
    public string QuizSlug { get; set; } = string.Empty;
    public int TotalQuestions { get; set; }
    public int CorrectAnswers { get; set; }
    public int ScorePct { get; set; }
    public int PassingScorePct { get; set; }
    public bool Passed { get; set; }
    public bool IsNewBest { get; set; }
    public bool DidMasterEntry { get; set; }
    public int XpAwarded { get; set; }
    public List<QuizAnswerResultDto> Answers { get; set; } = new();
}

public class QuizAnswerResultDto
{
    public int QuestionId { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public int SubmittedChoiceIndex { get; set; }
    public int CorrectChoiceIndex { get; set; }
    public bool IsCorrect { get; set; }
    public string? Explanation { get; set; }
}
