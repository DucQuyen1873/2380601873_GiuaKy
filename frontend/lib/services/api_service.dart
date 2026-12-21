import 'dart:async';
import 'dart:convert';
import 'package:http/http.dart' as http;
import '../models/exam_models.dart';
import 'local_storage_service.dart';

class ApiException implements Exception {
  final String message;
  final int? statusCode;
  final bool isNetworkError;

  ApiException(this.message, {this.statusCode, this.isNetworkError = false});

  @override
  String toString() => message;
}

class ApiService {
  final LocalStorageService storage;

  ApiService(this.storage);

  Future<String> resolveUrl(String path) async {
    final base = await storage.getBaseUrl();
    if (path.startsWith('http://') || path.startsWith('https://')) return path;
    final cleanPath = path.startsWith('/') ? path : '/$path';
    return '$base$cleanPath';
  }

  Future<Map<String, String>> _authHeaders() async {
    final session = await storage.loadSession();
    return {
      'Content-Type': 'application/json',
      if (session != null) 'Authorization': 'Bearer ${session.accessToken}',
    };
  }

  String _extractError(http.Response resp, String fallback) {
    try {
      final decoded = jsonDecode(resp.body);
      if (decoded is Map<String, dynamic>) {
        if (decoded['message'] is String && (decoded['message'] as String).isNotEmpty) {
          return decoded['message'] as String;
        }
        if (decoded['error'] is Map && decoded['error']['message'] is String) {
          return decoded['error']['message'] as String;
        }
      }
    } catch (_) {}
    return fallback;
  }

  Future<StudentSession> login(String studentCode, String password) async {
    final url = Uri.parse(await resolveUrl('/api/student/auth/login'));
    try {
      final resp = await http
          .post(
            url,
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'studentCode': studentCode.trim(),
              'password': password,
            }),
          )
          .timeout(const Duration(seconds: 15));

      if (resp.statusCode == 200) {
        final session = StudentSession.fromJson(jsonDecode(resp.body) as Map<String, dynamic>);
        await storage.saveSession(session);
        return session;
      }
      throw ApiException(
        _extractError(resp, 'Đăng nhập thất bại (HTTP ${resp.statusCode}).'),
        statusCode: resp.statusCode,
      );
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException(
        'Không thể kết nối máy chủ. Kiểm tra địa chỉ API và đảm bảo Backend đang chạy.',
        isNetworkError: true,
      );
    }
  }

  Future<List<PublishedExamItem>> getPublishedExams() async {
    final url = Uri.parse(await resolveUrl('/api/student/exams'));
    try {
      final resp = await http
          .get(url, headers: await _authHeaders())
          .timeout(const Duration(seconds: 15));
      if (resp.statusCode == 200) {
        final list = jsonDecode(resp.body) as List;
        return list
            .map((e) => PublishedExamItem.fromJson(e as Map<String, dynamic>))
            .toList();
      }
      if (resp.statusCode == 401) {
        throw ApiException('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.', statusCode: 401);
      }
      throw ApiException(_extractError(resp, 'Không tải được danh sách đề thi.'), statusCode: resp.statusCode);
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException('Mất kết nối mạng tới máy chủ.', isNetworkError: true);
    }
  }

  Future<StudentExamPaper> startOrResumeExam(int examId) async {
    final url = Uri.parse(await resolveUrl('/api/student/exams/$examId/start'));
    try {
      final resp = await http
          .post(url, headers: await _authHeaders(), body: '{}')
          .timeout(const Duration(seconds: 20));
      if (resp.statusCode == 200) {
        return StudentExamPaper.fromJson(jsonDecode(resp.body) as Map<String, dynamic>);
      }
      throw ApiException(_extractError(resp, 'Không thể bắt đầu bài thi.'), statusCode: resp.statusCode);
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException('Mất kết nối mạng khi tải đề thi.', isNetworkError: true);
    }
  }

  Future<Map<String, dynamic>> saveAnswers(
    int attemptId,
    List<Map<String, dynamic>> answers,
  ) async {
    final url = Uri.parse(await resolveUrl('/api/student/attempts/$attemptId/answers'));
    try {
      final resp = await http
          .post(
            url,
            headers: await _authHeaders(),
            body: jsonEncode({'answers': answers}),
          )
          .timeout(const Duration(seconds: 12));
      if (resp.statusCode == 200) {
        return jsonDecode(resp.body) as Map<String, dynamic>;
      }
      throw ApiException(_extractError(resp, 'Không thể đồng bộ đáp án.'), statusCode: resp.statusCode);
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException('Mất kết nối mạng — đáp án vẫn được lưu tạm trên máy.', isNetworkError: true);
    }
  }

  Future<AttemptResult> submitAttempt(
    int attemptId, {
    required bool isAutoSubmit,
    required Map<int, int> allSelectedAnswers,
    required List<int> allQuestionIds,
  }) async {
    final url = Uri.parse(await resolveUrl('/api/student/attempts/$attemptId/submit'));
    final finalAnswers = allQuestionIds
        .map((qId) => {
              'publishedExamQuestionId': qId,
              'selectedPublishedOptionId': allSelectedAnswers[qId],
            })
        .toList();
    try {
      final resp = await http
          .post(
            url,
            headers: await _authHeaders(),
            body: jsonEncode({
              'isAutoSubmit': isAutoSubmit,
              'finalAnswers': finalAnswers,
            }),
          )
          .timeout(const Duration(seconds: 20));
      if (resp.statusCode == 200) {
        final result = AttemptResult.fromJson(jsonDecode(resp.body) as Map<String, dynamic>);
        await storage.clearLocalAnswers(attemptId);
        return result;
      }
      throw ApiException(_extractError(resp, 'Nộp bài thất bại.'), statusCode: resp.statusCode);
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException(
        'Mất kết nối mạng khi nộp bài! Toàn bộ đáp án đã được lưu an toàn trên thiết bị.',
        isNetworkError: true,
      );
    }
  }

  Future<AttemptResult> getAttemptResult(int attemptId) async {
    final url = Uri.parse(await resolveUrl('/api/student/attempts/$attemptId/result'));
    try {
      final resp = await http
          .get(url, headers: await _authHeaders())
          .timeout(const Duration(seconds: 15));
      if (resp.statusCode == 200) {
        return AttemptResult.fromJson(jsonDecode(resp.body) as Map<String, dynamic>);
      }
      throw ApiException(_extractError(resp, 'Không tải được kết quả bài thi.'), statusCode: resp.statusCode);
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException('Mất kết nối mạng tới máy chủ.', isNetworkError: true);
    }
  }

  Future<List<AttemptResult>> getHistory() async {
    final url = Uri.parse(await resolveUrl('/api/student/attempts/history'));
    try {
      final resp = await http
          .get(url, headers: await _authHeaders())
          .timeout(const Duration(seconds: 15));
      if (resp.statusCode == 200) {
        final list = jsonDecode(resp.body) as List;
        return list
            .map((e) => AttemptResult.fromJson(e as Map<String, dynamic>))
            .toList();
      }
      throw ApiException(_extractError(resp, 'Không tải được lịch sử thi.'), statusCode: resp.statusCode);
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException('Mất kết nối mạng tới máy chủ.', isNetworkError: true);
    }
  }
}
