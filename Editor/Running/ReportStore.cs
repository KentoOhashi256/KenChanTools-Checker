using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>結果を Logs の下に書く（ふだんコミットされない）。AI 用の JSON と短い文。</summary>
    static class ReportStore
    {
        public const string JsonName = "result.json";
        public const string TextName = "result.txt";

        public static string DefaultJsonPath => ProjectPaths.Abs(ProjectPaths.ResultDir + "/" + JsonName);

        public static void Write(RunReport report, string jsonPath = null)
        {
            jsonPath = string.IsNullOrEmpty(jsonPath) ? DefaultJsonPath : jsonPath;
            Directory.CreateDirectory(Path.GetDirectoryName(jsonPath));
            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true) + "\n", utf8);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(jsonPath), TextName), report.ToText(), utf8);
        }

        public static RunReport ReadLast()
        {
            try
            {
                if (File.Exists(DefaultJsonPath)) return JsonUtility.FromJson<RunReport>(File.ReadAllText(DefaultJsonPath));
            }
            catch (Exception) { }
            return null;
        }
    }
}
