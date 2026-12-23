using UnityEngine;

namespace Ark.Diagnostics
{
    /// <summary>
    /// 動作中のゲームのコミット番号（最初のコミットからの数）を取得するクラス
    /// </summary>
    /// <remarks>
    /// エディタではgitに問い合わせ、ビルドではビルド時に埋め込まれた値を読みます。
    /// コミットしていない変更がある場合は、末尾に「+」が付きます。
    /// </remarks>
    public static class CommitNumber
    {
        /// <summary>
        /// 番号を取得できなかった時の値
        /// </summary>
        public const string Unknown = "?";

        /// <summary>
        /// ビルドに埋め込むResourcesのファイル名
        /// </summary>
        public const string ResourceName = "ArkCommitNumber";

        /// <summary>
        /// コミット番号を取得します。取得できない場合は<see cref="Unknown"/>を返します
        /// </summary>
        public static string Read()
        {
#if UNITY_EDITOR
            return ReadFromGit();
#else
            var saved = Resources.Load<TextAsset>(ResourceName);
            return saved != null ? saved.text : Unknown;
#endif
        }

#if UNITY_EDITOR
        /// <summary>
        /// gitに問い合わせてコミット番号を取得します（エディタ専用）
        /// </summary>
        public static string ReadFromGit()
        {
            var count = RunGit("rev-list --count HEAD");

            if (string.IsNullOrEmpty(count))
            {
                return Unknown;
            }

            var hasChanges = string.IsNullOrEmpty(RunGit("--no-optional-locks status --porcelain")) == false;

            return hasChanges ? count + "+" : count;
        }

        private static string RunGit(string arguments)
        {
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = System.IO.Path.GetDirectoryName(Application.dataPath),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                };

                using var process = System.Diagnostics.Process.Start(info);
                var output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();

                return process.ExitCode == 0 ? output : null;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // gitがインストールされていない
                return null;
            }
        }
#endif
    }
}
