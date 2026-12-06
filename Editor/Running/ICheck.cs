using System;

namespace KenChanTools.Checker
{
    /// <summary>
    /// チェック1つの約束（決まったこと 11）。名前と一言の説明を持ち、走らせると結果を返す。
    /// 結果は done に1回だけ渡す。重い処理は Editor を止めないよう、分けて進めてよい。
    /// </summary>
    interface ICheck
    {
        string Id { get; }
        string Name { get; }
        string Description { get; }
        void Run(CheckContext context, Action<CheckResult> done);
    }

    sealed class CheckContext
    {
        public string Trigger;
        public bool IsBatch;
        /// <summary>今どの段階か（画面の「回している…」に出す）。</summary>
        public Action<string> ReportProgress = _ => { };
    }
}
