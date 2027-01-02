# Plan 086

- `ColouringBookLayout`: `PrintableCover`, `WelcomePage`, `PrintableDrawing`, `CertificatePage`, `GoodbyePage`, `PrintableFooter`.
- `PrintableWords` in Core, one new text column `BookVersions.PrintableWordsJson`. Old rows are null and print the general words.
- `BookTexts`: the general words; `BookDefaults.CurrentRevision` 4.
- Prompt `colouring.page-list`: natural page names and `extras`. The former text is in `replaces`, so an owner's own wording stays.
- `DraftEditor.SaveCoverAsync` and `CoverEditor.razor`: the words at Gate 2, with the children's word check.
- Going back: revert the pull request; the column can stay.
