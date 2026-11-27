# Changelog

## 0.1.0

First release.

- `resx-check <directory> --base <file.resx> --cultures <list>` compares each
  `<name>.<culture>.resx` with the neutral `<name>.resx` as raw XML, without resource
  fallback: missing locale files, missing, extra and duplicate keys.
- Keys listed in `resx-check.json` are checked as composite format strings: syntax with the
  runtime's `CompositeFormat.Parse`, and the set of placeholder indices (`missing-index`,
  `extra-index`). Reordered and repeated placeholders, alignment, format specifiers and escaped
  braces are accepted.
- Terminal report with file, line, key, culture and evidence; `--format json` and
  `--report <file>` for a versioned, byte-stable JSON report.
- Exit codes: 0 no findings, 1 findings, 2 invalid invocation or unreadable file. Malformed XML
  is reported with the parser's line and column, and findings from readable files are kept.
- `examples/ReceiptApp`, an en/ro/ru console app whose Romanian receipt loses its amount, and
  `examples/github-actions/resx-check.yml` for consumers.
