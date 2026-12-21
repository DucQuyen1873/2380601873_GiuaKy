using Abp.Dependency;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using TOEIC.Exams.Dto;

namespace TOEIC.Exams;

public class ExamDraftEntry
{
    public string DraftToken { get; set; }
    public ParsedExamDto ParsedExam { get; set; }
    public List<ImportValidationErrorDto> StructuralErrors { get; set; } = new();
    public string TempImageFolder { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ExamDraftStore : ISingletonDependency
{
    private readonly ConcurrentDictionary<string, ExamDraftEntry> _drafts = new();

    public void SaveDraft(ExamDraftEntry entry)
    {
        CleanupExpired();
        _drafts[entry.DraftToken] = entry;
    }

    public ExamDraftEntry GetDraft(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        return _drafts.TryGetValue(token, out var entry) ? entry : null;
    }

    public void RemoveDraft(string token, bool deleteTempFiles = true)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        if (_drafts.TryRemove(token, out var entry) && deleteTempFiles && !string.IsNullOrEmpty(entry.TempImageFolder))
        {
            TryDeleteDirectory(entry.TempImageFolder);
        }
    }

    private void CleanupExpired()
    {
        var cutoff = DateTime.UtcNow.AddHours(-2);
        foreach (var kv in _drafts)
        {
            if (kv.Value.CreatedAtUtc < cutoff)
            {
                if (_drafts.TryRemove(kv.Key, out var expired))
                {
                    TryDeleteDirectory(expired.TempImageFolder);
                }
            }
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}
