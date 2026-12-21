class StudentSession {
  final String accessToken;
  final int userId;
  final String studentCode;
  final String fullName;

  StudentSession({
    required this.accessToken,
    required this.userId,
    required this.studentCode,
    required this.fullName,
  });

  factory StudentSession.fromJson(Map<String, dynamic> json) {
    return StudentSession(
      accessToken: (json['accessToken'] ?? '') as String,
      userId: (json['userId'] ?? 0) as int,
      studentCode: (json['studentCode'] ?? '') as String,
      fullName: (json['fullName'] ?? '') as String,
    );
  }
}

class PublishedExamItem {
  final int id;
  final String title;
  final int durationMinutes;
  final int totalQuestions;
  final DateTime? publishedAtUtc;
  final int? activeAttemptId;
  final int? remainingSeconds;

  PublishedExamItem({
    required this.id,
    required this.title,
    required this.durationMinutes,
    required this.totalQuestions,
    this.publishedAtUtc,
    this.activeAttemptId,
    this.remainingSeconds,
  });

  factory PublishedExamItem.fromJson(Map<String, dynamic> json) {
    return PublishedExamItem(
      id: (json['id'] as num).toInt(),
      title: (json['title'] ?? '') as String,
      durationMinutes: (json['durationMinutes'] as num).toInt(),
      totalQuestions: (json['totalQuestions'] as num).toInt(),
      publishedAtUtc: json['publishedAtUtc'] != null
          ? DateTime.tryParse(json['publishedAtUtc'] as String)
          : null,
      activeAttemptId: json['activeAttemptId'] != null
          ? (json['activeAttemptId'] as num).toInt()
          : null,
      remainingSeconds: json['remainingSeconds'] != null
          ? (json['remainingSeconds'] as num).toInt()
          : null,
    );
  }
}

class StudentExamPaper {
  final int attemptId;
  final int examId;
  final String title;
  final int durationMinutes;
  final int totalQuestions;
  final DateTime startedAtUtc;
  final DateTime expiresAtUtc;
  final DateTime serverUtcNow;
  final int remainingSeconds;
  final bool isLocked;
  final List<StudentPart> parts;
  final Map<int, int> savedAnswers;

  StudentExamPaper({
    required this.attemptId,
    required this.examId,
    required this.title,
    required this.durationMinutes,
    required this.totalQuestions,
    required this.startedAtUtc,
    required this.expiresAtUtc,
    required this.serverUtcNow,
    required this.remainingSeconds,
    required this.isLocked,
    required this.parts,
    required this.savedAnswers,
  });

  factory StudentExamPaper.fromJson(Map<String, dynamic> json) {
    final rawSaved = (json['savedAnswers'] as Map<String, dynamic>?) ?? {};
    final saved = <int, int>{};
    rawSaved.forEach((k, v) {
      final qId = int.tryParse(k);
      if (qId != null && v != null) {
        saved[qId] = (v as num).toInt();
      }
    });

    return StudentExamPaper(
      attemptId: (json['attemptId'] as num).toInt(),
      examId: (json['examId'] as num).toInt(),
      title: (json['title'] ?? '') as String,
      durationMinutes: (json['durationMinutes'] as num).toInt(),
      totalQuestions: (json['totalQuestions'] as num).toInt(),
      startedAtUtc: DateTime.parse(json['startedAtUtc'] as String).toUtc(),
      expiresAtUtc: DateTime.parse(json['expiresAtUtc'] as String).toUtc(),
      serverUtcNow: DateTime.parse(json['serverUtcNow'] as String).toUtc(),
      remainingSeconds: (json['remainingSeconds'] as num).toInt(),
      isLocked: (json['isLocked'] ?? false) as bool,
      parts: ((json['parts'] as List?) ?? [])
          .map((e) => StudentPart.fromJson(e as Map<String, dynamic>))
          .toList(),
      savedAnswers: saved,
    );
  }

  /// Flattened ordered list of all 100 questions paired with their group (if Part 6/7)
  List<FlatExamQuestion> flattenQuestions() {
    final list = <FlatExamQuestion>[];
    for (final part in parts) {
      for (final q in part.standaloneQuestions) {
        list.add(FlatExamQuestion(partNumber: part.partNumber, question: q));
      }
      for (final grp in part.groups) {
        for (final q in grp.questions) {
          list.add(FlatExamQuestion(
            partNumber: part.partNumber,
            group: grp,
            question: q,
          ));
        }
      }
    }
    list.sort((a, b) => a.question.displayOrder.compareTo(b.question.displayOrder));
    return list;
  }
}

class FlatExamQuestion {
  final int partNumber;
  final StudentGroup? group;
  final StudentQuestion question;

  FlatExamQuestion({
    required this.partNumber,
    this.group,
    required this.question,
  });
}

class StudentPart {
  final int partNumber;
  final String title;
  final List<StudentQuestion> standaloneQuestions;
  final List<StudentGroup> groups;

  StudentPart({
    required this.partNumber,
    required this.title,
    required this.standaloneQuestions,
    required this.groups,
  });

  factory StudentPart.fromJson(Map<String, dynamic> json) {
    return StudentPart(
      partNumber: (json['partNumber'] as num).toInt(),
      title: (json['title'] ?? '') as String,
      standaloneQuestions: ((json['standaloneQuestions'] as List?) ?? [])
          .map((e) => StudentQuestion.fromJson(e as Map<String, dynamic>))
          .toList(),
      groups: ((json['groups'] as List?) ?? [])
          .map((e) => StudentGroup.fromJson(e as Map<String, dynamic>))
          .toList(),
    );
  }
}

class StudentGroup {
  final int id;
  final String groupCode;
  final String instruction;
  final int groupOrder;
  final List<StudentPassage> passages;
  final List<StudentQuestion> questions;

  StudentGroup({
    required this.id,
    required this.groupCode,
    required this.instruction,
    required this.groupOrder,
    required this.passages,
    required this.questions,
  });

  factory StudentGroup.fromJson(Map<String, dynamic> json) {
    return StudentGroup(
      id: (json['id'] as num).toInt(),
      groupCode: (json['groupCode'] ?? '') as String,
      instruction: (json['instruction'] ?? '') as String,
      groupOrder: (json['groupOrder'] as num).toInt(),
      passages: ((json['passages'] as List?) ?? [])
          .map((e) => StudentPassage.fromJson(e as Map<String, dynamic>))
          .toList(),
      questions: ((json['questions'] as List?) ?? [])
          .map((e) => StudentQuestion.fromJson(e as Map<String, dynamic>))
          .toList(),
    );
  }
}

class StudentPassage {
  final int id;
  final int passageOrder;
  final String passageType;
  final String contentHtml;
  final List<String> imageUrls;

  StudentPassage({
    required this.id,
    required this.passageOrder,
    required this.passageType,
    required this.contentHtml,
    required this.imageUrls,
  });

  factory StudentPassage.fromJson(Map<String, dynamic> json) {
    return StudentPassage(
      id: (json['id'] as num).toInt(),
      passageOrder: (json['passageOrder'] as num).toInt(),
      passageType: (json['passageType'] ?? 'Text') as String,
      contentHtml: (json['contentHtml'] ?? '') as String,
      imageUrls: ((json['imageUrls'] as List?) ?? []).map((e) => e.toString()).toList(),
    );
  }
}

class StudentQuestion {
  final int publishedExamQuestionId;
  final int partNumber;
  final int displayQuestionNumber;
  final int displayOrder;
  final String content;
  final List<StudentOption> options;

  StudentQuestion({
    required this.publishedExamQuestionId,
    required this.partNumber,
    required this.displayQuestionNumber,
    required this.displayOrder,
    required this.content,
    required this.options,
  });

  factory StudentQuestion.fromJson(Map<String, dynamic> json) {
    return StudentQuestion(
      publishedExamQuestionId: (json['publishedExamQuestionId'] as num).toInt(),
      partNumber: (json['partNumber'] as num).toInt(),
      displayQuestionNumber: (json['displayQuestionNumber'] as num).toInt(),
      displayOrder: (json['displayOrder'] as num).toInt(),
      content: (json['content'] ?? '') as String,
      options: ((json['options'] as List?) ?? [])
          .map((e) => StudentOption.fromJson(e as Map<String, dynamic>))
          .toList(),
    );
  }
}

class StudentOption {
  final int publishedQuestionOptionId;
  final String displayLabel;
  final String content;

  StudentOption({
    required this.publishedQuestionOptionId,
    required this.displayLabel,
    required this.content,
  });

  factory StudentOption.fromJson(Map<String, dynamic> json) {
    return StudentOption(
      publishedQuestionOptionId: (json['publishedQuestionOptionId'] as num).toInt(),
      displayLabel: (json['displayLabel'] ?? '') as String,
      content: (json['content'] ?? '') as String,
    );
  }
}

class AttemptResult {
  final int attemptId;
  final int examId;
  final String examTitle;
  final DateTime startedAtUtc;
  final DateTime submittedAtUtc;
  final int durationUsedSeconds;
  final int status; // 1 = Submitted, 2 = AutoSubmitted
  final int totalQuestions;
  final int correctCount;
  final int wrongCount;
  final int skippedCount;
  final double score;
  final List<PartResultBreakdown> partBreakdowns;

  AttemptResult({
    required this.attemptId,
    required this.examId,
    required this.examTitle,
    required this.startedAtUtc,
    required this.submittedAtUtc,
    required this.durationUsedSeconds,
    required this.status,
    required this.totalQuestions,
    required this.correctCount,
    required this.wrongCount,
    required this.skippedCount,
    required this.score,
    required this.partBreakdowns,
  });

  factory AttemptResult.fromJson(Map<String, dynamic> json) {
    return AttemptResult(
      attemptId: (json['attemptId'] as num).toInt(),
      examId: (json['examId'] as num).toInt(),
      examTitle: (json['examTitle'] ?? '') as String,
      startedAtUtc: DateTime.parse(json['startedAtUtc'] as String).toUtc(),
      submittedAtUtc: DateTime.parse(json['submittedAtUtc'] as String).toUtc(),
      durationUsedSeconds: (json['durationUsedSeconds'] as num).toInt(),
      status: (json['status'] as num).toInt(),
      totalQuestions: (json['totalQuestions'] as num).toInt(),
      correctCount: (json['correctCount'] as num).toInt(),
      wrongCount: (json['wrongCount'] as num).toInt(),
      skippedCount: (json['skippedCount'] as num).toInt(),
      score: (json['score'] as num).toDouble(),
      partBreakdowns: ((json['partBreakdowns'] as List?) ?? [])
          .map((e) => PartResultBreakdown.fromJson(e as Map<String, dynamic>))
          .toList(),
    );
  }
}

class PartResultBreakdown {
  final int partNumber;
  final String title;
  final int totalQuestions;
  final int correctCount;
  final int wrongCount;
  final int skippedCount;

  PartResultBreakdown({
    required this.partNumber,
    required this.title,
    required this.totalQuestions,
    required this.correctCount,
    required this.wrongCount,
    required this.skippedCount,
  });

  factory PartResultBreakdown.fromJson(Map<String, dynamic> json) {
    return PartResultBreakdown(
      partNumber: (json['partNumber'] as num).toInt(),
      title: (json['title'] ?? '') as String,
      totalQuestions: (json['totalQuestions'] as num).toInt(),
      correctCount: (json['correctCount'] as num).toInt(),
      wrongCount: (json['wrongCount'] as num).toInt(),
      skippedCount: (json['skippedCount'] as num).toInt(),
    );
  }
}
