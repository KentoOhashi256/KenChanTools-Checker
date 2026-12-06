using System;
using System.IO;
using UnityEngine;

namespace KenChanTools.Checker
{
    /// <summary>「いつ回すか」の設定を、ProjectSettings の下の JSON に読み書きする（プロジェクトにコミットされる）。</summary>
    static class SettingsStore
    {
        public const string RelativePath = ProjectPaths.SettingsDir + "/Settings.json";

        public static ScheduleSettings Load() => LoadFrom(ProjectPaths.Abs(RelativePath));

        public static ScheduleSettings LoadFrom(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var s = JsonUtility.FromJson<ScheduleSettings>(File.ReadAllText(path));
                    if (s != null && s.rows != null) return s;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KenChanTools Checker] 設定のファイルを読めませんでした。最初の設定で回します: " + e.Message);
            }
            return ScheduleSettings.CreateDefault();
        }

        public static void Save(ScheduleSettings settings)
        {
            var path = ProjectPaths.Abs(RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(settings, true) + "\n");
        }
    }
}
