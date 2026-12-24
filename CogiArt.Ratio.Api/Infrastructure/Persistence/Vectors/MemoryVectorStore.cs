// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using System.Globalization;
using CogiArt.Ratio.Api.Application.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;

/// <summary>
/// The vector table <c>memory_embeddings</c> in SQL (scoped, the connection of the vector context). A vector travels as text and is
/// cast in the statement. Search and save join <c>memory_items</c>, so only an active item of the asked owner is ever found, only
/// vectors of one model are compared, and a vector computed for an old text is not stored. The connection is opened for one statement and closed after it, so a long run holds none.
/// </summary>
/// <param name="db">The vector context</param>
/// <param name="clock">The time source</param>
public sealed class MemoryVectorStore(VectorDbContext db, TimeProvider clock) : IMemoryVectorStore
{
    private const string SourcesSql =
        "SELECT i.id, i.text, i.origin_quote, e.model_id, e.text_hash FROM memory_items i "
        + "LEFT JOIN memory_embeddings e ON e.item_id = i.id WHERE i.status = 'Active' ORDER BY i.created_utc, i.id";

    private const string SaveSql =
        "INSERT INTO memory_embeddings (item_id, model_id, text_hash, embedding, created_utc) "
        + "SELECT i.id, @model, @hash, CAST(@embedding AS vector), @created FROM memory_items i "
        + "WHERE i.id = @item AND i.status = 'Active' AND i.text = @text AND i.origin_quote = @quote FOR SHARE "
        + "ON CONFLICT (item_id) DO UPDATE SET model_id = excluded.model_id, text_hash = excluded.text_hash, "
        + "embedding = excluded.embedding, created_utc = excluded.created_utc";

    private const string SearchSql =
        "SELECT e.item_id, 1 - (e.embedding <=> CAST(@query AS vector)) AS similarity FROM memory_embeddings e "
        + "JOIN memory_items i ON i.id = e.item_id WHERE i.owner_id = @owner AND i.status = 'Active' AND e.model_id = @model "
        + "ORDER BY e.embedding <=> CAST(@query AS vector), e.item_id LIMIT @limit";

    public Task<IReadOnlyList<MemoryEmbeddingSource>> SourcesAsync(CancellationToken cancellationToken) =>
        ReadAsync(
            SourcesSql,
            reader => new MemoryEmbeddingSource(
                reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)),
            cancellationToken);

    public async Task SaveAsync(
        MemoryEmbeddingSource computed, string modelId, string textHash, float[] embedding, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = Command(
                SaveSql, ("item", computed.ItemId), ("model", modelId), ("hash", textHash), ("embedding", Literal(embedding)),
                ("created", clock.GetUtcNow().UtcDateTime), ("text", computed.Text), ("quote", computed.OriginQuote));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public Task<IReadOnlyList<MemoryVectorHit>> SearchAsync(
        int ownerId, string modelId, float[] query, int limit, CancellationToken cancellationToken) =>
        ReadAsync(
            SearchSql,
            reader => new MemoryVectorHit(reader.GetGuid(0), reader.GetDouble(1)),
            cancellationToken,
            ("query", Literal(query)), ("owner", ownerId), ("model", modelId), ("limit", limit));

    private static string Literal(float[] vector) =>
        "[" + string.Join(',', vector.Select(value => value.ToString("R", CultureInfo.InvariantCulture))) + "]";

    private DbCommand Command(string sql, params (string Name, object Value)[] parameters)
    {
        var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        return command;
    }

    private async Task<IReadOnlyList<T>> ReadAsync<T>(
        string sql, Func<DbDataReader, T> row, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = Command(sql, parameters);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var rows = new List<T>();
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(row(reader));
            }

            return rows;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
