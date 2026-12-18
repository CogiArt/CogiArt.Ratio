// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// One tool call of a model round: its result for the model, or the id of the library's waiting call until the owner decided.
/// </summary>
/// <param name="FunctionName">The name the model called</param>
/// <param name="PendingId">The waiting call, or null when the call ended at once</param>
public sealed class RoundSlot(string functionName, Guid? pendingId, JsonObject? result)
{
    public string FunctionName { get; } = functionName;

    public Guid? PendingId { get; } = pendingId;

    public JsonObject? Result { get; set; } = result;
}
