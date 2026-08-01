using System.Collections;
using System.Globalization;
using System.Resources;
using FuriModManager.Core;

namespace FuriModManager.Desktop;

public static class Localization
{
    /// English is the application's neutral language: every untranslated language falls back to it automatically.
    public static readonly CultureInfo English = CultureInfo.InvariantCulture;
    public static readonly CultureInfo French = new("fr");

    private static readonly ResourceManager Messages =
        new("FuriModManager.Desktop.Strings", typeof(Localization).Assembly);

    // @spec i18n::follows-system-language
    public static CultureInfo Choose(CultureInfo systemLanguage) =>
        systemLanguage.TwoLetterISOLanguageName == French.TwoLetterISOLanguageName ? French : English;

    // @spec i18n::follows-system-language
    public static void Apply(CultureInfo systemLanguage)
    {
        var language = Choose(systemLanguage);
        CultureInfo.CurrentUICulture = language;
        CultureInfo.DefaultThreadCurrentUICulture = language;
    }

    // @spec i18n::translates-every-visible-message
    public static string Text(string key) =>
        Messages.GetString(key, CultureInfo.CurrentUICulture)
        ?? throw new MissingManifestResourceException($"No text is declared for key {key}.");

    // @spec i18n::translates-every-visible-message
    public static string Format(string key, params object?[] arguments) =>
        string.Format(CultureInfo.CurrentUICulture, Text(key), arguments);

    // @spec i18n::wraps-unexpected-failures
    public static string Describe(Failure failure) => Text(failure.Reason.ToString());

    /// Keys actually translated into this language, without falling back to another one.
    // @spec i18n::translates-every-visible-message
    public static IReadOnlyList<string> Keys(CultureInfo language) =>
        Messages.GetResourceSet(language, createIfNotExists: true, tryParents: false)
            ?.Cast<DictionaryEntry>()
            .Select(entry => (string)entry.Key)
            .Order(StringComparer.Ordinal)
            .ToArray()
        ?? [];
}
