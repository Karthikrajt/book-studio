import 'package:material_ui/material_ui.dart';

/// The app's colours (docs/kids-app/F-UI-UX-SPECIFICATION.md). Each part of the app is one crayon.
abstract final class Hue {
  static const line = Color(0xFF173B2C); // All words and outlines.
  static const paper = Color(0xFFFFFFFF);
  static const tomato = Color(0xFFD93A43);
  static const orange = Color(0xFFF58A07);
  static const blue = Color(0xFF2C6FD6);
  static const green = Color(0xFF28834B);
  static const pink = Color(0xFFC7377F);
  static const yellow = Color(
    0xFFFFD23F,
  ); // The crayon box, stars, the word being read.
  static const sky = Color(0xFFCFEFFA);
  static const peach = Color(0xFFFFE7C7);
  static const mint = Color(0xFFBFE8C4);
  static const rose = Color(0xFFFBD9E8);
  static const danger = Color(
    0xFFB3202B,
  ); // Only for grown-ups: deleting, and what went wrong.
  static const night = Color(0xFF16326B);
}

/// The smallest size of anything a child touches.
const double touch = 56;

const _tamil = ['NotoSansTamil'];

ThemeData kidsTheme() {
  const title = TextStyle(
    fontFamily: 'Fredoka',
    fontWeight: FontWeight.w700,
    fontFamilyFallback: _tamil,
    color: Hue.line,
    height: 1.2,
  );
  const text = TextStyle(
    fontFamily: 'Nunito',
    fontFamilyFallback: _tamil,
    color: Hue.line,
    height: 1.4,
  );
  return ThemeData(
    colorScheme: ColorScheme.fromSeed(
      seedColor: Hue.green,
      primary: Hue.green,
      onPrimary: Hue.paper,
      surface: Hue.paper,
      onSurface: Hue.line,
    ),
    scaffoldBackgroundColor: Hue.paper,
    textTheme: TextTheme(
      headlineMedium: title.copyWith(fontSize: 28),
      titleLarge: title.copyWith(fontSize: 20),
      labelLarge: title.copyWith(fontSize: 18),
      labelMedium: title.copyWith(fontSize: 14),
      bodyLarge: text.copyWith(fontSize: 18, fontWeight: FontWeight.w700),
      bodyMedium: text.copyWith(fontSize: 16),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(touch, touch),
        padding: const EdgeInsets.symmetric(horizontal: 24),
        textStyle: title.copyWith(fontSize: 18),
        shape: const StadiumBorder(),
      ),
    ),
  );
}
