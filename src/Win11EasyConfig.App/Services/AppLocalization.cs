using System.Collections;
using System.Globalization;
using System.Resources;
using Win11EasyConfig.Core.Localization;

namespace Win11EasyConfig.App.Services;

/// <summary>
/// App-layer trilingual localization wrapper backed by <c>AppStrings.*.resx</c> and synchronized
/// with <see cref="CoreLocalization"/> so switching language updates both UI and Core instantly.
/// </summary>
public static class AppLocalization
{
    private static readonly ResourceManager Resources =
        new("Win11EasyConfig.App.Resources.AppStrings", typeof(AppLocalization).Assembly);

    public static AppLanguage CurrentLanguage => CoreLocalization.CurrentLanguage;

    public static void Initialize(string? languageOverride = null) =>
        CoreLocalization.InitializeFromSystemCulture(languageOverride);

    public static void SetLanguage(AppLanguage language) =>
        CoreLocalization.SetLanguage(language);

    public static string Get(string key) => Get(key, CoreLocalization.CurrentLanguage);

    public static string Get(string key, AppLanguage language)
    {
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        try
        {
            return Resources.GetString(key, CoreLocalization.GetCulture(language)) ?? key;
        }
        catch (MissingManifestResourceException)
        {
            return key;
        }
    }

    public static string Format(string key, params object[] args) =>
        string.Format(CoreLocalization.CurrentCulture, Get(key), args);

    public static IReadOnlyDictionary<string, string> GetDirectEntries(AppLanguage language)
    {
        var culture = language == AppLanguage.SimplifiedChinese
            ? CultureInfo.InvariantCulture
            : CoreLocalization.GetCulture(language);

        var set = Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (set is null)
        {
            return map;
        }

        foreach (DictionaryEntry entry in set)
        {
            if (entry.Key is string k && entry.Value is string v)
            {
                map[k] = v;
            }
        }

        return map;
    }
}
