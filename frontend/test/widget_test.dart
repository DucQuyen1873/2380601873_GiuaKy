import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:toeic_student_app/screens/login_screen.dart';
import 'package:toeic_student_app/services/api_service.dart';
import 'package:toeic_student_app/services/local_storage_service.dart';

void main() {
  testWidgets('LoginScreen renders MSSV & Password fields and validates short MSSV', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final storage = LocalStorageService();
    final api = ApiService(storage);

    await tester.pumpWidget(
      MaterialApp(
        home: LoginScreen(api: api, storage: storage),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('TOEIC Reading Exam'), findsOneWidget);
    expect(find.text('Đăng nhập ngay'), findsOneWidget);

    // Enter short MSSV (< 10 chars) and verify validation message
    final mssvField = find.byType(TextFormField).first;
    await tester.enterText(mssvField, '12345');
    await tester.tap(find.text('Đăng nhập ngay'));
    await tester.pump();

    expect(find.text('MSSV phải có tối thiểu 10 ký tự'), findsOneWidget);
  });
}
