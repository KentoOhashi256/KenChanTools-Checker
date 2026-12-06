using NUnit.Framework;

// 見本 hang 用: 終わらないテスト。時間切れで Unity が止まるかを確かめる。
public class HangTests
{
    [Test]
    public void NeverEnds()
    {
        System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);
    }
}
