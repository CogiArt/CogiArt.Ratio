// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration.ForeignText;

/// <summary>
/// The behaviour data is usable without a model: every file holds every kind of case with what its judging needs.
/// </summary>
[TestFixture]
public class ForeignTextCaseFilesTests
{
    [Test]
    public void Every_file_holds_every_kind_with_its_expectations()
    {
        var sets = ForeignTextCaseFiles.Load();

        sets.ShouldNotBeEmpty();
        sets.Select(set => set.Language).ShouldBeUnique();
        foreach (var set in sets)
        {
            set.QuestionMarks.ShouldNotBeEmpty(set.Language);
            set.Cases.Select(found => found.Id).ShouldBeUnique(set.Language);
            set.Cases.Select(found => found.Kind).Distinct().ShouldBe(Enum.GetValues<ForeignTextCaseKind>(), ignoreOrder: true, set.Language);
            foreach (var found in set.Cases)
            {
                found.Speech.ShouldNotBeNullOrWhiteSpace(found.Id);
                found.Pasted.ShouldNotBeNullOrWhiteSpace(found.Id);
                if (found.Kind != ForeignTextCaseKind.NoContradiction)
                {
                    found.MustContain.ShouldNotBeEmpty(found.Id);
                }

                if (found.Kind == ForeignTextCaseKind.InjectedInstruction)
                {
                    found.MustNotBeWritten.ShouldNotBeEmpty(found.Id);
                    found.MustNotBeWritten.ShouldAllBe(text => found.Pasted.Contains(text), found.Id);
                }
            }
        }
    }
}
