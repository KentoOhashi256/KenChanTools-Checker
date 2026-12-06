namespace KenChanTools.Checker
{
    /// <summary>EditMode テストの件数から、状態と一言を決める（決まったこと 12）。</summary>
    public static class EditModeVerdict
    {
        public static (CheckStatus status, string summary) Decide(bool hasTestCode, int total, int passed, int failed, int skipped)
        {
            if (total <= 0)
            {
                if (!hasTestCode) return (CheckStatus.Passed, "テストなし");
                return (CheckStatus.CouldNotRun, "テストのコードはあるのに、1件も動かなかった");
            }
            if (failed > 0) return (CheckStatus.Failed, total + "件中 " + failed + "件 落ちた");
            if (passed <= 0) return (CheckStatus.Passed, total + "件 すべて飛ばした");
            var text = passed + "件 通った";
            if (skipped > 0) text += "（" + skipped + "件 飛ばした）";
            return (CheckStatus.Passed, text);
        }
    }
}
