// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// Reads a small JSON body of the owner's run routes: at most <see cref="Constants.RunRoutes.MaxBodyBytes"/> bytes, else null; a body
/// that is not valid JSON for the type, or names a property twice (in any letter case, as the names are read), is null too.
/// </summary>
public static class BoundedJsonBody
{
    /// <param name="request">The request</param>
    /// <param name="serializer">The app's JSON options</param>
    /// <param name="cancellationToken">The request's abort</param>
    public static async Task<TInput?> ReadAsync<TInput>(HttpRequest request, JsonSerializerOptions serializer, CancellationToken cancellationToken)
        where TInput : class
    {
        var limit = Constants.RunRoutes.MaxBodyBytes;
        if (request.ContentLength > limit)
        {
            return null;
        }

        var buffer = new byte[limit + 1];
        var total = 0;
        int read;
        while (total <= limit && (read = await request.Body.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken)) > 0)
        {
            total += read;
        }

        if (total == 0 || total > limit)
        {
            return null;
        }

        try
        {
            using var body = JsonDocument.Parse(buffer.AsMemory(0, total));
            return NamesAPropertyTwice(body.RootElement) ? null : JsonSerializer.Deserialize<TInput>(buffer.AsSpan(0, total), serializer);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool NamesAPropertyTwice(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object
        && body.EnumerateObject().GroupBy(property => property.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1);
}
