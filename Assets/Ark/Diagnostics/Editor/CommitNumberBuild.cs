using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Ark.Diagnostics.Editor
{
    /// <summary>
    /// ビルドの間だけコミット番号のファイルを置き、ビルドに埋め込むクラス
    /// </summary>
    public sealed class CommitNumberBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string _Folder = "Assets/ArkGenerated";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Write();
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            Clear();
        }

        /// <summary>
        /// コミット番号のファイルを書き出します
        /// </summary>
        public static void Write()
        {
            // 失敗したビルドの残りがあると「変更あり」と数えられるため、先に消してから読む
            Clear();

            var number = CommitNumber.ReadFromGit();

            if (number == CommitNumber.Unknown)
            {
                return;
            }

            var path = $"{_Folder}/Resources/{CommitNumber.ResourceName}.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, number);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>
        /// 書き出したファイルを消します
        /// </summary>
        public static void Clear()
        {
            if (Directory.Exists(_Folder))
            {
                AssetDatabase.DeleteAsset(_Folder);
            }
        }
    }
}
