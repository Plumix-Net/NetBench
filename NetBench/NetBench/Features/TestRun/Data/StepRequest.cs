using System.Text;
using NetBench.Features.Scenarios.Domain;

namespace NetBench.Features.TestRun.Data;

/// <summary>HTTP-запрос шага: метод, заголовки и тело — ровно те, что заданы в сценарии.</summary>
internal static class StepRequest
{
    public static HttpRequestMessage Create(RequestStep step, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(step.Method), url);
        try
        {
            if (!string.IsNullOrEmpty(step.Body))
                request.Content = new StringContent(step.Body, Encoding.UTF8, "application/json");

            foreach (var (name, value) in step.Headers)
                AddHeader(request, name, value);
            return request;
        }
        catch
        {
            request.Dispose();
            throw;
        }
    }

    /// <summary>
    /// .NET делит заголовки на заголовки запроса и тела (Content-*), и чужие отвергает. Content-Type
    /// из сценария заменяет подставленный по умолчанию; без тела он уходит с пустым — раз его просили.
    /// </summary>
    private static void AddHeader(HttpRequestMessage request, string name, string value)
    {
        if (request.Headers.TryAddWithoutValidation(name, value))
            return;

        if (!HttpHeaderName.IsValid(name))
            throw new FormatException($"Invalid header name: '{name}'");

        request.Content ??= new ByteArrayContent([]);
        request.Content.Headers.Remove(name);
        if (!request.Content.Headers.TryAddWithoutValidation(name, value))
            throw new FormatException($"Invalid header: '{name}: {value}'");
    }
}
