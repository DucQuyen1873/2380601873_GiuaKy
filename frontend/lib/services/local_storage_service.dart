import 'dart:convert';
import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../models/exam_models.dart';

class LocalStorageService {
  static const _kBaseUrl = 'toeic_api_base_url';
  static const _kToken = 'toeic_student_token';
  static const _kUserId = 'toeic_student_user_id';
  static const _kStudentCode = 'toeic_student_code';
  static const _kFullName = 'toeic_student_full_name';

  /// Default URL: Android Emulator accesses host localhost via 10.0.2.2; Web uses localhost.
  static String get defaultBaseUrl =>
      kIsWeb ? 'http://localhost:5000' : 'http://10.0.2.2:5000';

  Future<String> getBaseUrl() async {
    final prefs = await SharedPreferences.getInstance();
    final saved = prefs.getString(_kBaseUrl);
    if (saved == null || saved.trim().isEmpty) return defaultBaseUrl;
    return saved.trim().replaceAll(RegExp(r'/+$'), '');
  }

  Future<void> setBaseUrl(String url) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_kBaseUrl, url.trim().replaceAll(RegExp(r'/+$'), ''));
  }

  Future<void> saveSession(StudentSession session) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_kToken, session.accessToken);
    await prefs.setInt(_kUserId, session.userId);
    await prefs.setString(_kStudentCode, session.studentCode);
    await prefs.setString(_kFullName, session.fullName);
  }

  Future<StudentSession?> loadSession() async {
    final prefs = await SharedPreferences.getInstance();
    final token = prefs.getString(_kToken);
    if (token == null || token.isEmpty) return null;
    return StudentSession(
      accessToken: token,
      userId: prefs.getInt(_kUserId) ?? 0,
      studentCode: prefs.getString(_kStudentCode) ?? '',
      fullName: prefs.getString(_kFullName) ?? '',
    );
  }

  Future<void> clearSession() async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove(_kToken);
    await prefs.remove(_kUserId);
    await prefs.remove(_kStudentCode);
    await prefs.remove(_kFullName);
  }

  /// Local answer cache per attemptId so student never loses work even if app closes or network drops!
  Future<void> saveLocalAnswers(int attemptId, Map<int, int> answers) async {
    final prefs = await SharedPreferences.getInstance();
    final encoded = jsonEncode(
      answers.map((k, v) => MapEntry(k.toString(), v)),
    );
    await prefs.setString('toeic_attempt_answers_$attemptId', encoded);
  }

  Future<Map<int, int>> loadLocalAnswers(int attemptId) async {
    final prefs = await SharedPreferences.getInstance();
    final raw = prefs.getString('toeic_attempt_answers_$attemptId');
    if (raw == null || raw.isEmpty) return {};
    try {
      final decoded = jsonDecode(raw) as Map<String, dynamic>;
      final map = <int, int>{};
      decoded.forEach((k, v) {
        final qId = int.tryParse(k);
        if (qId != null && v != null) {
          map[qId] = (v as num).toInt();
        }
      });
      return map;
    } catch (_) {
      return {};
    }
  }

  Future<void> clearLocalAnswers(int attemptId) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove('toeic_attempt_answers_$attemptId');
  }
}
