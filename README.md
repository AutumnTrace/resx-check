# resx-check

[![CI](https://github.com/AutumnTrace/resx-check/actions/workflows/ci.yml/badge.svg)](https://github.com/AutumnTrace/resx-check/actions/workflows/ci.yml)

A translated .resx string can lose a `{0}` placeholder and still compile and run, so the first
person to notice is a customer reading a receipt with no amount on it.

![Terminal output of "dotnet resx-check Resources/ --base Strings.resx --cultures ro,ru" in the example app. The ro section shows a red "error missing-index Receipt Resources/Strings.ro.resx:19:5", explains that the neutral text uses {0} but the ro text does not, and lines up the neutral text "Paid {0:C2} to {1}." (uses {0} {1}) with the Romanian text "Ați plătit către {1}." (uses {1}). The ru section shows a green "pass: 3 strings; placeholders match in 1 formatted key". The last line reads "1 finding in ro. Exit code 1."](docs/media/receipt-check.png)

The image is the installed package's colored output for that command, rendered to PNG by
[`scripts/readme-image.sh`](scripts/readme-image.sh).

## Try it

Needs the .NET 10 SDK and Git.

```sh
git clone https://github.com/AutumnTrace/resx-check
cd resx-check
dotnet pack src/ResxCheck -c Release -o artifacts/package
cd examples/ReceiptApp
dotnet tool restore --add-source ../../artifacts/package
dotnet resx-check Resources/ --base Strings.resx --cultures ro,ru
```

The last command exits with code 1. `dotnet run` in the same folder shows the bug it found: the
Romanian line formats without an error and has no amount.

```
en-US  Receipt: Paid $42.50 to Corner Bakery.
ro-RO  Chitanță: Ați plătit către Corner Bakery.
ru-RU  Чек: Получатель Corner Bakery: оплачено 42,50 ₽.
```

## Input and output

[`examples/ReceiptApp/Resources`](examples/ReceiptApp/Resources) holds one resource family:

| Key | `Strings.resx` (neutral) | `Strings.ro.resx` | `Strings.ru.resx` |
| --- | --- | --- | --- |
| `Title` | `Receipt` | `Chitanță` | `Чек` |
| `Receipt` | `Paid {0:C2} to {1}.` | `Ați plătit către {1}.` | `Получатель {1}: оплачено {0:C2}.` |
| `TemplateHint` | `Type {name} where the customer's name should appear.` | `Scrieți {name} acolo unde trebuie să apară numele clientului.` | `Напишите {name} там, где должно стоять имя клиента.` |

and `resx-check.json`, which says which keys are composite format strings:

```json
{
  "formatted": {
    "Strings.resx": ["Receipt"]
  }
}
```

`--format json` prints exactly one diagnostic (abridged here; the whole report is
[`tests/ResxCheck.Tests/Golden/receipt-report.json`](tests/ResxCheck.Tests/Golden/receipt-report.json)):

```json
{
  "rule": "missing-index",
  "kind": "finding",
  "culture": "ro",
  "file": "Resources/Strings.ro.resx",
  "line": 19,
  "column": 5,
  "key": "Receipt",
  "message": "The neutral text of 'Receipt' uses {0} but the ro text does not, so argument 0 is never shown. Put {0} back into the translation.",
  "evidence": {
    "index": 0,
    "neutralText": "Paid {0:C2} to {1}.",
    "neutralIndices": [0, 1],
    "text": "Ați plătit către {1}.",
    "indices": [1],
    "neutralLocation": { "file": "Resources/Strings.resx", "line": 19, "column": 5 }
  }
}
```

The Russian text uses both placeholders in the opposite order, which is valid, so `ru` passes.
`TemplateHint` contains braces but is not declared as formatted, so it is plain text and only
checked for presence. Declared as formatted, it would be reported as `malformed-format`, because
`{name}` is not a format item and `string.Format` would throw.

### Același exemplu, în română

Textul neutru `Paid {0:C2} to {1}.` primește două argumente: suma și numele comerciantului.
Traducerea română `Ați plătit către {1}.` a pierdut `{0}`, așa că aplicația afișează
„Ați plătit către Corner Bakery.”, fără sumă și fără nicio eroare. resx-check raportează un
singur diagnostic `missing-index`, pentru indexul 0. Traducerea rusă folosește ambele argumente
în ordine inversă, ceea ce este permis, deci trece verificarea.

### Тот же пример по-русски

Нейтральный текст `Paid {0:C2} to {1}.` принимает два аргумента: сумму и название магазина.
В румынском переводе `Ați plătit către {1}.` пропал `{0}`, поэтому приложение без всякой ошибки
выводит «Ați plătit către Corner Bakery.», то есть строку без суммы. resx-check сообщает ровно
об одной находке `missing-index` для индекса 0. В русском переводе
`Получатель {1}: оплачено {0:C2}.` аргументы стоят в обратном порядке; это допустимо, поэтому
проверка проходит.

## The key decision: compare files, never resources

At runtime `ResourceManager` falls back from `ro-RO` to `ro` to the neutral resources. That
fallback is what hides the bug: a missing Romanian key shows English text, and a broken one shows
whatever survived. So resx-check never loads resources. It reads each `.resx` as XML with
`System.Xml.Linq` and line information, takes the neutral file's string entries as the contract,
and compares every `Strings.<culture>.resx` with that contract directly.

For keys declared as formatted, the syntax check is the runtime's own parser,
[`CompositeFormat.Parse`](https://learn.microsoft.com/dotnet/api/system.text.compositeformat.parse):
a text it accepts is one `string.Format` accepts. The parser does not expose which indices a text
uses, so a small scanner ([`PlaceholderScanner`](src/ResxCheck/Formats/PlaceholderScanner.cs))
collects them, and only from texts the parser has already accepted. The tests hold the scanner to
the runtime: for 19 hand-picked strings and 2,000 generated ones (fixed seed, mixing text, escaped
braces, repeated and reordered items, alignments and format components) its result must equal
`CompositeFormat.MinimumArgumentCount` and the set of arguments `string.Format` actually prints.

Which keys are format strings is declared in `resx-check.json`, not guessed from braces:
`Type {name} here` is good plain text and an invalid format string. Guessing would report it, or
skip real format strings that happen to have no placeholder yet.

## Rules

| Rule | Kind | Reported when |
| --- | --- | --- |
| `missing-locale-file` | finding | `<name>.<culture>.resx` does not exist |
| `missing-key` | finding | a neutral string key is absent from the culture file |
| `extra-key` | finding | the culture file has a string key the neutral file lacks (names are case-sensitive, as `ResourceManager` lookups are) |
| `duplicate-key` | finding | a name appears twice in one file, compared case-insensitively; the build keeps the first and warns MSB3568 |
| `malformed-format` | finding | a declared key's text is rejected by `CompositeFormat.Parse`, or uses an index above 999,999 |
| `missing-index` | finding | the neutral text uses `{n}` and the translation does not |
| `extra-index` | finding | the translation uses `{n}` and the neutral text does not |
| `manifest-unknown-key` | finding | `resx-check.json` lists a key that is not a string entry of the neutral file |
| `malformed-xml` | input error | a file is not well-formed XML; reported with the parser's line and column |
| `not-resx` | input error | the XML root element is not `<root>` |
| `unreadable-file` | input error | the file could not be opened |

Valid and not reported: reordered placeholders, a placeholder used twice, alignment (`{0,8}`,
`{0,-8}`), format components (`{0:N2}`, `{0,8:N2}`), escaped braces (`{{0}}` is the literal text
`{0}`), and a different format component for the same index (`{0:C2}` against `{0}`).

An input error does not stop the run: the other files are still checked and their findings are
printed. Each diagnostic carries its file, line and column where there is one, key, culture
(`null` for the neutral file and the manifest), message and evidence.

## Usage

```
resx-check <directory> --base <file.resx> --cultures <list> [options]

  --base <file.resx>        Neutral file name inside <directory> (required)
  --cultures <list>         Comma-separated cultures to check, e.g. ro,ru (required)
  --manifest <file>         Keys that are composite format strings
                            (default: <directory>/resx-check.json if it exists)
  --format text|json        What to print on stdout (default: text)
  --report <file>           Also write the JSON report to <file>
  --color auto|always|never Colored text output (default: auto; NO_COLOR turns it off)
```

| Exit code | Meaning |
| --- | --- |
| 0 | no findings |
| 1 | at least one finding |
| 2 | invalid invocation (unknown option, missing directory, neutral file or manifest, invalid manifest), or a file that could not be read; 2 takes precedence over 1 |

Invocation errors go to stderr with no report. The JSON report has `schemaVersion: 1`, the tool
version, the neutral file, the manifest and its formatted keys, one entry per culture with its
status (`checked`, `missing`, `unreadable`, `not-compared`), a summary with the exit code, and the
diagnostics sorted by culture, file, line, key and rule. It contains no timestamps and no
absolute paths unless you passed absolute paths, and uses `\n` line endings on every OS, so two
runs on the same input produce the same bytes.

To run it in a pull request, see [`examples/github-actions/resx-check.yml`](examples/github-actions/resx-check.yml).

## Commands

| Task | Command |
| --- | --- |
| Build | `dotnet build resx-check.slnx` |
| Test | `dotnet test --solution resx-check.slnx` |
| Demo | the [Try it](#try-it) commands; `dotnet run --project examples/ReceiptApp` for the app |
| Package smoke test | `dotnet pack src/ResxCheck -c Release -o artifacts/package` then `scripts/smoke-package.sh` |
| Release assets | `scripts/build-release.sh` (packs, smoke-tests, writes `artifacts/release`) |
| README image | `CHROME=<path to chrome> scripts/readme-image.sh` after the smoke test |
| Accept new golden output | `RESX_CHECK_UPDATE_GOLDEN=1 dotnet test --solution resx-check.slnx` |

The scripts are Bash (Git Bash on Windows). The smoke test copies the example from the committed
revision with `git archive`, so commit before running it.

## How to verify it

- `dotnet test --solution resx-check.slnx` runs 140 tests (xUnit v3 on Microsoft.Testing.Platform).
  They cover every rule above, the receipt example (exactly one `missing-index`, for index 0, and
  a pass for Russian), the runtime consequence of the Romanian bug, escaped braces, repeated
  placeholders, alignment and format syntax, plain text with braces, duplicate keys, a missing
  locale file, malformed XML with findings kept from readable files, every invocation error,
  and byte-for-byte golden text and JSON reports.
- `scripts/build-release.sh` packs the tool and runs [`scripts/smoke-package.sh`](scripts/smoke-package.sh),
  which installs the `.nupkg` from a local feed into a fresh folder (new tool manifest) and into a
  copy of the example (its committed manifest), each with a private NuGet package cache, runs the
  headline command, expects exit code 1, compares text and JSON with the golden files, and checks
  that an invalid invocation exits 2.

Files worth reading first: [`Checker.cs`](src/ResxCheck/Checking/Checker.cs) (the rules),
[`PlaceholderScanner.cs`](src/ResxCheck/Formats/PlaceholderScanner.cs) and its
[tests](tests/ResxCheck.Tests/PlaceholderScannerTests.cs).

## Supported scope

- One resource family per run: `<name>.resx` and `<name>.<culture>.resx` in one folder.
- String entries only. Typed resources (a `type` other than `System.String`, or a `mimetype`)
  and file references (`ResXFileRef`) are skipped and counted.
- The tool runs on .NET 10. The project being checked can target any .NET version; the .resx
  format is the same.
- Syntax and argument presence only. Translation quality and type-specific formatting are left to
  human review.

## Limitations

- Placeholder checks run only for keys listed in `resx-check.json`. A new formatted key that
  nobody adds there is only checked for presence, so a translation that drops its `{0}` passes.
- Format components are not compared. A translation that turns `{0:C2}` into `{0}` passes, and the
  Romanian receipt shows `42,50` instead of `42,50 RON`.
- Every culture file is compared with the neutral file, never with its parent culture. A
  `Strings.ro-MD.resx` that only contains the keys that differ from `Strings.ro.resx` reports every
  other key as `missing-key`.
- One resource family per run. A project with `Strings.resx` and `Errors.resx` needs two runs, for
  example two CI steps.
- No SARIF output yet. Findings do not appear as pull-request annotations; read the job log or the
  JSON report.
- Not published on nuget.org. Installing needs the `.nupkg` from a GitHub release and
  `--add-source`, as in the example workflow.
- Indices above 999,999 are reported as `malformed-format` although `CompositeFormat.Parse` accepts
  them. A deliberate `{1000000}` fails the check.
- `duplicate-key` follows what MSBuild's resource generator did in testing with SDK 10.0.401
  (first definition kept, case-insensitive, warning MSB3568). A build pipeline that reads .resx
  differently could keep a different definition than the one resx-check compares.

## Tested toolchain

- Windows 11 Pro 10.0.26200, x64
- .NET SDK 10.0.401 (runtime 10.0.12), xUnit v3 4.0.3 on Microsoft.Testing.Platform
- Git 2.55.0.windows.5 and its Bash for the scripts
- Chromium 159.0.8154.6 (Playwright build 1255) for the README image

Fresh-clone run on 2026-11-27, with `NUGET_PACKAGES` and `DOTNET_CLI_HOME` pointed at empty folders
so that nothing cached on the machine could stand in for the new package:

| Command | Result |
| --- | --- |
| the five [Try it](#try-it) commands after `git clone` | pack and tool restore succeed; the headline run prints the report in the image and exits 1 |
| `dotnet run` in `examples/ReceiptApp` | the three receipt lines shown under Try it; the Romanian one has no amount |
| `dotnet restore resx-check.slnx --locked-mode` | lock files match |
| `dotnet build resx-check.slnx -c Release --no-restore` | 0 warnings, 0 errors |
| `dotnet test --solution resx-check.slnx -c Release --no-build` | 140 passed, 0 failed, 0 skipped |
| `scripts/build-release.sh v9.9.9` | refused: the tag does not match Version 0.1.0; exit 1 |
| `scripts/build-release.sh v0.1.0` | smoke test passes in both fresh folders; five files in `artifacts/release` |
| release zip unzipped outside the repository, `dotnet tool restore --add-source <folder with the .nupkg>`, headline run | exit 1, output identical to `resx-check-example-report-0.1.0.txt`; `dotnet run` builds and prints the receipts |
| same folder after changing the Romanian text to `Ați plătit {0:C2} către {1}.` | `No findings. Exit code 0.` |

Not run yet: the GitHub Actions workflows. The Ubuntu and macOS jobs, the Windows runner, the
`gh release create` step and the consumer example in `examples/github-actions` are untested until
the repository is pushed, and the badge shows no status before then.

## Releasing

Set `<Version>` in `Directory.Build.props` and the version in
`examples/ReceiptApp/.config/dotnet-tools.json`, regenerate the golden files, add a `## x.y.z`
section to [`CHANGELOG.md`](CHANGELOG.md) and `docs/releases/vx.y.z.md`, commit, and push the tag
`vx.y.z`. [`release.yml`](.github/workflows/release.yml) runs the tests on that revision, runs
`scripts/build-release.sh`, and publishes a GitHub release with the `.nupkg`, the example zip, the
example's JSON and text reports, and `SHA256SUMS`, using the notes file as the description.

## License

[MIT](LICENSE)
