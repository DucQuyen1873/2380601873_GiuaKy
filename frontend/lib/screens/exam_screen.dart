import 'dart:async';
import 'package:material_ui/material_ui.dart';
import '../models/exam_models.dart';
import '../services/api_service.dart';
import '../services/local_storage_service.dart';
import '../theme/app_theme.dart';
import '../widgets/passage_viewer.dart';
import '../widgets/question_grid_sheet.dart';
import 'result_screen.dart';

/// Screens 03, 04, 05a, 05b Figma:
/// - Real-time server-synced countdown timer (does NOT reset when closing/reopening app)
/// - 5-minute warning banner + automatic submit & lock when 00:00
/// - Part 5 standalone view & Part 6/7 split scrollable passage + zoomable images/tables
/// - Select, change, tap-again to unselect; local caching + offline retry on submit
class ExamScreen extends StatefulWidget {
  final StudentExamPaper paper;
  final ApiService api;
  final LocalStorageService storage;
  final String apiBaseUrl;

  const ExamScreen({
    super.key,
    required this.paper,
    required this.api,
    required this.storage,
    required this.apiBaseUrl,
  });

  @override
  State<ExamScreen> createState() => _ExamScreenState();
}

class _ExamScreenState extends State<ExamScreen> {
  late final List<FlatExamQuestion> _flatQuestions;
  late final Duration _serverClockOffset;
  final Map<int, int> _selectedAnswers = {};

  int _currentIndex = 0;
  int _selectedPassageTab = 0;
  int _remainingSeconds = 0;
  bool _isLocked = false;
  bool _isSubmitting = false;
  bool _warnedFiveMinutes = false;
  String? _offlineSubmitError;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _flatQuestions = widget.paper.flattenQuestions();
    // Server time offset = serverUtcNow - localUtcNow (prevents local clock tampering)
    _serverClockOffset = widget.paper.serverUtcNow.difference(DateTime.now().toUtc());
    _isLocked = widget.paper.isLocked;
    _remainingSeconds = widget.paper.remainingSeconds;
    _selectedAnswers.addAll(widget.paper.savedAnswers);

    _mergeLocalDraftAndSync();
    _startCountdownTimer();
  }

  Future<void> _mergeLocalDraftAndSync() async {
    final local = await widget.storage.loadLocalAnswers(widget.paper.attemptId);
    if (local.isNotEmpty) {
      bool changed = false;
      local.forEach((qId, optId) {
        if (!_selectedAnswers.containsKey(qId)) {
          _selectedAnswers[qId] = optId;
          changed = true;
        }
      });
      if (changed && mounted) {
        setState(() {});
      }
    }
    await widget.storage.saveLocalAnswers(widget.paper.attemptId, _selectedAnswers);
  }

  void _startCountdownTimer() {
    _timer?.cancel();
    _timer = Timer.periodic(const Duration(seconds: 1), (_) {
      final estServerNow = DateTime.now().toUtc().add(_serverClockOffset);
      final left = widget.paper.expiresAtUtc.difference(estServerNow).inSeconds;

      if (left <= 0) {
        _timer?.cancel();
        if (mounted) {
          setState(() {
            _remainingSeconds = 0;
            _isLocked = true;
          });
        }
        if (!_isSubmitting) {
          _performSubmit(isAutoSubmit: true);
        }
      } else {
        if (left <= 300 && !_warnedFiveMinutes) {
          _warnedFiveMinutes = true;
          if (mounted) {
            ScaffoldMessenger.of(context).showSnackBar(
              const SnackBar(
                content: Text('⚠ Cảnh báo: Chỉ còn dưới 5 phút làm bài!'),
                backgroundColor: AppColors.danger,
                duration: Duration(seconds: 4),
              ),
            );
          }
        }
        if (mounted) {
          setState(() => _remainingSeconds = left);
        }
      }
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  String _formatClock(int sec) {
    final m = sec ~/ 60;
    final s = sec % 60;
    return '${m.toString().padLeft(2, '0')}:${s.toString().padLeft(2, '0')}';
  }

  void _goToQuestion(int newIndex) {
    if (newIndex < 0 || newIndex >= _flatQuestions.length) return;
    final prevGroupId = _flatQuestions[_currentIndex].group?.id;
    final nextGroupId = _flatQuestions[newIndex].group?.id;
    setState(() {
      _currentIndex = newIndex;
      if (prevGroupId != nextGroupId) {
        _selectedPassageTab = 0;
      }
    });
  }

  void _jumpToPart(int partNumber) {
    final idx = _flatQuestions.indexWhere((q) => q.partNumber == partNumber);
    if (idx >= 0) _goToQuestion(idx);
  }

  Future<void> _toggleOption(StudentQuestion q, int optionId) async {
    if (_isLocked || _isSubmitting) return;

    final qId = q.publishedExamQuestionId;
    final currentSelected = _selectedAnswers[qId];
    final int? nextSelection = (currentSelected == optionId) ? null : optionId;

    setState(() {
      if (nextSelection == null) {
        _selectedAnswers.remove(qId);
      } else {
        _selectedAnswers[qId] = nextSelection;
      }
    });

    // Save locally immediately so student NEVER loses progress
    await widget.storage.saveLocalAnswers(widget.paper.attemptId, _selectedAnswers);

    // Sync to server in background
    try {
      final resp = await widget.api.saveAnswers(widget.paper.attemptId, [
        {
          'publishedExamQuestionId': qId,
          'selectedPublishedOptionId': nextSelection,
        },
      ]);
      if (resp['locked'] == true || resp['autoSubmitted'] == true) {
        if (mounted) {
          setState(() {
            _isLocked = true;
            _remainingSeconds = 0;
          });
        }
        _performSubmit(isAutoSubmit: true);
      }
    } on ApiException {
      // Offline: safely cached locally, will be sent in full on submit
    }
  }

  Future<void> _confirmManualSubmit() async {
    if (_isSubmitting) return;
    final answered = _selectedAnswers.length;
    final unanswered = _flatQuestions.length - answered;

    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
        title: Text(
          unanswered > 0 ? '⚠ Xác nhận nộp bài sớm?' : 'Xác nhận nộp bài',
          style: TextStyle(
            fontSize: 18,
            fontWeight: FontWeight.w700,
            color: unanswered > 0 ? AppColors.warning : AppColors.brandNavy,
          ),
        ),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              unanswered > 0
                  ? 'Bạn đã hoàn thành $answered/${_flatQuestions.length} câu hỏi. Hiện vẫn còn $unanswered câu chưa trả lời.'
                  : 'Bạn đã trả lời đầy đủ $answered/${_flatQuestions.length} câu hỏi. Bạn muốn nộp bài ngay bây giờ?',
              style: const TextStyle(fontSize: 13.5, height: 1.45),
            ),
            const SizedBox(height: 12),
            Container(
              width: double.infinity,
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: unanswered > 0 ? AppColors.warningSoft : AppColors.brandSoft,
                borderRadius: BorderRadius.circular(10),
              ),
              child: Text(
                '• Đã trả lời: $answered câu\n• Chưa trả lời (bỏ qua): $unanswered câu\n• Thời gian còn lại: ${_formatClock(_remainingSeconds)}',
                style: TextStyle(
                  fontSize: 12.5,
                  fontWeight: FontWeight.w600,
                  color: unanswered > 0 ? AppColors.warning : AppColors.brandNavy,
                  height: 1.5,
                ),
              ),
            ),
          ],
        ),
        actions: [
          OutlinedButton(
            onPressed: () => Navigator.of(ctx).pop(false),
            child: const Text('Làm tiếp'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.of(ctx).pop(true),
            child: const Text('Xác nhận nộp'),
          ),
        ],
      ),
    );

    if (confirmed == true) {
      await _performSubmit(isAutoSubmit: false);
    }
  }

  Future<void> _performSubmit({required bool isAutoSubmit}) async {
    if (_isSubmitting) return;
    setState(() {
      _isSubmitting = true;
      _offlineSubmitError = null;
      if (isAutoSubmit) _isLocked = true;
    });

    try {
      final allQIds = _flatQuestions.map((f) => f.question.publishedExamQuestionId).toList();
      final result = await widget.api.submitAttempt(
        widget.paper.attemptId,
        isAutoSubmit: isAutoSubmit,
        allSelectedAnswers: _selectedAnswers,
        allQuestionIds: allQIds,
      );
      _timer?.cancel();
      if (!mounted) return;
      Navigator.of(context).pushReplacement(
        MaterialPageRoute(builder: (_) => ResultScreen(result: result)),
      );
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _isSubmitting = false;
        _offlineSubmitError = e.message;
      });
    }
  }

  void _openQuestionGrid() {
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => QuestionGridSheet(
        questions: _flatQuestions,
        selectedAnswers: _selectedAnswers,
        currentIndex: _currentIndex,
        remainingSeconds: _remainingSeconds,
        onSelectQuestion: _goToQuestion,
      ),
    );
  }

  Future<bool> _confirmExit() async {
    final leave = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Tạm thoát màn hình thi?'),
        content: const Text(
          'Các đáp án bạn chọn đã được lưu tạm. Lưu ý đồng hồ làm bài trên máy chủ vẫn tiếp tục đếm ngược và không đặt lại khi bạn quay vào.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(ctx).pop(false),
            child: const Text('Ở lại làm tiếp'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.of(ctx).pop(true),
            child: const Text('Thoát ra ngoài'),
          ),
        ],
      ),
    );
    return leave == true;
  }

  @override
  Widget build(BuildContext context) {
    final current = _flatQuestions[_currentIndex];
    final q = current.question;
    final isUrgent = _remainingSeconds <= 300;
    final answeredCount = _selectedAnswers.length;

    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final nav = Navigator.of(context);
        if (await _confirmExit()) {
          nav.pop();
        }
      },
      child: Scaffold(
        backgroundColor: AppColors.canvas,
        body: Column(
          children: [
            // Sticky Top Exam Bar (turns crimson when <= 5 minutes)
            Container(
              padding: EdgeInsets.fromLTRB(
                10,
                MediaQuery.of(context).padding.top + 8,
                12,
                10,
              ),
              color: isUrgent ? AppColors.danger : AppColors.brandNavy,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  TextButton.icon(
                    onPressed: () async {
                      final nav = Navigator.of(context);
                      if (await _confirmExit()) nav.pop();
                    },
                    icon: const Icon(Icons.arrow_back, color: Colors.white, size: 18),
                    label: const Text(
                      'Thoát',
                      style: TextStyle(color: Colors.white, fontSize: 13),
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                    decoration: BoxDecoration(
                      color: Colors.white.withValues(alpha: 0.18),
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: Row(
                      children: [
                        const Icon(Icons.timer_outlined, color: Colors.white, size: 16),
                        const SizedBox(width: 6),
                        Text(
                          _formatClock(_remainingSeconds),
                          style: const TextStyle(
                            color: Colors.white,
                            fontSize: 15,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ],
                    ),
                  ),
                  ElevatedButton(
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppColors.success,
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                      minimumSize: Size.zero,
                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                    ),
                    onPressed: _isSubmitting ? null : _confirmManualSubmit,
                    child: _isSubmitting
                        ? const SizedBox(
                            width: 14,
                            height: 14,
                            child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white),
                          )
                        : const Text('Nộp bài', style: TextStyle(fontSize: 12.5)),
                  ),
                ],
              ),
            ),

            // 5-Minute Warning Banner (Screen 05a Figma)
            if (isUrgent)
              Container(
                width: double.infinity,
                padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                color: AppColors.dangerSoft,
                child: Text(
                  _isLocked
                      ? '⏱ Đã hết thời gian làm bài! Quyền chọn đáp án đã bị khóa và hệ thống đang nộp bài.'
                      : '⚠ Cảnh báo: Chỉ còn dưới 5 phút! Khi hết 00:00 hệ thống sẽ tự động thu bài và khóa chọn đáp án.',
                  style: const TextStyle(
                    color: AppColors.danger,
                    fontSize: 11.5,
                    fontWeight: FontWeight.w600,
                  ),
                ),
              ),

            // Offline Submit Retry Card (Screen 05b Figma)
            if (_offlineSubmitError != null)
              Container(
                width: double.infinity,
                margin: const EdgeInsets.fromLTRB(12, 10, 12, 0),
                padding: const EdgeInsets.all(14),
                decoration: BoxDecoration(
                  color: AppColors.dangerSoft,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: AppColors.danger),
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      '📡 Mất kết nối mạng khi nộp bài!',
                      style: TextStyle(
                        color: AppColors.danger,
                        fontWeight: FontWeight.w700,
                        fontSize: 13,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      _offlineSubmitError!,
                      style: const TextStyle(fontSize: 12, color: AppColors.textPrimary),
                    ),
                    const SizedBox(height: 10),
                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        onPressed: _isSubmitting
                            ? null
                            : () => _performSubmit(isAutoSubmit: _isLocked),
                        icon: const Icon(Icons.refresh, size: 16),
                        label: const Text('Gửi lại bài làm ngay'),
                      ),
                    ),
                  ],
                ),
              ),

            // Part Switcher Pills + Progress
            Container(
              width: double.infinity,
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
              decoration: const BoxDecoration(
                color: AppColors.card,
                border: Border(bottom: BorderSide(color: AppColors.border)),
              ),
              child: Row(
                children: [
                  for (final pNum in [5, 6, 7]) ...[
                    _partPill(pNum, current.partNumber == pNum),
                    const SizedBox(width: 6),
                  ],
                  const Spacer(),
                  Text(
                    '$answeredCount/${_flatQuestions.length}',
                    style: const TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: AppColors.success,
                    ),
                  ),
                ],
              ),
            ),

            // Main Exam Content (Part 5 standalone vs Part 6/7 split Passage + Question)
            Expanded(
              child: current.group == null
                  ? _buildPart5View(q)
                  : _buildGroupPassageAndQuestionView(current.group!, q),
            ),

            // Bottom Navigation Bar
            Container(
              padding: EdgeInsets.fromLTRB(
                14,
                10,
                14,
                MediaQuery.of(context).padding.bottom + 10,
              ),
              decoration: const BoxDecoration(
                color: AppColors.card,
                border: Border(top: BorderSide(color: AppColors.border)),
              ),
              child: Row(
                children: [
                  Expanded(
                    child: OutlinedButton(
                      onPressed: _currentIndex > 0 ? () => _goToQuestion(_currentIndex - 1) : null,
                      child: const Text('← Trước'),
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: OutlinedButton.icon(
                      onPressed: _openQuestionGrid,
                      icon: const Icon(Icons.grid_view, size: 16),
                      label: Text('${q.displayQuestionNumber}/${_flatQuestions.last.question.displayQuestionNumber}'),
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: ElevatedButton(
                      onPressed: _currentIndex < _flatQuestions.length - 1
                          ? () => _goToQuestion(_currentIndex + 1)
                          : _confirmManualSubmit,
                      child: Text(
                        _currentIndex < _flatQuestions.length - 1 ? 'Tiếp →' : 'Nộp bài',
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _partPill(int partNum, bool active) {
    return InkWell(
      onTap: () => _jumpToPart(partNum),
      borderRadius: BorderRadius.circular(999),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
        decoration: BoxDecoration(
          color: active ? AppColors.brandPrimary : AppColors.canvas,
          borderRadius: BorderRadius.circular(999),
        ),
        child: Text(
          'Part $partNum',
          style: TextStyle(
            fontSize: 12,
            fontWeight: active ? FontWeight.w700 : FontWeight.w500,
            color: active ? Colors.white : AppColors.textSecondary,
          ),
        ),
      ),
    );
  }

  /// Screen 03 Figma: Part 5 standalone question
  Widget _buildPart5View(StudentQuestion q) {
    return SingleChildScrollView(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Container(
            width: double.infinity,
            padding: const EdgeInsets.all(18),
            decoration: BoxDecoration(
              color: AppColors.card,
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: AppColors.border),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  'Câu ${q.displayQuestionNumber} • Part 5',
                  style: const TextStyle(
                    fontSize: 12.5,
                    fontWeight: FontWeight.w700,
                    color: AppColors.brandPrimary,
                  ),
                ),
                const SizedBox(height: 10),
                Text(
                  q.content,
                  style: const TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w500,
                    height: 1.5,
                    color: AppColors.textPrimary,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),
          ..._buildOptions(q),
          const SizedBox(height: 8),
          const Text(
            'Mẹo: Chạm lại vào đáp án đang chọn để hủy lựa chọn.',
            style: TextStyle(fontSize: 11.5, color: AppColors.textMuted),
          ),
        ],
      ),
    );
  }

  /// Screen 04 Figma: Part 6 & Part 7 split scrollable Passage (with tabs + zoom) & Question
  Widget _buildGroupPassageAndQuestionView(StudentGroup group, StudentQuestion q) {
    final passages = group.passages;
    final safeTab = _selectedPassageTab < passages.length ? _selectedPassageTab : 0;

    return Column(
      children: [
        // Top half (48%): Independent scrollable passage panel
        Expanded(
          flex: 5,
          child: Container(
            margin: const EdgeInsets.fromLTRB(12, 10, 12, 6),
            decoration: BoxDecoration(
              color: AppColors.card,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(color: AppColors.border),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                // Group instruction + Passage switcher tabs (for Double/Triple passages)
                Container(
                  width: double.infinity,
                  padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                  decoration: const BoxDecoration(
                    color: AppColors.brandSoft,
                    borderRadius: BorderRadius.vertical(top: Radius.circular(11)),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Nhóm ${group.groupCode} • ${group.instruction}',
                        style: const TextStyle(
                          fontSize: 11.5,
                          fontWeight: FontWeight.w700,
                          color: AppColors.brandNavy,
                        ),
                      ),
                      if (passages.length > 1) ...[
                        const SizedBox(height: 6),
                        SingleChildScrollView(
                          scrollDirection: Axis.horizontal,
                          child: Row(
                            children: List.generate(passages.length, (i) {
                              final act = i == safeTab;
                              return Padding(
                                padding: const EdgeInsets.only(right: 6),
                                child: InkWell(
                                  onTap: () => setState(() => _selectedPassageTab = i),
                                  borderRadius: BorderRadius.circular(6),
                                  child: Container(
                                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                                    decoration: BoxDecoration(
                                      color: act ? AppColors.brandPrimary : Colors.white,
                                      borderRadius: BorderRadius.circular(6),
                                      border: Border.all(
                                        color: act ? AppColors.brandPrimary : AppColors.border,
                                      ),
                                    ),
                                    child: Text(
                                      'Đoạn ${i + 1}: ${passages[i].passageType}',
                                      style: TextStyle(
                                        fontSize: 11,
                                        fontWeight: FontWeight.w600,
                                        color: act ? Colors.white : AppColors.brandNavy,
                                      ),
                                    ),
                                  ),
                                ),
                              );
                            }),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
                Expanded(
                  child: SingleChildScrollView(
                    padding: const EdgeInsets.all(12),
                    child: passages.isEmpty
                        ? const Text('Không có bài đọc.')
                        : PassageViewer(
                            passage: passages[safeTab],
                            apiBaseUrl: widget.apiBaseUrl,
                          ),
                  ),
                ),
              ],
            ),
          ),
        ),

        // Bottom half (52%): Scrollable question & 4 options
        Expanded(
          flex: 5,
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(12, 4, 12, 12),
            child: Container(
              width: double.infinity,
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: AppColors.card,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: AppColors.border),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    q.content.trim().isEmpty
                        ? 'Câu ${q.displayQuestionNumber} • Chọn đáp án điền vào chỗ trống (${q.displayQuestionNumber}.)'
                        : 'Câu ${q.displayQuestionNumber} • ${q.content}',
                    style: const TextStyle(
                      fontSize: 13.5,
                      fontWeight: FontWeight.w700,
                      height: 1.4,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  const SizedBox(height: 10),
                  ..._buildOptions(q, compact: true),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  List<Widget> _buildOptions(StudentQuestion q, {bool compact = false}) {
    final selectedId = _selectedAnswers[q.publishedExamQuestionId];
    return q.options.map((opt) {
      final isSelected = selectedId == opt.publishedQuestionOptionId;
      return Padding(
        padding: EdgeInsets.only(bottom: compact ? 8 : 10),
        child: InkWell(
          onTap: _isLocked ? null : () => _toggleOption(q, opt.publishedQuestionOptionId),
          borderRadius: BorderRadius.circular(12),
          child: Container(
            width: double.infinity,
            padding: EdgeInsets.symmetric(
              horizontal: compact ? 12 : 14,
              vertical: compact ? 10 : 13,
            ),
            decoration: BoxDecoration(
              color: isSelected ? AppColors.brandSoft : AppColors.card,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(
                color: isSelected ? AppColors.brandPrimary : AppColors.border,
                width: isSelected ? 2 : 1,
              ),
            ),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: 26,
                  height: 26,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(
                    color: isSelected ? AppColors.brandPrimary : AppColors.canvas,
                    shape: BoxShape.circle,
                  ),
                  child: Text(
                    opt.displayLabel,
                    style: TextStyle(
                      fontSize: 12.5,
                      fontWeight: FontWeight.w700,
                      color: isSelected ? Colors.white : AppColors.textSecondary,
                    ),
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.only(top: 3),
                    child: Text(
                      opt.content,
                      style: TextStyle(
                        fontSize: compact ? 13 : 14,
                        fontWeight: isSelected ? FontWeight.w600 : FontWeight.w400,
                        color: isSelected ? AppColors.brandNavy : AppColors.textPrimary,
                        height: 1.35,
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      );
    }).toList();
  }
}
