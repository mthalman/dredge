using System.Globalization;

namespace Valleysoft.Dredge;

internal static class CompareSizeFormatter
{
    internal static string FormatBytes(long? value)
    {
        if (value is null)
        {
            return "unavailable";
        }
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB", "PiB"];
        double amount = value.Value;
        int unit = 0;
        while (Math.Abs(amount) >= 1024 && unit < units.Length - 1)
        {
            amount /= 1024;
            unit++;
        }
        return $"{amount.ToString("0.#", CultureInfo.InvariantCulture)} {units[unit]}";
    }

    internal static string FormatDelta(long? value) =>
        value is null ? "unavailable" : value > 0 ? $"+{FormatBytes(value)}" : FormatBytes(value);
}
