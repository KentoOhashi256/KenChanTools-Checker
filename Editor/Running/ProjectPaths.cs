using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using PackageSource = UnityEditor.PackageManager.PackageSource;

namespace KenChanTools.Checker
{
    /// <summary>プロジェクトの場所と、プロジェクトが持つ（自分で書いた）アセンブリ。</summary>
    static class ProjectPaths
    {
        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public const string SettingsDir = "ProjectSettings/KenChanToolsChecker";
        public const string ResultDir = "Logs/KenChanToolsChecker";
        public const string ExchangeDir = "Temp/KenChanToolsChecker";

        public static string Abs(string relative) => Path.Combine(Root, relative);

        /// <summary>この Checker のパッケージのフォルダ（絶対パス）。</summary>
        public static string PackageRoot
        {
            get
            {
                var info = PackageInfo.FindForAssembly(typeof(ProjectPaths).Assembly);
                return info != null ? info.resolvedPath : Abs("Packages/com.kenchantools.checker");
            }
        }

        /// <summary>
        /// プロジェクトが持つアセンブリか。Assets の下か、プロジェクトに直に置いたパッケージ（Embedded・Local）の中にあれば true。
        /// 取って来たパッケージ（git・登録所）や Unity の物は false。
        /// </summary>
        public static bool IsProjectOwned(Assembly asm)
        {
            if (asm.sourceFiles == null || asm.sourceFiles.Length == 0) return false;
            var first = TextParsers.NormalizePath(asm.sourceFiles[0]);
            if (first.StartsWith("Assets/")) return true;
            if (!first.StartsWith("Packages/")) return false;
            var info = PackageInfo.FindForAssetPath(first);
            return info != null && (info.source == PackageSource.Embedded || info.source == PackageSource.Local);
        }

        public static IEnumerable<Assembly> ProjectOwnedEditorAssemblies() =>
            CompilationPipeline.GetAssemblies(AssembliesType.Editor).Where(IsProjectOwned);

        /// <summary>
        /// プロジェクトの中に EditMode テストのコードがあるか。プロジェクトが持つ Editor 用のアセンブリに、
        /// NUnit のテストの印（[Test]・[TestCase]・[UnityTest] など）が付いた関数が1つでもあれば true。
        /// テストの仕組みを参照しているだけのアセンブリ（この Checker 自身など）は数えない。
        /// </summary>
        public static bool HasEditModeTestCode()
        {
            var names = new HashSet<string>(ProjectOwnedEditorAssemblies().Select(a => a.name));
            foreach (var loaded in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!names.Contains(loaded.GetName().Name)) continue;
                System.Type[] types;
                try { types = loaded.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in types)
                    foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly))
                        foreach (var attr in m.GetCustomAttributes(true))
                            if (IsTestMarker(attr.GetType())) return true;
            }
            return false;
        }

        static bool IsTestMarker(System.Type attrType) =>
            attrType.GetInterfaces().Any(i => i.FullName == "NUnit.Framework.Interfaces.ISimpleTestBuilder" || i.FullName == "NUnit.Framework.Interfaces.ITestBuilder");
    }
}
