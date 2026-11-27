using System.Text;
using ResxCheck.Cli;

// Translations are printed as they are: Romanian diacritics and Cyrillic need UTF-8 on every console.
try
{
    Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
}
catch (IOException)
{
}

try
{
    return App.Run(args, Console.Out, Console.Error, Environment.CurrentDirectory, Terminal.ColorByDefault);
}
catch (Exception ex)
{
    Console.Error.Write($"resx-check: unexpected error: {ex}\n");
    return 2;
}
