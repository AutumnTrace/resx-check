using System.Globalization;
using System.Resources;
using System.Text;

// Prints one payment receipt line per culture, the way the app shows it to a customer.
// Strings.ro.resx dropped {0}: the Romanian line formats without an error and has no amount.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

var strings = new ResourceManager("ReceiptApp.Resources.Strings", typeof(Program).Assembly);
var cultures = args.Length > 0 ? args : ["en-US", "ro-RO", "ru-RU"];
const decimal amount = 42.50m;
const string merchant = "Corner Bakery";

foreach (var name in cultures)
{
    var culture = CultureInfo.GetCultureInfo(name);
    var title = strings.GetString("Title", culture);
    var receipt = string.Format(culture, strings.GetString("Receipt", culture)!, amount, merchant);
    Console.WriteLine($"{name,-6} {title}: {receipt}");
}
