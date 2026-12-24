// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations.Vectors;

/// <summary>
/// The table of the memory vectors, written as SQL because the main context owns <c>memory_items</c>. A trigger takes the vector
/// away when an item stops being active or its text changes. The trigger function asks first whether the table is there, so writing
/// a memory never fails for a database whose vector table is gone (restore without vectors, extension removed).
/// </summary>
[DbContext(typeof(VectorDbContext))]
[Migration("20261224200000_MemoryEmbeddings")]
public sealed class MemoryEmbeddings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE TABLE memory_embeddings (
                item_id uuid PRIMARY KEY REFERENCES memory_items (id) ON DELETE CASCADE,
                model_id text NOT NULL,
                text_hash text NOT NULL,
                embedding vector(384) NOT NULL,
                created_utc timestamp with time zone NOT NULL
            );
            """);
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE FUNCTION memory_embeddings_drop_stale() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF to_regclass('memory_embeddings') IS NOT NULL THEN
                    DELETE FROM memory_embeddings WHERE item_id = NEW.id;
                END IF;
                RETURN NEW;
            END
            $$;
            """);
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE TRIGGER memory_items_drop_stale_embedding
                AFTER UPDATE OF status, text, origin_quote ON memory_items
                FOR EACH ROW
                WHEN (NEW.status <> 'Active' OR NEW.text <> OLD.text OR NEW.origin_quote <> OLD.origin_quote)
                EXECUTE FUNCTION memory_embeddings_drop_stale();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS memory_items_drop_stale_embedding ON memory_items;");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS memory_embeddings_drop_stale();");
        migrationBuilder.Sql("DROP TABLE IF EXISTS memory_embeddings;");
    }
}
