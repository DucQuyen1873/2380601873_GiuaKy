import 'package:material_ui/material_ui.dart';
import '../models/exam_models.dart';
import '../theme/app_theme.dart';

/// Screen 05a Figma: Question Navigator Grid grouped by Part 5 / 6 / 7
class QuestionGridSheet extends StatelessWidget {
  final List<FlatExamQuestion> questions;
  final Map<int, int> selectedAnswers;
  final int currentIndex;
  final int remainingSeconds;
  final void Function(int index) onSelectQuestion;

  const QuestionGridSheet({
    super.key,
    required this.questions,
    required this.selectedAnswers,
    required this.currentIndex,
    required this.remainingSeconds,
    required this.onSelectQuestion,
  });

  @override
  Widget build(BuildContext context) {
    final answeredCount = selectedAnswers.length;
    final unansweredCount = questions.length - answeredCount;
    final isUrgent = remainingSeconds <= 300;

    return DraggableScrollableSheet(
      initialChildSize: 0.78,
      minChildSize: 0.5,
      maxChildSize: 0.92,
      expand: false,
      builder: (ctx, scrollCtrl) {
        return Container(
          decoration: const BoxDecoration(
            color: AppColors.canvas,
            borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
          ),
          child: Column(
            children: [
              // Drag handle
              Container(
                width: 40,
                height: 4,
                margin: const EdgeInsets.symmetric(vertical: 10),
                decoration: BoxDecoration(
                  color: AppColors.border,
                  borderRadius: BorderRadius.circular(99),
                ),
              ),
              if (isUrgent)
                Container(
                  width: double.infinity,
                  margin: const EdgeInsets.fromLTRB(16, 0, 16, 10),
                  padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                  decoration: BoxDecoration(
                    color: AppColors.dangerSoft,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(color: AppColors.danger),
                  ),
                  child: const Text(
                    '⚠ Cảnh báo: Chỉ còn dưới 5 phút! Bài làm sẽ tự động nộp khi hết giờ.',
                    style: TextStyle(
                      color: AppColors.danger,
                      fontSize: 12,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: 16),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Text(
                      'Bảng điều hướng ($answeredCount/${questions.length} đã làm)',
                      style: const TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w700,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    IconButton(
                      icon: const Icon(Icons.close),
                      onPressed: () => Navigator.of(context).pop(),
                    ),
                  ],
                ),
              ),
              // Legend
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 0, 16, 12),
                child: Row(
                  children: [
                    _legendDot(AppColors.brandPrimary, 'Đã làm ($answeredCount)'),
                    const SizedBox(width: 14),
                    _legendDot(AppColors.card, 'Chưa làm ($unansweredCount)', hasBorder: true),
                    const SizedBox(width: 14),
                    _legendDot(AppColors.warningSoft, 'Đang xem', borderColor: AppColors.warning),
                  ],
                ),
              ),
              const Divider(height: 1),
              Expanded(
                child: ListView(
                  controller: scrollCtrl,
                  padding: const EdgeInsets.all(16),
                  children: [
                    for (final partNum in [5, 6, 7]) ...[
                      _buildPartSection(context, partNum),
                      const SizedBox(height: 18),
                    ],
                  ],
                ),
              ),
            ],
          ),
        );
      },
    );
  }

  Widget _legendDot(Color bg, String label, {bool hasBorder = false, Color? borderColor}) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Container(
          width: 14,
          height: 14,
          decoration: BoxDecoration(
            color: bg,
            borderRadius: BorderRadius.circular(4),
            border: (hasBorder || borderColor != null)
                ? Border.all(color: borderColor ?? AppColors.border, width: 1.5)
                : null,
          ),
        ),
        const SizedBox(width: 6),
        Text(
          label,
          style: const TextStyle(
            fontSize: 11.5,
            fontWeight: FontWeight.w600,
            color: AppColors.textSecondary,
          ),
        ),
      ],
    );
  }

  Widget _buildPartSection(BuildContext context, int partNum) {
    final indices = <int>[];
    for (int i = 0; i < questions.length; i++) {
      if (questions[i].partNumber == partNum) indices.add(i);
    }
    if (indices.isEmpty) return const SizedBox.shrink();

    final firstNum = questions[indices.first].question.displayQuestionNumber;
    final lastNum = questions[indices.last].question.displayQuestionNumber;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          'Part $partNum ($firstNum–$lastNum)',
          style: const TextStyle(
            fontSize: 13,
            fontWeight: FontWeight.w700,
            color: AppColors.brandNavy,
          ),
        ),
        const SizedBox(height: 10),
        Wrap(
          spacing: 8,
          runSpacing: 8,
          children: indices.map((idx) {
            final q = questions[idx].question;
            final isCurrent = idx == currentIndex;
            final isAnswered = selectedAnswers.containsKey(q.publishedExamQuestionId);

            Color bg = AppColors.card;
            Color fg = AppColors.textMuted;
            Color border = AppColors.border;
            double bw = 1;

            if (isCurrent) {
              bg = AppColors.warningSoft;
              fg = AppColors.warning;
              border = AppColors.warning;
              bw = 2;
            } else if (isAnswered) {
              bg = AppColors.brandPrimary;
              fg = Colors.white;
              border = AppColors.brandPrimary;
            }

            return InkWell(
              onTap: () {
                Navigator.of(context).pop();
                onSelectQuestion(idx);
              },
              borderRadius: BorderRadius.circular(8),
              child: Container(
                width: 46,
                height: 36,
                alignment: Alignment.center,
                decoration: BoxDecoration(
                  color: bg,
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(color: border, width: bw),
                ),
                child: Text(
                  '${q.displayQuestionNumber}',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: isCurrent || isAnswered ? FontWeight.w700 : FontWeight.w500,
                    color: fg,
                  ),
                ),
              ),
            );
          }).toList(),
        ),
      ],
    );
  }
}
