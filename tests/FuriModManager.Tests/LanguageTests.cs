using System.Globalization;
using FuriModManager.Core;
using FuriModManager.Desktop;
using Xunit;

namespace FuriModManager.Tests;

public sealed class LanguageTests
{
    // @spec i18n::follows-system-language
    [Theory]
    [InlineData("fr")]
    [InlineData("fr-FR")]
    [InlineData("fr-CA")]
    public void A_French_system_gets_French(string systemLanguage) =>
        Assert.Equal(Localization.French, Localization.Choose(new CultureInfo(systemLanguage)));

    // @spec i18n::follows-system-language
    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("es-ES")]
    [InlineData("ja-JP")]
    public void Any_other_system_gets_English(string systemLanguage) =>
        Assert.Equal(Localization.English, Localization.Choose(new CultureInfo(systemLanguage)));

    // @spec i18n::translates-every-visible-message
    [Fact]
    public void Both_languages_translate_exactly_the_same_keys()
    {
        var english = Localization.Keys(Localization.English);

        Assert.NotEmpty(english);
        Assert.Equal(english, Localization.Keys(Localization.French));
    }

    // @spec i18n::translates-every-visible-message
    [Fact]
    public void Every_failure_reason_is_worded_in_both_languages()
    {
        foreach (var reason in Enum.GetValues<FailureReason>())
            foreach (var language in Languages)
                Assert.False(string.IsNullOrWhiteSpace(
                    Culture.In(language, () => Localization.Describe(new Failure(reason)))));
    }

    // @spec i18n::core-reports-reasons-not-sentences
    [Fact]
    public void The_same_reason_is_worded_in_the_language_of_the_player()
    {
        var failure = new Failure(FailureReason.GameIsRunning);

        Assert.Equal("Close Furi before changing mods.",
            Culture.In(Localization.English, () => Localization.Describe(failure)));
        Assert.Equal("Fermez Furi avant de modifier les mods.",
            Culture.In(Localization.French, () => Localization.Describe(failure)));
    }

    // @spec i18n::wraps-unexpected-failures
    [Fact]
    public void An_unexpected_failure_is_translated_and_keeps_its_technical_detail_out_of_sight()
    {
        var failure = Failure.From(new HttpRequestException("Connection reset by peer"));

        Assert.Equal(FailureReason.Unexpected, failure.Reason);
        Assert.Equal("Connection reset by peer", failure.Detail);
        foreach (var language in Languages)
            Assert.DoesNotContain("Connection reset", Culture.In(language, () => Localization.Describe(failure)));
    }

    private static CultureInfo[] Languages => [Localization.English, Localization.French];
}

internal static class Culture
{
    /// Text is fixed at construction time: the language must be set first, as it is at startup.
    public static T In<T>(CultureInfo language, Func<T> build)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = language;
        try
        {
            return build();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
