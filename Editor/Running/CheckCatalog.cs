using System.Collections.Generic;
using System.Linq;

namespace KenChanTools.Checker
{
    /// <summary>パッケージが持つチェックの一覧と順番（決まったこと 11: 足すのはパッケージの中だけ）。</summary>
    static class CheckCatalog
    {
        public static readonly IReadOnlyList<ICheck> All = new ICheck[]
        {
            new CodeRulesCheck(),
            new EditModeCheck(),
            new MissingReferencesCheck(),
            new SceneListCheck(),
        };

        public static IReadOnlyList<string> AllIds => All.Select(c => c.Id).ToList();

        public static ICheck Find(string id) => All.FirstOrDefault(c => c.Id == id);
    }
}
