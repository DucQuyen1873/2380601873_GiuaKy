import 'package:material_ui/material_ui.dart';
import '../models/exam_models.dart';
import '../theme/app_theme.dart';

/// Renders a TOEIC Part 6 / Part 7 passage:
/// - Zoomable embedded images (inline + tap to open full-screen InteractiveViewer)
/// - Crisp native bordered Tables parsed from `<table class="toeic-table">...</table>`
/// - Clean paragraphs parsed from `<p>...</p>` with `<br/>` line breaks & HTML entity decoding
class PassageViewer extends StatelessWidget {
  final StudentPassage passage;
  final String apiBaseUrl;

  const PassageViewer({
    super.key,
    required this.passage,
    required this.apiBaseUrl,
  });

  String _fullImageUrl(String url) {
    if (url.startsWith('http://') || url.startsWith('https://')) return url;
    final clean = url.startsWith('/') ? url : '/$url';
    return '$apiBaseUrl$clean';
  }

  void _openFullScreenZoom(BuildContext context, {String? imageUrl}) {
    showDialog<void>(
      context: context,
      barrierColor: Colors.black87,
      builder: (ctx) => Dialog.fullscreen(
        backgroundColor: Colors.black,
        child: SafeArea(
          child: Column(
            children: [
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    Text(
                      'Đoạn ${passage.passageOrder} • ${passage.passageType} (Chụm 2 ngón để phóng to)',
                      style: const TextStyle(
                        color: Colors.white,
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                    IconButton(
                      icon: const Icon(Icons.close, color: Colors.white),
                      onPressed: () => Navigator.of(ctx).pop(),
                    ),
                  ],
                ),
              ),
              Expanded(
                child: InteractiveViewer(
                  minScale: 1.0,
                  maxScale: 5.0,
                  child: Center(
                    child: imageUrl != null
                        ? Image.network(
                            imageUrl,
                            fit: BoxFit.contain,
                            errorBuilder: (_, _, _) => const Text(
                              'Không tải được hình ảnh',
                              style: TextStyle(color: Colors.white70),
                            ),
                          )
                        : SingleChildScrollView(
                            padding: const EdgeInsets.all(16),
                            child: Container(
                              padding: const EdgeInsets.all(16),
                              decoration: BoxDecoration(
                                color: Colors.white,
                                borderRadius: BorderRadius.circular(12),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: _buildHtmlBlocks(passage.contentHtml, fontSize: 15),
                              ),
                            ),
                          ),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        // Images (Form, Survey, Text-message chain) with tap-to-zoom
        for (final relUrl in passage.imageUrls) ...[
          GestureDetector(
            onTap: () => _openFullScreenZoom(context, imageUrl: _fullImageUrl(relUrl)),
            child: Stack(
              children: [
                Container(
                  width: double.infinity,
                  margin: const EdgeInsets.only(bottom: 10),
                  decoration: BoxDecoration(
                    color: Colors.white,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(color: AppColors.border),
                  ),
                  clipBehavior: Clip.antiAlias,
                  child: InteractiveViewer(
                    minScale: 1.0,
                    maxScale: 4.0,
                    child: Image.network(
                      _fullImageUrl(relUrl),
                      fit: BoxFit.contain,
                      loadingBuilder: (ctx, child, progress) {
                        if (progress == null) return child;
                        return const Padding(
                          padding: EdgeInsets.all(24),
                          child: Center(child: CircularProgressIndicator(strokeWidth: 2)),
                        );
                      },
                      errorBuilder: (_, _, _) => const Padding(
                        padding: EdgeInsets.all(16),
                        child: Text(
                          'Không tải được ảnh bài đọc. Kiểm tra kết nối máy chủ.',
                          style: TextStyle(color: AppColors.danger, fontSize: 12),
                        ),
                      ),
                    ),
                  ),
                ),
                Positioned(
                  right: 8,
                  top: 8,
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                    decoration: BoxDecoration(
                      color: AppColors.brandNavy.withValues(alpha: 0.85),
                      borderRadius: BorderRadius.circular(6),
                    ),
                    child: const Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Icon(Icons.zoom_in, size: 14, color: Colors.white),
                        SizedBox(width: 4),
                        Text(
                          'Phóng to',
                          style: TextStyle(
                            color: Colors.white,
                            fontSize: 11,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],

        // Text / Word Table HTML blocks
        if (passage.contentHtml.trim().isNotEmpty) ...[
          Align(
            alignment: Alignment.centerRight,
            child: InkWell(
              onTap: () => _openFullScreenZoom(context),
              borderRadius: BorderRadius.circular(6),
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                margin: const EdgeInsets.only(bottom: 6),
                decoration: BoxDecoration(
                  color: AppColors.brandSoft,
                  borderRadius: BorderRadius.circular(6),
                ),
                child: const Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(Icons.open_in_full, size: 12, color: AppColors.brandNavy),
                    SizedBox(width: 4),
                    Text(
                      'Mở rộng đọc',
                      style: TextStyle(
                        fontSize: 11,
                        fontWeight: FontWeight.w600,
                        color: AppColors.brandNavy,
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
          ..._buildHtmlBlocks(passage.contentHtml, fontSize: 13.5),
        ],
      ],
    );
  }

  List<Widget> _buildHtmlBlocks(String html, {double fontSize = 13.5}) {
    final widgets = <Widget>[];
    final tokenRegex = RegExp(
      r'(<table[\s\S]*?</table>|<p>[\s\S]*?</p>)',
      caseSensitive: false,
    );
    final matches = tokenRegex.allMatches(html).toList();

    if (matches.isEmpty) {
      final clean = _decodeHtml(_stripTags(html));
      if (clean.isNotEmpty) {
        widgets.add(Text(
          clean,
          style: TextStyle(fontSize: fontSize, height: 1.55, color: AppColors.textPrimary),
        ));
      }
      return widgets;
    }

    for (final m in matches) {
      final block = m.group(0) ?? '';
      if (block.toLowerCase().startsWith('<table')) {
        widgets.add(_buildTableWidget(block));
        widgets.add(const SizedBox(height: 10));
      } else {
        final inner = block
            .replaceAll(RegExp(r'^<p>|</p>$', caseSensitive: false), '')
            .replaceAll(RegExp(r'<br\s*/?>', caseSensitive: false), '\n');
        final text = _decodeHtml(_stripTags(inner)).trim();
        if (text.isNotEmpty) {
          widgets.add(
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: Text(
                text,
                style: TextStyle(
                  fontSize: fontSize,
                  height: 1.55,
                  color: AppColors.textPrimary,
                ),
              ),
            ),
          );
        }
      }
    }
    return widgets;
  }

  Widget _buildTableWidget(String tableHtml) {
    final rowMatches = RegExp(r'<tr>([\s\S]*?)</tr>', caseSensitive: false).allMatches(tableHtml);
    final tableRows = <TableRow>[];
    int maxCols = 0;
    final parsedRows = <List<({bool isHeader, String text})>>[];

    for (final rm in rowMatches) {
      final rowContent = rm.group(1) ?? '';
      final cellMatches = RegExp(r'<(th|td)>([\s\S]*?)</\1>', caseSensitive: false).allMatches(rowContent);
      final cells = <({bool isHeader, String text})>[];
      for (final cm in cellMatches) {
        final isHeader = (cm.group(1) ?? '').toLowerCase() == 'th';
        final raw = (cm.group(2) ?? '').replaceAll(RegExp(r'<br\s*/?>', caseSensitive: false), '\n');
        cells.add((isHeader: isHeader, text: _decodeHtml(_stripTags(raw)).trim()));
      }
      if (cells.isNotEmpty) {
        if (cells.length > maxCols) maxCols = cells.length;
        parsedRows.add(cells);
      }
    }

    if (parsedRows.isEmpty || maxCols == 0) return const SizedBox.shrink();

    for (final r in parsedRows) {
      final padded = List.generate(
        maxCols,
        (i) => i < r.length ? r[i] : (isHeader: false, text: ''),
      );
      tableRows.add(
        TableRow(
          decoration: BoxDecoration(
            color: padded.first.isHeader ? AppColors.brandSoft : Colors.white,
          ),
          children: padded.map((cell) {
            return Padding(
              padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 6),
              child: Text(
                cell.text,
                style: TextStyle(
                  fontSize: 11.5,
                  fontWeight: cell.isHeader ? FontWeight.w700 : FontWeight.w400,
                  color: cell.isHeader ? AppColors.brandNavy : AppColors.textPrimary,
                ),
              ),
            );
          }).toList(),
        ),
      );
    }

    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      child: ConstrainedBox(
        constraints: const BoxConstraints(minWidth: 320),
        child: Table(
          border: TableBorder.all(color: const Color(0xFFCBD5E1), width: 1),
          defaultColumnWidth: const IntrinsicColumnWidth(),
          children: tableRows,
        ),
      ),
    );
  }

  String _stripTags(String s) => s.replaceAll(RegExp(r'<[^>]+>'), '');

  String _decodeHtml(String s) {
    return s
        .replaceAll('&nbsp;', ' ')
        .replaceAll('&amp;', '&')
        .replaceAll('&lt;', '<')
        .replaceAll('&gt;', '>')
        .replaceAll('&quot;', '"')
        .replaceAll('&#39;', "'")
        .replaceAll('&apos;', "'");
  }
}
