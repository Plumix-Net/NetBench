namespace NetBench.Desktop.Services;

/// <summary>Модальный вопрос поверх главного окна.</summary>
public interface IConfirmationDialog
{
    /// <returns><c>true</c>, если пользователь нажал кнопку подтверждения; без окна — <c>false</c>.</returns>
    Task<bool> ConfirmAsync(string title, string message, string confirm, string cancel);

    /// <summary>
    /// Вопрос перед потерей данных. Там, где окна нет и спросить негде (браузер), — основной
    /// ответ: иначе из редактора или с прогона было бы не уйти.
    /// </summary>
    Task<DialogChoice> AskAsync(DialogQuestion question);
}

/// <param name="Alternative">Третий вариант между основным ответом и отменой, если он есть.</param>
/// <param name="IsDestructive">Основной ответ теряет данные: кнопка красная, Enter — отмена.</param>
public sealed record DialogQuestion(
    string Title,
    string Message,
    string Primary,
    string Cancel,
    string? Alternative = null,
    bool IsDestructive = false);

/// <summary>Отмена — значение по умолчанию: им же отвечает диалог, закрытый крестиком.</summary>
public enum DialogChoice
{
    Cancel,
    Primary,
    Alternative,
}
