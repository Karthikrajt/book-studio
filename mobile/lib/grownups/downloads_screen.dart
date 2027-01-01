import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../data/downloads.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import 'grownups_page.dart';

/// Which books are on the phone, and how much room they may take.
class DownloadsScreen extends StatefulWidget {
  const DownloadsScreen({super.key, required this.onBack});

  final VoidCallback onBack;

  @override
  State<DownloadsScreen> createState() => _DownloadsScreenState();
}

class _DownloadsScreenState extends State<DownloadsScreen> {
  late final _downloads = context.read<Downloads>();

  @override
  void initState() {
    super.initState();
    _downloads.measure();
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final books = context.watch<Downloads>().state;
    return ListenableBuilder(
      listenable: Listenable.merge([
        _downloads.limit,
        _downloads.used,
        _downloads.wifiOnly,
      ]),
      builder: (context, _) {
        final limit = _downloads.limit.value * Downloads.mega;
        return GrownupsPage(
          title: words.downloads,
          onBack: widget.onBack,
          children: [
            Text(words.downloadsWhat, style: text.bodyMedium),
            ClipRRect(
              borderRadius: BorderRadius.circular(8),
              child: LinearProgressIndicator(
                value: (_downloads.used.value / limit).clamp(0, 1),
                minHeight: 16,
                color: Hue.green,
                backgroundColor: Hue.mint,
              ),
            ),
            Text(
              words.spaceUsed(
                megabytes(_downloads.used.value),
                megabytes(limit),
              ),
              style: text.bodyLarge,
            ),
            Text(words.spaceMost, style: text.titleLarge),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                for (final mega in Downloads.limits)
                  ChoiceChip(
                    label: Text(megabytes(mega * Downloads.mega)),
                    selected: mega == _downloads.limit.value,
                    materialTapTargetSize: MaterialTapTargetSize.padded,
                    onSelected: (_) => _downloads.setLimit(mega),
                  ),
              ],
            ),
            SwitchListTile(
              contentPadding: EdgeInsets.zero,
              title: Text(words.wifiOnly, style: text.bodyLarge),
              value: _downloads.wifiOnly.value,
              onChanged: _downloads.setWifiOnly,
            ),
            const Divider(height: 24),
            if (books.isEmpty) Text(words.noDownloads, style: text.bodyLarge),
            for (final book in books)
              Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          '${book.card.name} (${megabytes(book.bytes)})',
                          style: text.bodyLarge,
                        ),
                        DownloadState(download: book),
                      ],
                    ),
                  ),
                  IconButton(
                    onPressed: () => _downloads.remove(book.card.id),
                    tooltip: words.takeOff(book.card.name),
                    constraints: const BoxConstraints(
                      minWidth: touch,
                      minHeight: touch,
                    ),
                    icon: const Icon(Icons.delete_outline_rounded),
                  ),
                ],
              ),
            TextButton(
              onPressed: _removeAll,
              style: TextButton.styleFrom(foregroundColor: Hue.danger),
              child: Text(words.takeAllOff),
            ),
          ],
        );
      },
    );
  }

  Future<void> _removeAll() async {
    final words = Words.of(context);
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(words.takeAllOff),
        content: SingleChildScrollView(child: Text(words.takeAllOffAsk)),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: Text(words.keepIt),
          ),
          TextButton(
            onPressed: () => Navigator.pop(context, true),
            style: TextButton.styleFrom(foregroundColor: Hue.danger),
            child: Text(words.deleteYes),
          ),
        ],
      ),
    );
    if (sure == true) await _downloads.removeAll();
  }
}
