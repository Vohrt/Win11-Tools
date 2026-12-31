using Win11EasyConfig.Core.Localization;
using Win11EasyConfig.Core.Models;

namespace Win11EasyConfig.Core.Tweaks;

/// <summary>
/// Common metadata plumbing so concrete tweaks only implement probing and applying.
/// Text properties resolve dynamically through <see cref="CoreLocalization"/> when a resource key
/// is defined, enabling instant runtime language switching while keeping fallback strings intact.
/// </summary>
public abstract class TweakBase : ITweak
{
    private readonly string _defaultTitle;
    private readonly string? _defaultDescription;
    private readonly string? _defaultGroupName;
    private readonly string? _defaultUnsupportedReason;

    protected TweakBase(string id, string title, TweakCategory category)
    {
        Id = id;
        _defaultTitle = title;
        Category = category;
    }

    public string Id { get; }

    /// <summary>Optional dynamic title resolver for parameterized titles (e.g. OS display version).</summary>
    public Func<string>? TitleResolver { get; init; }

    public string Title => TitleResolver is not null
        ? TitleResolver()
        : (CoreLocalization.TryGet($"tweak.{Id}.title") ?? _defaultTitle);

    public string? Description
    {
        get => CoreLocalization.TryGet($"tweak.{Id}.desc") ?? _defaultDescription;
        init => _defaultDescription = value;
    }

    public TweakCategory Category { get; }

    public string? GroupName
    {
        get => _defaultGroupName is not null ? CoreLocalization.TranslateGroupName(_defaultGroupName) : null;
        init => _defaultGroupName = value;
    }

    public TweakRecommendation Recommendation { get; init; } = TweakRecommendation.None;

    public EffectScope Effect { get; init; } = EffectScope.Immediate;

    public bool IsReadOnly { get; init; }

    public IReadOnlyList<string> RequiresOn { get; init; } = [];

    public bool IsSupported { get; init; } = true;

    public string? UnsupportedReason
    {
        get => CoreLocalization.TryGet($"tweak.{Id}.unsupported") ?? _defaultUnsupportedReason;
        init => _defaultUnsupportedReason = value;
    }

    public abstract Task<TweakState> GetStateAsync(CancellationToken cancellationToken = default);

    public abstract Task<TweakApplyResult> ApplyAsync(bool enable, CancellationToken cancellationToken = default);
}
