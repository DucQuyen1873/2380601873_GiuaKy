using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TOEIC.Exams.Dto;
using Paragraph = DocumentFormat.OpenXml.Wordprocessing.Paragraph;
using Table = DocumentFormat.OpenXml.Wordprocessing.Table;
using TableRow = DocumentFormat.OpenXml.Wordprocessing.TableRow;
using TableCell = DocumentFormat.OpenXml.Wordprocessing.TableCell;
using WText = DocumentFormat.OpenXml.Wordprocessing.Text;
using WBreak = DocumentFormat.OpenXml.Wordprocessing.Break;

namespace TOEIC.Exams;

public static class DocxExamParser
{
    public const string StudentPrefix = "2380601873";

    private static readonly Regex TagLineRegex = new(
        @"^\[(\d+)_([A-Z0-9_]+)\]\s*(.*)$",
        RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex QuestionTagRegex = new(
        @"^Q(\d+)$",
        RegexOptions.Compiled);

    private static readonly Regex InsertionOptionRegex = new(
        @"^\[[1-4]\]$",
        RegexOptions.Compiled);

    public static (ParsedExamDto Parsed, List<ImportValidationErrorDto> ParseErrors) Parse(
        Stream docxStream,
        string sourceFileName,
        string draftToken,
        string tempImageRootDiskPath)
    {
        var parsed = new ParsedExamDto
        {
            SourceFileName = sourceFileName
        };
        var errors = new List<ImportValidationErrorDto>();

        Directory.CreateDirectory(tempImageRootDiskPath);
        int imageCounter = 0;
        int tempQuestionIndex = 0;

        using var wordDoc = WordprocessingDocument.Open(docxStream, false);
        var mainPart = wordDoc.MainDocumentPart;
        var body = mainPart?.Document?.Body;
        if (body == null)
        {
            errors.Add(new ImportValidationErrorDto
            {
                Field = "File",
                Reason = "File Word không có nội dung hợp lệ."
            });
            return (parsed, errors);
        }

        ParsedPartDto currentPart = null;
        ParsedGroupDto currentGroup = null;
        ParsedPassageDto currentPassage = null;
        ParsedQuestionDto currentQuestion = null;
        var passageHtmlBuilder = new StringBuilder();
        var passagePlainBuilder = new StringBuilder();

        void FlushPassage()
        {
            if (currentPassage != null)
            {
                currentPassage.ContentHtml = passageHtmlBuilder.ToString().Trim();
                currentPassage.ContentPlainText = passagePlainBuilder.ToString().Trim();
                passageHtmlBuilder.Clear();
                passagePlainBuilder.Clear();
            }
        }

        foreach (var element in body.ChildElements)
        {
            if (element is Table tbl)
            {
                if (currentPassage != null)
                {
                    var (tblHtml, tblPlain) = ConvertTable(tbl);
                    passageHtmlBuilder.AppendLine(tblHtml);
                    passagePlainBuilder.AppendLine(tblPlain);
                }
                else
                {
                    errors.Add(new ImportValidationErrorDto
                    {
                        PartNumber = currentPart?.PartNumber,
                        Field = "Table",
                        Reason = "Phát hiện bảng nằm ngoài thẻ [2380601873_PASSAGE] ... [2380601873_ENDPASSAGE]."
                    });
                }
                continue;
            }

            if (element is not Paragraph para)
            {
                continue;
            }

            // Check embedded images inside paragraph
            var blips = para.Descendants<Blip>().ToList();
            if (blips.Any())
            {
                if (currentPassage != null)
                {
                    foreach (var blip in blips)
                    {
                        var relId = blip.Embed?.Value;
                        if (string.IsNullOrEmpty(relId)) continue;
                        if (mainPart.GetPartById(relId) is ImagePart imgPart)
                        {
                            imageCounter++;
                            var ext = GetImageExtension(imgPart.ContentType);
                            var fileName = $"img_{imageCounter:D3}{ext}";
                            var diskPath = System.IO.Path.Combine(tempImageRootDiskPath, fileName);
                            using (var src = imgPart.GetStream())
                            using (var dst = File.Create(diskPath))
                            {
                                src.CopyTo(dst);
                            }
                            currentPassage.Images.Add(new ParsedImageDto
                            {
                                FileName = fileName,
                                TempDiskPath = diskPath,
                                TempUrl = $"/uploads/drafts/{draftToken}/{fileName}",
                                DisplayOrder = currentPassage.Images.Count + 1
                            });
                        }
                    }
                }
                else
                {
                    errors.Add(new ImportValidationErrorDto
                    {
                        PartNumber = currentPart?.PartNumber,
                        Field = "Image",
                        Reason = "Phát hiện hình ảnh nằm ngoài thẻ [2380601873_PASSAGE] ... [2380601873_ENDPASSAGE]."
                    });
                }
            }

            var rawText = ExtractParagraphText(para).Trim();
            if (string.IsNullOrEmpty(rawText))
            {
                continue;
            }

            var match = TagLineRegex.Match(rawText);
            if (!match.Success)
            {
                if (currentPassage != null)
                {
                    var encoded = WebUtility.HtmlEncode(rawText).Replace("\n", "<br/>");
                    passageHtmlBuilder.AppendLine($"<p>{encoded}</p>");
                    passagePlainBuilder.AppendLine(rawText);
                }
                else if (currentQuestion != null)
                {
                    // Multi-line continuation of question stem
                    currentQuestion.Content = string.IsNullOrEmpty(currentQuestion.Content)
                        ? rawText
                        : currentQuestion.Content + "\n" + rawText;
                }
                else
                {
                    errors.Add(new ImportValidationErrorDto
                    {
                        PartNumber = currentPart?.PartNumber,
                        Field = "Tag",
                        Reason = $"Văn bản không có thẻ hợp lệ: \"{Truncate(rawText, 60)}\"."
                    });
                }
                continue;
            }

            var prefix = match.Groups[1].Value;
            var tagName = match.Groups[2].Value;
            var tagValue = match.Groups[3].Value.Trim();

            if (prefix != StudentPrefix)
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = currentPart?.PartNumber,
                    QuestionNumber = currentQuestion?.QuestionNumber,
                    Field = "Prefix",
                    Reason = $"Thẻ [{prefix}_{tagName}] sai mã sinh viên bắt buộc (phải bắt đầu bằng {StudentPrefix})."
                });
                continue;
            }

            switch (tagName)
            {
                case "EXAM":
                    parsed.Title = tagValue;
                    break;

                case "TIME":
                    if (int.TryParse(tagValue, out var minutes) && minutes > 0)
                    {
                        parsed.DurationMinutes = minutes;
                    }
                    else
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            Field = "TIME",
                            Reason = $"Giá trị thời gian làm bài [{StudentPrefix}_TIME] = \"{tagValue}\" không hợp lệ (phải là số nguyên dương)."
                        });
                    }
                    break;

                case "PART":
                    if (currentQuestion != null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            QuestionNumber = currentQuestion.QuestionNumber,
                            Field = "ENDQ",
                            Reason = $"Câu {currentQuestion.QuestionNumber} thiếu thẻ đóng [{StudentPrefix}_ENDQ]."
                        });
                        AttachQuestion(currentPart, currentGroup, currentQuestion);
                        currentQuestion = null;
                    }
                    if (currentPassage != null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "ENDPASSAGE",
                            Reason = $"Thiếu thẻ đóng [{StudentPrefix}_ENDPASSAGE] trước khi chuyển Part."
                        });
                        FlushPassage();
                        currentPassage = null;
                    }
                    if (currentGroup != null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "ENDGROUP",
                            Reason = $"Nhóm {currentGroup.GroupCode} thiếu thẻ đóng [{StudentPrefix}_ENDGROUP]."
                        });
                        currentGroup = null;
                    }

                    if (byte.TryParse(tagValue, out var partNum) && (partNum == 5 || partNum == 6 || partNum == 7))
                    {
                        currentPart = parsed.Parts.FirstOrDefault(p => p.PartNumber == partNum);
                        if (currentPart == null)
                        {
                            currentPart = new ParsedPartDto
                            {
                                PartNumber = partNum,
                                Title = $"Part {partNum}"
                            };
                            parsed.Parts.Add(currentPart);
                        }
                    }
                    else
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            Field = "PART",
                            Reason = $"Số Part \"{tagValue}\" không hợp lệ (chỉ chấp nhận 5, 6 hoặc 7)."
                        });
                    }
                    break;

                case "GROUP":
                    if (currentPart == null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            Field = "GROUP",
                            Reason = $"Thẻ [{StudentPrefix}_GROUP] xuất hiện trước thẻ [{StudentPrefix}_PART]."
                        });
                        break;
                    }
                    if (currentGroup != null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart.PartNumber,
                            Field = "ENDGROUP",
                            Reason = $"Nhóm {currentGroup.GroupCode} thiếu thẻ đóng [{StudentPrefix}_ENDGROUP]."
                        });
                    }
                    var split = tagValue.Split('|', 2);
                    var grpCode = split[0].Trim();
                    var grpInst = split.Length > 1 ? split[1].Trim() : string.Empty;
                    currentGroup = new ParsedGroupDto
                    {
                        GroupCode = string.IsNullOrEmpty(grpCode) ? $"Group_{currentPart.Groups.Count + 1}" : grpCode,
                        Instruction = grpInst,
                        GroupOrder = currentPart.Groups.Count + 1
                    };
                    currentPart.Groups.Add(currentGroup);
                    break;

                case "ENDGROUP":
                    if (currentQuestion != null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            QuestionNumber = currentQuestion.QuestionNumber,
                            Field = "ENDQ",
                            Reason = $"Câu {currentQuestion.QuestionNumber} thiếu thẻ đóng [{StudentPrefix}_ENDQ] trước [{StudentPrefix}_ENDGROUP]."
                        });
                        AttachQuestion(currentPart, currentGroup, currentQuestion);
                        currentQuestion = null;
                    }
                    if (currentGroup == null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "ENDGROUP",
                            Reason = $"Thẻ [{StudentPrefix}_ENDGROUP] không có thẻ mở [{StudentPrefix}_GROUP] tương ứng."
                        });
                    }
                    currentGroup = null;
                    break;

                case "PASSAGE":
                    if (currentGroup == null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "PASSAGE",
                            Reason = $"Thẻ [{StudentPrefix}_PASSAGE] phải nằm trong [{StudentPrefix}_GROUP]."
                        });
                        break;
                    }
                    if (currentPassage != null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "ENDPASSAGE",
                            Reason = $"Thiếu thẻ đóng [{StudentPrefix}_ENDPASSAGE] trong nhóm {currentGroup.GroupCode}."
                        });
                        FlushPassage();
                    }
                    currentPassage = new ParsedPassageDto
                    {
                        PassageOrder = currentGroup.Passages.Count + 1,
                        PassageType = string.IsNullOrEmpty(tagValue) ? "Text" : tagValue
                    };
                    currentGroup.Passages.Add(currentPassage);
                    break;

                case "ENDPASSAGE":
                    if (currentPassage == null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "ENDPASSAGE",
                            Reason = $"Thẻ [{StudentPrefix}_ENDPASSAGE] không có thẻ mở tương ứng."
                        });
                    }
                    else
                    {
                        FlushPassage();
                        currentPassage = null;
                    }
                    break;

                case "A":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "A", errors)) currentQuestion.OptionA = tagValue;
                    break;
                case "B":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "B", errors)) currentQuestion.OptionB = tagValue;
                    break;
                case "C":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "C", errors)) currentQuestion.OptionC = tagValue;
                    break;
                case "D":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "D", errors)) currentQuestion.OptionD = tagValue;
                    break;
                case "ANS":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "ANS", errors)) currentQuestion.CorrectAnswer = tagValue.ToUpperInvariant();
                    break;
                case "HINT":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "HINT", errors)) currentQuestion.Hint = tagValue;
                    break;
                case "SHUFFLE_Q":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "SHUFFLE_Q", errors))
                    {
                        currentQuestion.ShuffleQ = int.TryParse(tagValue, out var sq) ? sq : -1;
                    }
                    break;
                case "SHUFFLE_A":
                    if (EnsureCurrentQuestion(currentQuestion, currentPart, "SHUFFLE_A", errors))
                    {
                        currentQuestion.ShuffleA = int.TryParse(tagValue, out var sa) ? sa : -1;
                    }
                    break;

                case "ENDQ":
                    if (currentQuestion == null)
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            Field = "ENDQ",
                            Reason = $"Thẻ [{StudentPrefix}_ENDQ] không có thẻ mở câu hỏi tương ứng."
                        });
                    }
                    else
                    {
                        AttachQuestion(currentPart, currentGroup, currentQuestion);
                        currentQuestion = null;
                    }
                    break;

                default:
                    var qMatch = QuestionTagRegex.Match(tagName);
                    if (qMatch.Success)
                    {
                        if (currentQuestion != null)
                        {
                            errors.Add(new ImportValidationErrorDto
                            {
                                PartNumber = currentPart?.PartNumber,
                                QuestionNumber = currentQuestion.QuestionNumber,
                                Field = "ENDQ",
                                Reason = $"Câu {currentQuestion.QuestionNumber} thiếu thẻ đóng [{StudentPrefix}_ENDQ]."
                            });
                            AttachQuestion(currentPart, currentGroup, currentQuestion);
                        }
                        tempQuestionIndex++;
                        currentQuestion = new ParsedQuestionDto
                        {
                            TempIndex = tempQuestionIndex,
                            PartNumber = currentPart?.PartNumber ?? 0,
                            QuestionNumber = int.Parse(qMatch.Groups[1].Value),
                            Content = tagValue
                        };
                    }
                    else
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = currentPart?.PartNumber,
                            QuestionNumber = currentQuestion?.QuestionNumber,
                            Field = tagName,
                            Reason = $"Thẻ không xác định: [{StudentPrefix}_{tagName}]."
                        });
                    }
                    break;
            }
        }

        // Handle unclosed blocks at EOF
        if (currentQuestion != null)
        {
            errors.Add(new ImportValidationErrorDto
            {
                PartNumber = currentPart?.PartNumber,
                QuestionNumber = currentQuestion.QuestionNumber,
                Field = "ENDQ",
                Reason = $"Câu {currentQuestion.QuestionNumber} thiếu thẻ đóng [{StudentPrefix}_ENDQ] ở cuối file."
            });
            AttachQuestion(currentPart, currentGroup, currentQuestion);
        }
        if (currentPassage != null)
        {
            FlushPassage();
            errors.Add(new ImportValidationErrorDto
            {
                PartNumber = currentPart?.PartNumber,
                Field = "ENDPASSAGE",
                Reason = $"Thiếu thẻ đóng [{StudentPrefix}_ENDPASSAGE] ở cuối file."
            });
        }
        if (currentGroup != null)
        {
            errors.Add(new ImportValidationErrorDto
            {
                PartNumber = currentPart?.PartNumber,
                Field = "ENDGROUP",
                Reason = $"Nhóm {currentGroup.GroupCode} thiếu thẻ đóng [{StudentPrefix}_ENDGROUP] ở cuối file."
            });
        }

        return (parsed, errors);
    }

    public static List<ImportValidationErrorDto> Validate(
        ParsedExamDto parsed,
        List<ImportValidationErrorDto> structuralErrors = null)
    {
        var errors = new List<ImportValidationErrorDto>();
        if (structuralErrors != null)
        {
            errors.AddRange(structuralErrors);
        }

        if (string.IsNullOrWhiteSpace(parsed.Title))
        {
            errors.Add(new ImportValidationErrorDto
            {
                Field = "EXAM",
                Reason = $"Thiếu tên đề thi [{StudentPrefix}_EXAM]."
            });
        }

        if (parsed.DurationMinutes <= 0)
        {
            errors.Add(new ImportValidationErrorDto
            {
                Field = "TIME",
                Reason = $"Thiếu hoặc sai thời gian làm bài [{StudentPrefix}_TIME]."
            });
        }

        // Check all 3 parts exist
        foreach (byte requiredPart in new byte[] { 5, 6, 7 })
        {
            if (parsed.Parts.All(p => p.PartNumber != requiredPart))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = requiredPart,
                    Field = "PART",
                    Reason = $"Thiếu phần thi Part {requiredPart} ([{StudentPrefix}_PART] {requiredPart})."
                });
            }
        }

        var allQuestions = new List<(ParsedQuestionDto Q, string PassagePlainContext)>();
        foreach (var part in parsed.Parts.OrderBy(p => p.PartNumber))
        {
            foreach (var q in part.StandaloneQuestions)
            {
                if (part.PartNumber != 5)
                {
                    errors.Add(new ImportValidationErrorDto
                    {
                        PartNumber = part.PartNumber,
                        QuestionNumber = q.QuestionNumber,
                        Field = "GROUP",
                        Reason = $"Câu {q.QuestionNumber} thuộc Part {part.PartNumber} phải nằm trong thẻ [{StudentPrefix}_GROUP] có bài đọc."
                    });
                }
                allQuestions.Add((q, string.Empty));
            }

            foreach (var grp in part.Groups)
            {
                if (!grp.Passages.Any())
                {
                    errors.Add(new ImportValidationErrorDto
                    {
                        PartNumber = part.PartNumber,
                        Field = "PASSAGE",
                        Reason = $"Nhóm {grp.GroupCode} không có bài đọc [{StudentPrefix}_PASSAGE]."
                    });
                }
                foreach (var p in grp.Passages)
                {
                    if (string.IsNullOrWhiteSpace(p.ContentPlainText) && !p.Images.Any())
                    {
                        errors.Add(new ImportValidationErrorDto
                        {
                            PartNumber = part.PartNumber,
                            Field = "PASSAGE",
                            Reason = $"Bài đọc số {p.PassageOrder} trong nhóm {grp.GroupCode} bị rỗng (không có chữ, bảng hay hình ảnh)."
                        });
                    }
                }
                var combinedPassage = string.Join("\n", grp.Passages.Select(p => p.ContentPlainText ?? string.Empty));
                foreach (var q in grp.Questions)
                {
                    allQuestions.Add((q, combinedPassage));
                }
            }
        }

        // Validate each question
        var seenNumbers = new Dictionary<int, int>();
        var seenContentHashes = new Dictionary<string, int>();

        foreach (var (q, passageContext) in allQuestions)
        {
            // Question number range by Part
            if (q.QuestionNumber < 101 || q.QuestionNumber > 200)
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "QuestionNumber",
                    Reason = $"Số thứ tự câu {q.QuestionNumber} nằm ngoài phạm vi 101–200."
                });
            }
            else if (q.PartNumber == 5 && (q.QuestionNumber < 101 || q.QuestionNumber > 130))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = 5,
                    QuestionNumber = q.QuestionNumber,
                    Field = "QuestionNumber",
                    Reason = $"Part 5 chỉ chứa câu 101–130, nhưng gặp câu {q.QuestionNumber}."
                });
            }
            else if (q.PartNumber == 6 && (q.QuestionNumber < 131 || q.QuestionNumber > 146))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = 6,
                    QuestionNumber = q.QuestionNumber,
                    Field = "QuestionNumber",
                    Reason = $"Part 6 chỉ chứa câu 131–146, nhưng gặp câu {q.QuestionNumber}."
                });
            }
            else if (q.PartNumber == 7 && (q.QuestionNumber < 147 || q.QuestionNumber > 200))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = 7,
                    QuestionNumber = q.QuestionNumber,
                    Field = "QuestionNumber",
                    Reason = $"Part 7 chỉ chứa câu 147–200, nhưng gặp câu {q.QuestionNumber}."
                });
            }

            // Duplicate question number
            if (seenNumbers.ContainsKey(q.QuestionNumber))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "QuestionNumber",
                    Reason = $"Trùng số thứ tự câu {q.QuestionNumber}."
                });
            }
            else
            {
                seenNumbers[q.QuestionNumber] = q.TempIndex;
            }

            // Stem required for Part 5 & Part 7
            if ((q.PartNumber == 5 || q.PartNumber == 7) && string.IsNullOrWhiteSpace(q.Content))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "Content",
                    Reason = $"Câu {q.QuestionNumber} (Part {q.PartNumber}) bị thiếu nội dung câu hỏi."
                });
            }

            // 4 options required
            var missingOpts = new List<string>();
            if (string.IsNullOrWhiteSpace(q.OptionA)) missingOpts.Add("A");
            if (string.IsNullOrWhiteSpace(q.OptionB)) missingOpts.Add("B");
            if (string.IsNullOrWhiteSpace(q.OptionC)) missingOpts.Add("C");
            if (string.IsNullOrWhiteSpace(q.OptionD)) missingOpts.Add("D");
            if (missingOpts.Any())
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "Options",
                    Reason = $"Câu {q.QuestionNumber} thiếu đáp án: {string.Join(", ", missingOpts)} (chỉ có {4 - missingOpts.Count}/4 đáp án)."
                });
            }

            // Correct answer
            if (q.CorrectAnswer != "A" && q.CorrectAnswer != "B" && q.CorrectAnswer != "C" && q.CorrectAnswer != "D")
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "ANS",
                    Reason = $"Câu {q.QuestionNumber} thiếu hoặc sai đáp án đúng ([{StudentPrefix}_ANS] = \"{q.CorrectAnswer ?? ""}\", chỉ chấp nhận A, B, C, D)."
                });
            }

            // Hint
            if (string.IsNullOrWhiteSpace(q.Hint))
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "HINT",
                    Reason = $"Câu {q.QuestionNumber} thiếu gợi ý câu trả lời ([{StudentPrefix}_HINT])."
                });
            }

            // Shuffle flags
            if (q.ShuffleQ != 0 && q.ShuffleQ != 1)
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "SHUFFLE_Q",
                    Reason = $"Câu {q.QuestionNumber} thiếu hoặc sai thẻ [{StudentPrefix}_SHUFFLE_Q] (phải là 0 hoặc 1)."
                });
            }
            else if ((q.PartNumber == 6 || q.PartNumber == 7) && q.ShuffleQ == 1)
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "SHUFFLE_Q",
                    Reason = $"Câu {q.QuestionNumber} thuộc Part {q.PartNumber} không được phép hoán vị vị trí câu hỏi (SHUFFLE_Q phải bằng 0)."
                });
            }

            if (q.ShuffleA != 0 && q.ShuffleA != 1)
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = q.PartNumber,
                    QuestionNumber = q.QuestionNumber,
                    Field = "SHUFFLE_A",
                    Reason = $"Câu {q.QuestionNumber} thiếu hoặc sai thẻ [{StudentPrefix}_SHUFFLE_A] (phải là 0 hoặc 1)."
                });
            }
            else if (q.PartNumber == 7 && IsPositionInsertionQuestion(q) && q.ShuffleA == 1)
            {
                errors.Add(new ImportValidationErrorDto
                {
                    PartNumber = 7,
                    QuestionNumber = q.QuestionNumber,
                    Field = "SHUFFLE_A",
                    Reason = $"Câu {q.QuestionNumber} là câu chèn vị trí [1], [2], [3], [4] nên không được hoán vị đáp án (SHUFFLE_A phải bằng 0)."
                });
            }

            // Duplicate content check (Part 6 includes passage context + 4 options to avoid false positives!)
            if (!missingOpts.Any())
            {
                var hash = ComputeQuestionContentHash(q.PartNumber, q.Content, passageContext, q.OptionA, q.OptionB, q.OptionC, q.OptionD);
                if (seenContentHashes.TryGetValue(hash, out var firstQNum))
                {
                    errors.Add(new ImportValidationErrorDto
                    {
                        PartNumber = q.PartNumber,
                        QuestionNumber = q.QuestionNumber,
                        Field = "Duplicate",
                        Reason = $"Nội dung câu hỏi {q.QuestionNumber} bị trùng lặp với câu {firstQNum}."
                    });
                }
                else
                {
                    seenContentHashes[hash] = q.QuestionNumber;
                }
            }
        }

        // Check exact 100 consecutive questions 101..200
        var missingNumbers = Enumerable.Range(101, 100).Where(n => !seenNumbers.ContainsKey(n)).ToList();
        if (missingNumbers.Any())
        {
            var previewMissing = missingNumbers.Count <= 12
                ? string.Join(", ", missingNumbers)
                : $"{string.Join(", ", missingNumbers.Take(10))} ... (tổng thiếu {missingNumbers.Count} câu)";
            errors.Add(new ImportValidationErrorDto
            {
                Field = "TotalQuestions",
                Reason = $"Đề thi chưa đủ 100 câu liên tục (101–200). Đang thiếu các câu: {previewMissing}."
            });
        }

        return errors;
    }

    public static bool IsPositionInsertionQuestion(ParsedQuestionDto q)
    {
        return !string.IsNullOrWhiteSpace(q.OptionA) && InsertionOptionRegex.IsMatch(q.OptionA.Trim())
            && !string.IsNullOrWhiteSpace(q.OptionB) && InsertionOptionRegex.IsMatch(q.OptionB.Trim())
            && !string.IsNullOrWhiteSpace(q.OptionC) && InsertionOptionRegex.IsMatch(q.OptionC.Trim())
            && !string.IsNullOrWhiteSpace(q.OptionD) && InsertionOptionRegex.IsMatch(q.OptionD.Trim());
    }

    public static string ComputeQuestionContentHash(
        byte partNumber,
        string content,
        string passagePlainText,
        string optA,
        string optB,
        string optC,
        string optD)
    {
        var normContent = NormalizeText(content);
        var sortedOpts = new[] { optA, optB, optC, optD }
            .Select(NormalizeText)
            .OrderBy(x => x, StringComparer.Ordinal);

        var payload = partNumber == 6
            ? $"P6|{NormalizeText(passagePlainText)}|{normContent}|{string.Join("|", sortedOpts)}"
            : $"P{partNumber}|{normContent}|{string.Join("|", sortedOpts)}";

        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }

    private static string NormalizeText(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        return Regex.Replace(s.Trim().ToLowerInvariant(), @"\s+", " ");
    }

    private static bool EnsureCurrentQuestion(
        ParsedQuestionDto q,
        ParsedPartDto part,
        string field,
        List<ImportValidationErrorDto> errors)
    {
        if (q != null) return true;
        errors.Add(new ImportValidationErrorDto
        {
            PartNumber = part?.PartNumber,
            Field = field,
            Reason = $"Thẻ [{StudentPrefix}_{field}] nằm ngoài khối câu hỏi [{StudentPrefix}_Q...]."
        });
        return false;
    }

    private static void AttachQuestion(ParsedPartDto part, ParsedGroupDto group, ParsedQuestionDto q)
    {
        if (group != null)
        {
            group.Questions.Add(q);
        }
        else if (part != null)
        {
            part.StandaloneQuestions.Add(q);
        }
    }

    private static string ExtractParagraphText(Paragraph para)
    {
        var sb = new StringBuilder();
        foreach (var child in para.Descendants<OpenXmlElement>())
        {
            if (child is WText t)
            {
                sb.Append(t.Text);
            }
            else if (child is WBreak)
            {
                sb.Append('\n');
            }
            else if (child is TabChar)
            {
                sb.Append('\t');
            }
        }
        return sb.ToString();
    }

    private static (string Html, string Plain) ConvertTable(Table table)
    {
        var html = new StringBuilder();
        var plain = new StringBuilder();
        html.AppendLine("<table class=\"toeic-table\">");
        var rows = table.Elements<TableRow>().ToList();
        for (int r = 0; r < rows.Count; r++)
        {
            html.Append("<tr>");
            var cellTexts = new List<string>();
            foreach (var cell in rows[r].Elements<TableCell>())
            {
                var cellText = string.Join("\n", cell.Elements<Paragraph>().Select(ExtractParagraphText).Where(x => !string.IsNullOrEmpty(x))).Trim();
                cellTexts.Add(cellText);
                var tag = r == 0 ? "th" : "td";
                var encoded = WebUtility.HtmlEncode(cellText).Replace("\n", "<br/>");
                html.Append($"<{tag}>{encoded}</{tag}>");
            }
            html.AppendLine("</tr>");
            plain.AppendLine(string.Join(" | ", cellTexts));
        }
        html.AppendLine("</table>");
        return (html.ToString(), plain.ToString());
    }

    private static string GetImageExtension(string contentType)
    {
        return contentType?.ToLowerInvariant() switch
        {
            "image/jpeg" or "image/jpg" => ".jpg",
            "image/gif" => ".gif",
            "image/webp" => ".webp",
            _ => ".png"
        };
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max) + "...";
}
