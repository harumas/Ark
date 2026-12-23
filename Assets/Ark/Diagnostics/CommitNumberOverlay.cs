using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ark.Diagnostics
{
    /// <summary>
    /// <see cref="PerformanceOverlay"/>のすぐ下に、コミット番号とアクティブなシーンの名前を表示するクラス
    /// </summary>
    public static class CommitNumberOverlay
    {
        private const string _PanelName = "CommitNumber";
        private const int _FontSize = 22;
        private const float _Padding = 6f;
        private const float _Gap = 4f;

        // PerformanceOverlayに対する大きさ
        private const float _Scale = 0.75f;

        private static string _Number;
        private static Text _Text;

        /// <summary>
        /// コミット番号とシーン名を表示します。PerformanceOverlayが無ければ一緒に表示します
        /// </summary>
        /// <remarks>
        /// 既に表示している場合は何もしません。
        /// シーンに置いたPerformanceOverlayがシーンと一緒に破棄されると、この表示も消えます。
        /// </remarks>
        public static void Show()
        {
            if (_Text != null)
            {
                return;
            }

            _Number = CommitNumber.Read();
            CreateView(PerformanceOverlay.Show().Panel);
            Refresh();

            // ドメインリロードを無効化していても二重に登録されないようにする
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        private static void OnActiveSceneChanged(Scene previous, Scene next)
        {
            Refresh();
        }

        private static void CreateView(RectTransform above)
        {
            var position = above.anchoredPosition + Vector2.down * (above.sizeDelta.y + _Gap);

            var background = PerformanceOverlay.CreateTopLeftElement<Image>(_PanelName, above.parent, position);
            background.color = new Color(0f, 0f, 0f, 0.6f);
            background.rectTransform.localScale = Vector3.one * _Scale;

            // 専用のCanvasに分け、FPS表示の更新でこちらまで作り直されないようにする
            background.gameObject.AddComponent<Canvas>();

            _Text = PerformanceOverlay.CreateText("Text", background.transform, new Vector2(_Padding, -_Padding));
        }

        private static void Refresh()
        {
            if (_Text == null)
            {
                return;
            }

            _Text.text = $"Rev. {_Number}\nStage: {SceneManager.GetActiveScene().name}";

            var size = new Vector2(_Text.preferredWidth, _Text.preferredHeight);
            _Text.rectTransform.sizeDelta = size;
            ((RectTransform)_Text.transform.parent).sizeDelta = size + Vector2.one * (_Padding * 2f);
        }
    }
}
