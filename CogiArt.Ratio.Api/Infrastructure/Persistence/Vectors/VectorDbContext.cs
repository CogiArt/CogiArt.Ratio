// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;

/// <summary>
/// The second database context, only for the vector tables, with its own migrations folder and history table, so that the main
/// context never needs pgvector. It has no entities: the tables are written and read with SQL.
/// </summary>
/// <param name="options">Set up by <see cref="VectorDatabaseSetup"/></param>
public sealed class VectorDbContext(DbContextOptions<VectorDbContext> options) : DbContext(options);
