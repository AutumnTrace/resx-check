# resx-check

Compares each `Strings.<culture>.resx` with the neutral `Strings.resx` before a .NET release.

```
dotnet new tool-manifest
dotnet tool install resx-check --version 0.1.0 --add-source <folder with the .nupkg>
dotnet resx-check Resources/ --base Strings.resx --cultures ro,ru
```

It reports missing locale files; missing, extra and duplicate keys; and, for the keys listed in
`resx-check.json`, malformed composite format strings and placeholder indices that a translation
dropped or added. Reordered and repeated placeholders are fine. `--format json` prints a stable,
versioned report. Exit codes: 0 no findings, 1 findings, 2 invalid invocation or unreadable file.

Documentation, the example app and release notes: https://github.com/AutumnTrace/resx-check
