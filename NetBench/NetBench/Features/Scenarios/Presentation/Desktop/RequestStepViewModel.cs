using System.ComponentModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetBench.Features.Report.Data;
using NetBench.Features.Scenarios.Domain;
using NetBench.Localization;

namespace NetBench.Features.Scenarios.Presentation.Desktop;

/// <summary>Строка «имя — значение» в заголовках шага.</summary>
public sealed partial class RequestHeaderViewModel : ObservableObject
{
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _value = string.Empty;

    /// <summary>Почему такой заголовок не отправить; <c>null</c> — всё в порядке.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    public bool HasError => Error is not null;

    /// <summary>Строку добавили, но ещё не заполнили — в запрос она не идёт.</summary>
    public bool IsBlank => string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Value);
}

/// <summary>Шаг сценария в черновике: метод, путь, заголовки и тело.</summary>
public sealed partial class RequestStepViewModel : ObservableObject
{
    [ObservableProperty] private string _method;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PathLabel))]
    private string _path;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BodySizeText))]
    [NotifyPropertyChangedFor(nameof(HasBody))]
    private string _body;

    /// <summary>Номер в сценарии, с единицы.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private int _number = 1;

    /// <summary>Адрес, на который шаг уйдёт на самом деле.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullAddressText))]
    private string _fullAddress = string.Empty;

    public ObservableCollection<RequestHeaderViewModel> Headers { get; } = [];

    /// <summary>Поменялось то, что уходит в запрос.</summary>
    public event Action? ContentChanged;

    public RequestStepViewModel(RequestStep step)
    {
        _method = step.Method;
        _path = step.Path ?? string.Empty;
        _body = step.Body ?? string.Empty;
        foreach (var (name, value) in step.Headers)
            Attach(new RequestHeaderViewModel { Name = name, Value = value });

        Headers.CollectionChanged += (_, _) => OnHeadersChanged();
        ValidateHeaders();
    }

    public bool HasBody => Body.Length > 0;
    public bool HasHeaderError => Headers.Any(h => h.HasError);
    public bool TargetsRoot => Path.Trim() is "" or "/";

    public string PathLabel => TargetsRoot ? "/" : Path;
    public string Title => Strings.Instance.Root.Bench.StepTitle(Number.ToString());
    public string FullAddressText => Strings.Instance.Root.Bench.FullAddress(FullAddress);
    public string BodySizeText => HasBody ? ErrorText.Bytes(Encoding.UTF8.GetByteCount(Body)) : string.Empty;

    /// <summary>«тело, 2 заголовка» — под путём в списке шагов.</summary>
    public string Summary
    {
        get
        {
            var strings = Strings.Instance.Root.Bench;
            var headers = Headers.Count(h => !h.IsBlank);
            var body = HasBody ? strings.WithBody : strings.NoBody;
            return headers == 0 ? body : $"{body}, {strings.HeaderCount(headers)}";
        }
    }

    /// <summary>Шаг для модели; пустые строки заголовков отбрасываются.</summary>
    public RequestStep ToModel()
    {
        var step = new RequestStep { Method = Method, Path = Path.Trim(), Body = HasBody ? Body : null };
        foreach (var header in Headers)
        {
            if (!header.IsBlank)
                step.Headers[header.Name.Trim()] = header.Value.Trim();
        }

        return step;
    }

    [RelayCommand]
    private void AddHeader()
    {
        var header = new RequestHeaderViewModel();
        Attach(header);
    }

    [RelayCommand]
    private void RemoveHeader(RequestHeaderViewModel header)
    {
        header.PropertyChanged -= OnHeaderPropertyChanged;
        Headers.Remove(header);
    }

    private void Attach(RequestHeaderViewModel header)
    {
        header.PropertyChanged += OnHeaderPropertyChanged;
        Headers.Add(header);
    }

    private void OnHeaderPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RequestHeaderViewModel.Name) or nameof(RequestHeaderViewModel.Value))
            OnHeadersChanged();
    }

    private void OnHeadersChanged()
    {
        ValidateHeaders();
        OnPropertyChanged(nameof(HasHeaderError));
        OnPropertyChanged(nameof(Summary));
        ContentChanged?.Invoke();
    }

    // Имена заголовков регистра не различают: «accept» и «Accept» — один и тот же.
    private void ValidateHeaders()
    {
        var strings = Strings.Instance.Root.Bench;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in Headers)
        {
            var name = header.Name.Trim();
            header.Error = header.IsBlank ? null
                : !HttpHeaderName.IsValid(name) ? strings.HeaderInvalid
                : !seen.Add(name) ? strings.HeaderDuplicate
                : null;
        }
    }

    partial void OnMethodChanged(string value) => ContentChanged?.Invoke();

    partial void OnPathChanged(string value) => ContentChanged?.Invoke();

    partial void OnBodyChanged(string value)
    {
        OnPropertyChanged(nameof(Summary));
        ContentChanged?.Invoke();
    }
}
