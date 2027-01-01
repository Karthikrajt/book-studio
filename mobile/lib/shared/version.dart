/// This app's version, the same as in pubspec.yaml (a test compares them).
const appVersion = '0.1.0';

/// Whether [version] comes before [least]. An empty or odd text is never a reason to stop anybody.
bool isOlder(String version, String least) {
  List<int>? parts(String text) {
    final numbers = text.split('.').map(int.tryParse).toList();
    return numbers.contains(null) ? null : numbers.cast<int>();
  }

  final (a, b) = (parts(version), parts(least));
  if (a == null || b == null) return false;
  for (var i = 0; i < a.length || i < b.length; i++) {
    final (x, y) = (i < a.length ? a[i] : 0, i < b.length ? b[i] : 0);
    if (x != y) return x < y;
  }
  return false;
}
