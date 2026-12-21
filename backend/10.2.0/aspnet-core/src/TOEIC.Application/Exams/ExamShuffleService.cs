using System;
using System.Collections.Generic;
using System.Linq;

namespace TOEIC.Exams;

public static class ExamShuffleService
{
    private static readonly string[] Labels = { "A", "B", "C", "D" };

    /// <summary>
    /// Generates a fixed shuffled snapshot of the exam when publishing:
    /// - Part 5 (AllowShuffleQuestion = true): shuffles question order within Part 5 (101..130).
    /// - Part 6 and Part 7 (AllowShuffleQuestion = false): preserves exact group and question order (131..200).
    /// - Options: shuffles A/B/C/D when AllowShuffleAnswers = true; IsCorrect always follows original option content.
    /// </summary>
    public static List<PublishedExamQuestion> BuildPublishedSnapshot(
        int examId,
        List<Question> allOriginalQuestions,
        int? seed = null)
    {
        var rng = seed.HasValue ? new Random(seed.Value) : new Random();
        var result = new List<PublishedExamQuestion>();

        var part5 = allOriginalQuestions
            .Where(q => q.ExamPart.PartNumber == 5)
            .OrderBy(q => q.QuestionNumber)
            .ToList();

        var part6And7 = allOriginalQuestions
            .Where(q => q.ExamPart.PartNumber == 6 || q.ExamPart.PartNumber == 7)
            .OrderBy(q => q.QuestionNumber)
            .ToList();

        // Shuffle Part 5 questions whose AllowShuffleQuestion == true while keeping fixed slots intact
        var p5Ordered = ShuffleRespectingFlags(part5, q => q.AllowShuffleQuestion, rng);

        int displayOrder = 1;
        for (int i = 0; i < p5Ordered.Count; i++)
        {
            var origQ = p5Ordered[i];
            int displayNumber = 101 + i;
            result.Add(CreatePublishedQuestion(examId, origQ, displayNumber, displayOrder++, rng));
        }

        // Part 6 & Part 7 always preserve their exact question number & order
        foreach (var origQ in part6And7)
        {
            result.Add(CreatePublishedQuestion(examId, origQ, origQ.QuestionNumber, displayOrder++, rng));
        }

        return result;
    }

    private static PublishedExamQuestion CreatePublishedQuestion(
        int examId,
        Question origQ,
        int displayQuestionNumber,
        int displayOrder,
        Random rng)
    {
        var origOptions = origQ.Options
            .OrderBy(o => o.OptionLabel, StringComparer.Ordinal)
            .ToList();

        var orderedOptions = origQ.AllowShuffleAnswers
            ? FisherYatesShuffle(origOptions, rng)
            : origOptions;

        var pubQ = new PublishedExamQuestion
        {
            ExamId = examId,
            OriginalQuestionId = origQ.Id,
            DisplayQuestionNumber = displayQuestionNumber,
            DisplayOrder = displayOrder,
            Options = new List<PublishedQuestionOption>()
        };

        for (int idx = 0; idx < orderedOptions.Count && idx < Labels.Length; idx++)
        {
            var origOpt = orderedOptions[idx];
            pubQ.Options.Add(new PublishedQuestionOption
            {
                OriginalOptionId = origOpt.Id,
                DisplayLabel = Labels[idx],
                IsCorrect = origOpt.IsCorrect // Follows option content!
            });
        }

        return pubQ;
    }

    private static List<T> ShuffleRespectingFlags<T>(List<T> items, Func<T, bool> canShuffle, Random rng)
    {
        var arr = items.ToArray();
        var movableIndices = new List<int>();
        var movableItems = new List<T>();

        for (int i = 0; i < arr.Length; i++)
        {
            if (canShuffle(arr[i]))
            {
                movableIndices.Add(i);
                movableItems.Add(arr[i]);
            }
        }

        var shuffled = FisherYatesShuffle(movableItems, rng);
        for (int i = 0; i < movableIndices.Count; i++)
        {
            arr[movableIndices[i]] = shuffled[i];
        }

        return arr.ToList();
    }

    private static List<T> FisherYatesShuffle<T>(IList<T> source, Random rng)
    {
        var list = new List<T>(source);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }
}
