import 'package:material_ui/material_ui.dart';
import 'models/exam_models.dart';
import 'screens/home_screen.dart';
import 'screens/login_screen.dart';
import 'services/api_service.dart';
import 'services/local_storage_service.dart';
import 'theme/app_theme.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(const ToeicStudentApp());
}

class ToeicStudentApp extends StatelessWidget {
  const ToeicStudentApp({super.key});

  @override
  Widget build(BuildContext context) {
    final storage = LocalStorageService();
    final api = ApiService(storage);

    return MaterialApp(
      title: 'TOEIC Reading Exam',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.build(),
      home: _AuthGate(api: api, storage: storage),
    );
  }
}

class _AuthGate extends StatefulWidget {
  final ApiService api;
  final LocalStorageService storage;

  const _AuthGate({required this.api, required this.storage});

  @override
  State<_AuthGate> createState() => _AuthGateState();
}

class _AuthGateState extends State<_AuthGate> {
  StudentSession? _session;
  bool _checking = true;

  @override
  void initState() {
    super.initState();
    _check();
  }

  Future<void> _check() async {
    final s = await widget.storage.loadSession();
    if (mounted) {
      setState(() {
        _session = s;
        _checking = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_checking) {
      return const Scaffold(
        body: Center(child: CircularProgressIndicator()),
      );
    }
    if (_session != null) {
      return HomeScreen(
        session: _session!,
        api: widget.api,
        storage: widget.storage,
      );
    }
    return LoginScreen(api: widget.api, storage: widget.storage);
  }
}
