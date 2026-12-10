namespace QimErp.Shared.Common.Services;

public static class EntityCodeHelper
{
    public static int ExtractSequenceNo(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return 0;

        var digits = new string(code.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        return int.TryParse(digits, out var n) ? n : 0;
    }
}
