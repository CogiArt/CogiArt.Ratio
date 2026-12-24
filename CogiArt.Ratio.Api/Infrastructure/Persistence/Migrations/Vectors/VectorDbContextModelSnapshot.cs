// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations.Vectors;

/// <summary>
/// The model of the vector context: it has no entities.
/// </summary>
[DbContext(typeof(VectorDbContext))]
public sealed class VectorDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => modelBuilder.HasAnnotation("ProductVersion", "10.0.15");
}
