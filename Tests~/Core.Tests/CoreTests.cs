using System.Collections.Generic;
using System.Linq;
using KenChanTools.Checker;
using NUnit.Framework;

public class VerdictTests
{
    static CheckResult R(CheckStatus s) => CheckResult.Create("x", "x", s, "");

    [Test] public void AllPassed_IsZero() => Assert.AreEqual(0, Verdict.ExitCode(new[] { R(CheckStatus.Passed), R(CheckStatus.Skipped) }));
    [Test] public void AnyFailed_IsOne_EvenWithCouldNotRun() => Assert.AreEqual(1, Verdict.ExitCode(new[] { R(CheckStatus.CouldNotRun), R(CheckStatus.Failed) }));
    [Test] public void CouldNotRunOnly_IsTwo() => Assert.AreEqual(2, Verdict.ExitCode(new[] { R(CheckStatus.Passed), R(CheckStatus.CouldNotRun) }));
    [Test] public void Summary_CountsOnlyRanChecks() => Assert.AreEqual("2つとも通った", Verdict.Summary(new[] { R(CheckStatus.Passed), R(CheckStatus.Passed), R(CheckStatus.Skipped) }));
    [Test] public void Summary_Mixed() => Assert.AreEqual("3つ中 1つ落ちた・1つ動かせなかった", Verdict.Summary(new[] { R(CheckStatus.Passed), R(CheckStatus.Failed), R(CheckStatus.CouldNotRun) }));
    [Test] public void Summary_NothingRan() => Assert.AreEqual("回したチェックはありません", Verdict.Summary(new[] { R(CheckStatus.Skipped) }));

    [Test]
    public void Details_AreCappedButCounted()
    {
        var many = Enumerable.Range(0, CheckResult.MaxDetails + 7).Select(i => new CheckDetail("t" + i, "m"));
        var r = CheckResult.Create("x", "x", CheckStatus.Failed, "", many);
        Assert.AreEqual(CheckResult.MaxDetails, r.details.Count);
        Assert.AreEqual(CheckResult.MaxDetails + 7, r.detailCount);
    }

    [Test] public void StatusRoundTrips() { foreach (CheckStatus s in System.Enum.GetValues(typeof(CheckStatus))) Assert.AreEqual(s, StatusText.Parse(StatusText.ToText(s))); }
}

public class EditModeVerdictTests
{
    [Test] public void NoTestCode_NoTests_PassesAsNoTests() => Assert.AreEqual((CheckStatus.Passed, "テストなし"), EditModeVerdict.Decide(false, 0, 0, 0, 0));
    [Test] public void TestCodeButZeroRan_CouldNotRun() => Assert.AreEqual(CheckStatus.CouldNotRun, EditModeVerdict.Decide(true, 0, 0, 0, 0).status);
    [Test] public void Failures() => Assert.AreEqual((CheckStatus.Failed, "312件中 2件 落ちた"), EditModeVerdict.Decide(true, 312, 310, 2, 0));
    [Test] public void PassedWithSkips() => Assert.AreEqual((CheckStatus.Passed, "10件 通った（2件 飛ばした）"), EditModeVerdict.Decide(true, 12, 10, 0, 2));
}

public class ScheduleTests
{
    static readonly string[] Ids = { "code-rules", "editmode", "missing-references", "scene-list" };

    [Test]
    public void Default_RunsAllForPrEditorAi_AndNothingForPush()
    {
        var s = ScheduleSettings.CreateDefault();
        CollectionAssert.AreEqual(Ids, s.Resolve(Triggers.PullRequest, "feature/x", Ids));
        CollectionAssert.AreEqual(Ids, s.Resolve(Triggers.Editor, "", Ids));
        CollectionAssert.AreEqual(Ids, s.Resolve(Triggers.Ai, "main", Ids));
        CollectionAssert.IsEmpty(s.Resolve(Triggers.Push, "develop", Ids));
    }

    [Test]
    public void RowsAreUnioned_AndKeepCatalogOrder()
    {
        var s = new ScheduleSettings();
        s.rows.Add(new ScheduleRow("develop", Triggers.Push) { allChecks = false, checks = new List<string> { "scene-list" } });
        s.rows.Add(new ScheduleRow("*", Triggers.Push) { allChecks = false, checks = new List<string> { "code-rules" } });
        CollectionAssert.AreEqual(new[] { "code-rules", "scene-list" }, s.Resolve(Triggers.Push, "develop", Ids));
        CollectionAssert.AreEqual(new[] { "code-rules" }, s.Resolve(Triggers.Push, "main", Ids));
    }

    [Test] public void UnknownCheckIdsAreIgnored()
    {
        var s = new ScheduleSettings();
        s.rows.Add(new ScheduleRow("*", Triggers.Ai) { allChecks = false, checks = new List<string> { "playmode", "editmode" } });
        CollectionAssert.AreEqual(new[] { "editmode" }, s.Resolve(Triggers.Ai, "", Ids));
    }

    [TestCase("*", "anything", true)]
    [TestCase("", "anything", true)]
    [TestCase("main", "main", true)]
    [TestCase("main", "main2", false)]
    [TestCase("release/*", "release/1.0", true)]
    [TestCase("release/*", "hotfix/1.0", false)]
    [TestCase("feat.x", "featyx", false)]
    public void BranchPatterns(string pattern, string branch, bool expected) => Assert.AreEqual(expected, BranchPattern.Matches(pattern, branch));
}

public class TextParserTests
{
    [Test]
    public void ParsesUnityCompilerError()
    {
        var c = TextParsers.ParseCompilerLine(@"Assets\Scripts\Broken.cs(1,42): error CS0029: Cannot implicitly convert type 'string' to 'int'");
        Assert.AreEqual("Assets/Scripts/Broken.cs", c.Path);
        Assert.AreEqual(1, c.Line);
        Assert.AreEqual("error", c.Severity);
        Assert.AreEqual("CS0029", c.Code);
        Assert.AreEqual("Cannot implicitly convert type 'string' to 'int'", c.Message);
    }

    [Test]
    public void CollectProblems_KeepsErrorsAndKctWarnings_Deduplicated()
    {
        var lines = new[]
        {
            @"Assets\A.cs(6,19): warning KCT001: UnityEngine.Input.GetKey は使ってはいけない命令です。",
            @"Assets\A.cs(6,19): warning KCT001: UnityEngine.Input.GetKey は使ってはいけない命令です。",
            @"Assets\A.cs(7,1): warning CS0618: obsolete",
            @"Assets\B.cs(2,3): error CS1002: ; expected",
            "Compilation failed",
        };
        var p = TextParsers.CollectProblems(lines);
        Assert.AreEqual(2, p.Count);
        Assert.AreEqual("KCT001", p[0].Code);
        Assert.AreEqual("CS1002", p[1].Code);
    }

    [TestCase("  at SampleTests.Fails () [0x00001] in C:\\Proj\\Assets\\Tests\\SampleTests.cs:4 ", "Assets/Tests/SampleTests.cs", 4)]
    [TestCase("SampleTests.Fails () (at Assets/Tests/SampleTests.cs:12)", "Assets/Tests/SampleTests.cs", 12)]
    [TestCase("   at X.Y() in C:\\Proj\\Packages\\com.a\\T.cs:line 9", "Packages/com.a/T.cs", 9)]
    public void FirstProjectFrame(string trace, string path, int line)
    {
        var (p, l) = TextParsers.FirstProjectFrame("at NUnit.Framework.Assert.Fail()\n" + trace, "C:\\Proj");
        Assert.AreEqual(path, p);
        Assert.AreEqual(line, l);
    }

    [Test] public void FirstProjectFrame_NoneOutsideProject() => Assert.AreEqual(((string)null, 0), TextParsers.FirstProjectFrame("at A.B () in D:\\Other\\X.cs:3", "C:\\Proj"));
    [Test] public void FirstLine() => Assert.AreEqual("Expected: 1", TextParsers.FirstLine("\n  Expected: 1\n  But was: 2\n"));

    [Test]
    public void BannedList_ParsesNamesReasonsAndSkipsComments()
    {
        var list = BannedApiList.Parse(BannedApiList.Template.Split('\n').Concat(new[] { "UnityEngine.Input.GetKey ; 新しい Input System を使う", "Foo.Bar", "  " }));
        Assert.AreEqual(2, list.Count);
        Assert.AreEqual("UnityEngine.Input.GetKey", list[0].Key);
        Assert.AreEqual("新しい Input System を使う", list[0].Value);
        Assert.AreEqual("Foo.Bar", list[1].Key);
        Assert.AreEqual("", list[1].Value);
    }
}

public class ReportTests
{
    [Test]
    public void ToText_ShowsMarksDetailsAndRemainder()
    {
        var r = new RunReport { trigger = "ai" };
        r.results.Add(CheckResult.Create("a", "コードの規則", CheckStatus.Passed, "問題なし"));
        var many = Enumerable.Range(0, CheckResult.MaxDetails + 1).Select(i => new CheckDetail("T" + i, "m", "Assets/X.cs", i));
        r.results.Add(CheckResult.Create("b", "EditMode テスト", CheckStatus.Failed, "51件中 51件 落ちた", many));
        r.Finish(System.DateTime.UtcNow, 3.21);
        var text = r.ToText();
        StringAssert.Contains("✓ コードの規則 … 問題なし", text);
        StringAssert.Contains("✗ EditMode テスト", text);
        StringAssert.Contains("T1 (Assets/X.cs:1) … m", text);
        StringAssert.Contains("ほか 1 件", text);
        r.results.Add(CheckResult.Create("c", "参照切れ", CheckStatus.CouldNotRun, "動かせなかった（コンパイルエラー）"));
        StringAssert.Contains("! 参照切れ", r.ToText());
        Assert.AreEqual(1, r.exitCode);
        Assert.AreEqual(3.2, r.seconds);
    }
}
