using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Planning;

namespace ConverterV2.Host.ViewModels;

public sealed class ConvertSettingGroupViewModel
{
    public ConvertSettingGroupViewModel(
        string title,
        IReadOnlyList<ConvertSettingFieldViewModel> fields)
    {
        Title = title;
        Fields = fields;
    }

    public string Title { get; }

    public IReadOnlyList<ConvertSettingFieldViewModel> Fields { get; }

    public bool IsExpanded { get; set; } = true;
}

public sealed partial class ConvertSettingFieldViewModel : ObservableObject
{
    private readonly ConvertSettingDefinition _definition;
    private readonly Action<ConvertSettingFieldViewModel> _changed;
    private bool _loading;

    internal ConvertSettingFieldViewModel(
        ConvertSettingDefinition definition,
        Action<ConvertSettingFieldViewModel> changed)
    {
        _definition = definition;
        _changed = changed;
    }

    public string Key => _definition.Key;

    internal string Group => _definition.Group;

    public string Label => _definition.Label;

    public string HelpText => _definition.HelpText;

    public IReadOnlyList<ConvertSettingOption> Options =>
        _definition.Options;

    public bool IsChoice =>
        _definition.Kind == ConvertSettingKind.Choice;

    public bool IsBoolean =>
        _definition.Kind == ConvertSettingKind.Boolean;

    public bool IsTextual =>
        !IsChoice && !IsBoolean;

    [ObservableProperty]
    private string _textValue = string.Empty;

    [ObservableProperty]
    private bool _boolValue;

    [ObservableProperty]
    private ConvertSettingOption? _selectedOption;

    partial void OnTextValueChanged(string value)
    {
        if (!_loading)
        {
            _changed(this);
        }
    }

    partial void OnBoolValueChanged(bool value)
    {
        if (!_loading)
        {
            _changed(this);
        }
    }

    partial void OnSelectedOptionChanged(
        ConvertSettingOption? value)
    {
        if (!_loading)
        {
            _changed(this);
        }
    }

    internal void Load(PlannerSettings settings)
    {
        _loading = true;
        try
        {
            var value = _definition.Read(settings);
            switch (_definition.Kind)
            {
                case ConvertSettingKind.Boolean:
                    BoolValue = value is true;
                    break;
                case ConvertSettingKind.Choice:
                    SelectedOption = Options.FirstOrDefault(
                        option => Equals(option.Value, value));
                    break;
                default:
                    TextValue = Convert.ToString(
                                       value,
                                       CultureInfo.InvariantCulture) ??
                                   string.Empty;
                    break;
            }
        }
        finally
        {
            _loading = false;
        }
    }

    internal bool TryRead(
        out object? value,
        out string error)
    {
        value = null;
        error = string.Empty;
        switch (_definition.Kind)
        {
            case ConvertSettingKind.Boolean:
                value = BoolValue;
                return true;
            case ConvertSettingKind.Choice:
                if (SelectedOption is null)
                {
                    error = "Choose one of the listed values.";
                    return false;
                }
                value = SelectedOption.Value;
                return true;
            case ConvertSettingKind.Integer:
                if (!int.TryParse(
                        TextValue,
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out var integer))
                {
                    error = "Enter a whole number.";
                    return false;
                }
                value = integer;
                return true;
            case ConvertSettingKind.Number:
                if (!double.TryParse(
                        TextValue,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var number) ||
                    !double.IsFinite(number))
                {
                    error = "Enter a finite number.";
                    return false;
                }
                value = number;
                return true;
            default:
                value = TextValue;
                return true;
        }
    }

    internal PlannerSettings Write(
        PlannerSettings settings,
        object? value)
    {
        return _definition.Write(settings, value);
    }
}

public sealed partial class ConvertSettingsViewModel : ObservableObject
{
    private readonly List<ConvertSettingFieldViewModel> _fields;
    private readonly Dictionary<string, ConvertSettingFieldViewModel>
        _fieldsByKey;
    private bool _loading;
    private PlannerSettingsProfile? _profile;
    private PlannerSettingsProfile? _defaultsProfile;

    public ConvertSettingsViewModel()
    {
        _fields = ConvertSettingsCatalog
            .CreateDefinitions()
            .Select(definition => new ConvertSettingFieldViewModel(
                definition,
                OnFieldChanged))
            .ToList();
        _fieldsByKey = _fields.ToDictionary(
            field => field.Key,
            StringComparer.Ordinal);
        Groups = new ObservableCollection<ConvertSettingGroupViewModel>(
            _fields
                .GroupBy(
                    field => field.Group,
                    StringComparer.Ordinal)
                .Select(group => new ConvertSettingGroupViewModel(
                    group.Key,
                    group.ToArray())));
        FeatureGroups = Groups
            .Where(group =>
                group.Title is "Geometry" or "Fill")
            .ToArray();
        ProcessGroups = Groups
            .Where(group =>
                group.Title is not ("Geometry" or "Fill"))
            .ToArray();
    }

    public ObservableCollection<ConvertSettingGroupViewModel> Groups { get; }

    public IReadOnlyList<ConvertSettingGroupViewModel> FeatureGroups { get; }

    public IReadOnlyList<ConvertSettingGroupViewModel> ProcessGroups { get; }

    public PlannerSettingsProfile? CurrentProfile => _profile;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    public bool HasValidationMessage =>
        !string.IsNullOrWhiteSpace(ValidationMessage);

    public int FieldCount => _fields.Count;

    public event Action<PlannerSettingsProfile>? ProfileChanged;

    partial void OnValidationMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasValidationMessage));
    }

    public ConvertSettingFieldViewModel Field(string key)
    {
        return _fieldsByKey[key];
    }

    public void LoadProfile(PlannerSettingsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _defaultsProfile ??= profile;
        _profile = profile;
        _loading = true;
        try
        {
            foreach (var field in _fields)
            {
                field.Load(profile.Settings);
            }
        }
        finally
        {
            _loading = false;
        }
        ValidationMessage = string.Empty;
    }

    public void ReplaceProfile(PlannerSettingsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
    }

    public bool TryGetProfile(
        out PlannerSettingsProfile? profile,
        out string error)
    {
        profile = null;
        if (_profile is null)
        {
            error = "The production planner profile is unavailable.";
            return false;
        }
        if (!TryApplyAllFields(
                out var editedProfile,
                out error) ||
            editedProfile is null)
        {
            ValidationMessage = error;
            return false;
        }
        _profile = editedProfile;
        ValidationMessage = string.Empty;
        profile = editedProfile;
        error = string.Empty;
        return true;
    }

    public bool MoveArtworkBy(
        double deltaXmm,
        double deltaYmm)
    {
        if (!double.IsFinite(deltaXmm) ||
            !double.IsFinite(deltaYmm) ||
            !TryGetProfile(
                out var current,
                out var error) ||
            current is null)
        {
            return false;
        }
        var offsetX =
            current.Settings.Artwork.OffsetXmm +
            deltaXmm;
        var offsetY =
            current.Settings.Artwork.OffsetYmm +
            deltaYmm;
        var updated = current with
        {
            Settings = current.Settings with
            {
                Artwork = current.Settings.Artwork with
                {
                    OffsetXmm = offsetX,
                    OffsetYmm = offsetY
                }
            }
        };
        try
        {
            PlannerSettingsProfiles.Validate(updated);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidDataException)
        {
            ValidationMessage = exception.Message;
            return false;
        }
        _profile = updated;
        _loading = true;
        try
        {
            Field("artwork_offset_x_mm").TextValue =
                offsetX.ToString(
                    "0.######",
                    CultureInfo.InvariantCulture);
            Field("artwork_offset_y_mm").TextValue =
                offsetY.ToString(
                    "0.######",
                    CultureInfo.InvariantCulture);
        }
        finally
        {
            _loading = false;
        }
        ValidationMessage = string.Empty;
        ProfileChanged?.Invoke(updated);
        return true;
    }

    [RelayCommand]
    private void Reset()
    {
        if (_defaultsProfile is null)
        {
            return;
        }
        var reset = _defaultsProfile;
        LoadProfile(reset);
        ProfileChanged?.Invoke(reset);
    }

    private void OnFieldChanged(
        ConvertSettingFieldViewModel field)
    {
        if (_loading || _profile is null)
        {
            return;
        }
        if (!TryApplyAllFields(
                out var updated,
                out var error) ||
            updated is null)
        {
            ValidationMessage = error;
            return;
        }
        _profile = updated;
        ValidationMessage = string.Empty;
        ProfileChanged?.Invoke(updated);
    }

    private bool TryApplyAllFields(
        out PlannerSettingsProfile? profile,
        out string error)
    {
        profile = null;
        if (_profile is null)
        {
            error = "The production planner profile is unavailable.";
            return false;
        }
        var settings = _profile.Settings;
        foreach (var field in _fields)
        {
            if (!field.TryRead(out var value, out var readError))
            {
                error = $"{field.Label}: {readError}";
                return false;
            }
            try
            {
                settings = field.Write(settings, value);
                PlannerSettingsProfiles.Validate(
                    _profile with { Settings = settings });
            }
            catch (Exception exception) when (
                exception is ArgumentException or
                    InvalidDataException or
                    OverflowException)
            {
                error = $"{field.Label}: {exception.Message}";
                return false;
            }
        }
        profile = _profile with { Settings = settings };
        error = string.Empty;
        return true;
    }
}
