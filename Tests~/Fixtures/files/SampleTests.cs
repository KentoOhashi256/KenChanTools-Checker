using NUnit.Framework;
public class SampleTests
{
    [Test] public void Passes() { Assert.AreEqual(2, 1 + 1); }
    [Test] public void Fails() { Assert.AreEqual(1, 2, "わざと落とす"); }
}
