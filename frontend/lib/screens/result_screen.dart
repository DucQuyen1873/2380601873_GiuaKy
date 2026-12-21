import 'package:material_ui/material_ui.dart';
import '../models/exam_models.dart';
import '../theme/app_theme.dart';

/// Screen 06 Figma: Kết quả thi (thang điểm gốc /100, không quy đổi 495)
class ResultScreen extends StatelessWidget {
  final AttemptResult result;

  const ResultScreen({super.key, required this.result});

  String _formatDuration(int totalSeconds) {
    final m = totalSeconds ~/ 60;
    final s = totalSeconds % 60;
    return '$m phút ${s.toString().padLeft(2, '0')} giây';
  }

  String _formatTime(DateTime utc) {
    final t = utc.toLocal();
    return '${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')} • ${t.day.toString().padLeft(2, '0')}/${t.month.toString().padLeft(2, '0')}/${t.year}';
  }

  String _partSubtitle(int partNum) {
    switch (partNum) {
      case 5:
        return 'Part 5 — Hoàn thành câu';
      case 6:
        return 'Part 6 — Hoàn thành đoạn văn';
      case 7:
        return 'Part 7 — Đọc hiểu';
      default:
        return 'Part $partNum';
    }
  }

  @override
  Widget build(BuildContext context) {
    final scoreText = result.score == result.score.roundToDouble()
        ? '${result.score.toInt()}'
        : result.score.toStringAsFixed(1);

    return Scaffold(
      backgroundColor: AppColors.canvas,
      body: SingleChildScrollView(
        child: Column(
          children: [
            // Navy Result Hero matching Figma Screen 06
            Container(
              width: double.infinity,
              padding: EdgeInsets.fromLTRB(
                20,
                MediaQuery.of(context).padding.top + 28,
                20,
                28,
              ),
              color: AppColors.brandNavy,
              child: Column(
                children: [
                  Text(
                    result.status == 2
                        ? 'HẾT GIỜ — TỰ ĐỘNG NỘP BÀI'
                        : 'HOÀN THÀNH BÀI THI',
                    style: const TextStyle(
                      color: Color(0xFF93C5FD),
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      letterSpacing: 0.6,
                    ),
                  ),
                  const SizedBox(height: 6),
                  Text(
                    result.examTitle,
                    textAlign: TextAlign.center,
                    style: const TextStyle(
                      color: Colors.white,
                      fontSize: 18,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  const SizedBox(height: 18),
                  Container(
                    width: 136,
                    height: 136,
                    alignment: Alignment.center,
                    decoration: const BoxDecoration(
                      color: AppColors.brandPrimary,
                      shape: BoxShape.circle,
                    ),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        Text(
                          scoreText,
                          style: const TextStyle(
                            color: Colors.white,
                            fontSize: 42,
                            fontWeight: FontWeight.w700,
                            height: 1.05,
                          ),
                        ),
                        Text(
                          '/ ${result.totalQuestions} điểm',
                          style: const TextStyle(
                            color: Color(0xFFDBEAFE),
                            fontSize: 12.5,
                            fontWeight: FontWeight.w500,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: 14),
                  Text(
                    'Nộp lúc ${_formatTime(result.submittedAtUtc)}',
                    style: const TextStyle(color: Color(0xFFCBD5E1), fontSize: 11.5),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    'Thời gian làm bài: ${_formatDuration(result.durationUsedSeconds)}',
                    style: const TextStyle(color: Color(0xFFCBD5E1), fontSize: 11.5),
                  ),
                ],
              ),
            ),

            Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                children: [
                  // 3 Summary Cards (Correct / Wrong / Skipped)
                  Row(
                    children: [
                      Expanded(
                        child: _statBox(
                          '${result.correctCount}',
                          'Câu đúng',
                          AppColors.successSoft,
                          AppColors.success,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _statBox(
                          '${result.wrongCount}',
                          'Câu sai',
                          AppColors.dangerSoft,
                          AppColors.danger,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _statBox(
                          '${result.skippedCount}',
                          'Bỏ qua',
                          AppColors.card,
                          AppColors.textSecondary,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 16),

                  // Breakdown by Part
                  if (result.partBreakdowns.isNotEmpty)
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.all(16),
                      decoration: BoxDecoration(
                        color: AppColors.card,
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(color: AppColors.border),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'Chi tiết theo từng Part',
                            style: TextStyle(
                              fontSize: 14.5,
                              fontWeight: FontWeight.w700,
                              color: AppColors.textPrimary,
                            ),
                          ),
                          const SizedBox(height: 12),
                          for (final p in result.partBreakdowns) ...[
                            Container(
                              width: double.infinity,
                              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                              margin: const EdgeInsets.only(bottom: 10),
                              decoration: BoxDecoration(
                                color: AppColors.canvas,
                                borderRadius: BorderRadius.circular(10),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(
                                    _partSubtitle(p.partNumber),
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      fontWeight: FontWeight.w700,
                                      color: AppColors.brandNavy,
                                    ),
                                  ),
                                  const SizedBox(height: 3),
                                  Text(
                                    '${p.correctCount} / ${p.totalQuestions} đúng  (${p.wrongCount} sai • ${p.skippedCount} bỏ qua)',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ],
                        ],
                      ),
                    ),

                  const SizedBox(height: 20),
                  SizedBox(
                    width: double.infinity,
                    child: ElevatedButton(
                      onPressed: () => Navigator.of(context).pop(),
                      child: const Text('Quay về Danh sách đề thi'),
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

  Widget _statBox(String count, String label, Color bg, Color fg) {
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 14, horizontal: 8),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        children: [
          Text(
            count,
            style: TextStyle(
              fontSize: 24,
              fontWeight: FontWeight.w700,
              color: fg,
            ),
          ),
          const SizedBox(height: 2),
          Text(
            label,
            style: TextStyle(
              fontSize: 12,
              fontWeight: FontWeight.w600,
              color: fg,
            ),
          ),
        ],
      ),
    );
  }
}
