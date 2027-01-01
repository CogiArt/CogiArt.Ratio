// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Memory;

/// <summary>
/// The field of «About me» a fact about the owner says. <see cref="Occupation"/> and <see cref="Hobby"/> are never stored: an earlier
/// version could not read them back.
/// </summary>
public enum AboutOwnerField
{
    Name,
    Gender,
    Town,
    Country,
    Occupation,
    Hobby,
}
