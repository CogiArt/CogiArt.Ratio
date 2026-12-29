// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>The stored conversations.</summary>
public interface IConversationArchive
{
    /// <summary>Stores the run as it is now, unless it was deleted meanwhile. A failure is logged and never stops the run.</summary>
    Task SaveAsync(OrchestrationRunState state);

    /// <summary>Removes a conversation of the owner, stored and held, for good.</summary>
    Task DeleteAsync(int ownerId, Guid conversationId);

    /// <summary>Deletes every stored conversation whose last message is too old, except one that works or waits.</summary>
    /// <returns>False when how long they live is not known yet; then nothing was deleted</returns>
    Task<bool> DeleteExpiredAsync(CancellationToken cancellationToken);

    /// <summary>Puts the stored conversations back into the run store after a start.</summary>
    Task LoadAsync(CancellationToken cancellationToken);
}
