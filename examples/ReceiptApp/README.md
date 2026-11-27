# ReceiptApp

A console app that prints one payment receipt line in English, Romanian and Russian from
`Resources/Strings*.resx`. The Romanian translation of `Receipt` lost its `{0}`, so the Romanian
line has no amount and no error:

```
$ dotnet run
en-US  Receipt: Paid $42.50 to Corner Bakery.
ro-RO  Chitanță: Ați plătit către Corner Bakery.
ru-RU  Чек: Получатель Corner Bakery: оплачено 42,50 ₽.
```

`Resources/resx-check.json` declares `Receipt` as a composite format string. `TemplateHint`
contains `{name}` as plain text and is not declared, so it is only checked for presence.

## Run the check

`.config/dotnet-tools.json` pins resx-check 0.1.0. Restore it from the folder that holds
`resx-check.0.1.0.nupkg` (in a clone of the repository, `dotnet pack src/ResxCheck -c Release -o artifacts/package`
creates `../../artifacts/package`; from the release, download the .nupkg next to this folder):

```
dotnet tool restore --add-source <folder with the .nupkg>
dotnet resx-check Resources/ --base Strings.resx --cultures ro,ru
```

Expected: one `missing-index` finding for `Receipt` in `Strings.ro.resx`, a pass for `ru`, exit
code 1. The same run as JSON is `resx-check-example-report-0.1.0.json` in the release.

To see a clean run, put `{0:C2}` back into `Resources/Strings.ro.resx`, for example
`Ați plătit {0:C2} către {1}.`, and run the check again: exit code 0.
