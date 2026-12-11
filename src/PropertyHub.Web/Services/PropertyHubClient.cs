using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using PropertyHub.Contracts;

namespace PropertyHub.Web.Services;

public sealed class PropertyHubClient(IHttpClientFactory clients)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Query(PropertyFilters filter)
    {
        var query = new QueryBuilder
        {
            { "page", filter.Page.ToString(CultureInfo.InvariantCulture) },
            { "pageSize", filter.PageSize.ToString(CultureInfo.InvariantCulture) }
        };
        if (!string.IsNullOrWhiteSpace(filter.Location))
            query.Add("location", filter.Location);
        if (filter.Section is { } section)
            query.Add("section", section.ToString());
        if (filter.Type is { } type)
            query.Add("type", type.ToString());
        if (filter.Status is { } status)
            query.Add("status", status.ToString());
        if (filter.MinPrice is { } min)
            query.Add("minPrice", min.ToString(CultureInfo.InvariantCulture));
        if (filter.MaxPrice is { } max)
            query.Add("maxPrice", max.ToString(CultureInfo.InvariantCulture));

        return query.ToQueryString().ToString();
    }

    public Task<T> GetAsync<T>(string path, CancellationToken ct, string? token = null) =>
        ReadAsync<T>(HttpMethod.Get, path, null, ct, token);

    public async Task<T> ReadAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct, string? token = null)
    {
        using var response = await SendAsync(method, path, body, ct, token);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct)
            ?? throw new ApiException(HttpStatusCode.BadGateway, ["The property service returned an empty response."]);
    }

    public async Task WriteAsync(HttpMethod method, string path, object? body, CancellationToken ct, string? token = null)
    {
        using var response = await SendAsync(method, path, body, ct, token);
    }

    public async Task<(byte[] Content, string ContentType)> GetPhotoAsync(Guid id, Guid photoId, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Get, $"api/properties/{id}/photos/{photoId}", null, ct);
        return (await response.Content.ReadAsByteArrayAsync(ct),
            response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream");
    }

    public async Task CopyVideoAsync(Guid id, HttpContext context, CancellationToken ct)
    {
        using var client = clients.CreateClient("PropertyHub");
        using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method), $"api/properties/{id}/video");

        if (RangeHeaderValue.TryParse(context.Request.Headers.Range, out var range))
            request.Headers.Range = range;

        using var upstream = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!upstream.IsSuccessStatusCode && upstream.StatusCode != HttpStatusCode.RequestedRangeNotSatisfiable)
            throw new ApiException(upstream.StatusCode, []);

        var response = context.Response;
        response.StatusCode = (int)upstream.StatusCode;
        response.ContentType = upstream.Content.Headers.ContentType?.ToString();
        response.ContentLength = upstream.Content.Headers.ContentLength;
        response.Headers.ContentRange = upstream.Content.Headers.ContentRange?.ToString();
        response.Headers.AcceptRanges = string.Join(", ", upstream.Headers.AcceptRanges);
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        if (!HttpMethods.IsHead(context.Request.Method))
            await upstream.Content.CopyToAsync(response.Body, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct, string? token = null)
    {
        using var client = clients.CreateClient("PropertyHub");
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            string[] errors = [];
            if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
            {
                var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions, ct);
                errors = problem?.Errors.Values.SelectMany(values => values).Distinct().ToArray() ?? [];
                if (errors.Length == 0 && problem?.Title is { } title)
                    errors = [title];
            }

            throw new ApiException(response.StatusCode, errors);
        }
    }
}

public sealed class ApiException(HttpStatusCode status, string[] errors) : Exception($"Property API returned {(int)status}.")
{
    public HttpStatusCode Status { get; } = status;
    public string[] Errors { get; } = errors;
    public bool IsFormError => Status is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.TooManyRequests;
}
