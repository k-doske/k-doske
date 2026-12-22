using System.Text.RegularExpressions;

namespace KDoske.Services;

public enum TipVerdict { Ok, Contacts, FullName, NeedsHelp }

/// <summary>Первая проверка совета. Она ловит не всё, поэтому есть ещё жалобы и модератор.</summary>
public static partial class TipFilter
{
    [GeneratedRegex(@"https?://|www\.|\S+@\S+|@\w{3,}|\b\w+\.(ru|kz|com|net|org|me)\b|(\+?\d[\s\-()]*){7,}", RegexOptions.IgnoreCase)]
    private static partial Regex Contacts();

    // «Иван Петров», «Петрова Анна», «Петров И.»
    [GeneratedRegex(@"\b[А-ЯЁӘҒҚҢӨҰҮҺІ][а-яёәғқңөұүһі]{1,}\s+[А-ЯЁӘҒҚҢӨҰҮҺІ]([а-яёәғқңөұүһі]{1,}|\.)")]
    private static partial Regex TwoCapitals();

    [GeneratedRegex(@"\b[А-ЯЁӘҒҚҢӨҰҮҺІ][а-яёәғқңөұүһі]{2,}(ов|ова|ев|ева|ин|ина|ский|ская|енко|ұлы|қызы|улы|кызы)(а|у|ым|ой|е)?\b")]
    private static partial Regex Surname();

    [GeneratedRegex(@"не хочу жить|хочу умереть|хочется умереть|поконч\w+ с собой|уби(ть|ю) себя|суицид|самоуби|режу себя|порезать себя", RegexOptions.IgnoreCase)]
    private static partial Regex Danger();

    public static TipVerdict Check(string text)
    {
        if (Danger().IsMatch(text)) return TipVerdict.NeedsHelp;
        if (Contacts().IsMatch(text)) return TipVerdict.Contacts;
        if (TwoCapitals().IsMatch(text) || Surname().IsMatch(text)) return TipVerdict.FullName;
        return TipVerdict.Ok;
    }
}
