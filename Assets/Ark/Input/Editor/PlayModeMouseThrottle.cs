#if UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Ark.Input.Editor
{
    /// <summary>
    /// 高レポートレートのマウスで視点を振った時に、エディタが固まるのを防ぐクラス
    /// </summary>
    /// <remarks>
    /// <para>
    /// エディタは<c>WM_POINTERUPDATE</c>の処理に1件あたり1ms前後かかる事があり、1000Hzのマウスでは処理が追いつきません。
    /// そこで、再生中にGame Viewでカーソルがロックされている間だけ、<see cref="LegacyMouseBlocker"/>で従来型のマウスメッセージを止めます。
    /// 仕組みと制限は<see cref="LegacyMouseBlocker"/>を見てください。
    /// </para>
    /// <para>
    /// 初期状態では無効で、無効の間は何も購読しません。メニューの <b>Ark > 再生中のマウス負荷を下げる</b> で有効にします。
    /// 設定はEditorPrefsに保存するため、同じPCの全てのプロジェクトで共有されます。
    /// ビルドでは代わりに<c>Ark.Input.PlayerMouseThrottle</c>が働きます。
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    internal static class PlayModeMouseThrottle
    {
        private const string _MenuPath = "Ark/再生中のマウス負荷を下げる";
        private const string _PrefKey = "Ark.PlayModeMouseThrottle";

        private static bool _Enabled;

        static PlayModeMouseThrottle()
        {
            if (EditorPrefs.GetBool(_PrefKey, false))
            {
                Enable();
            }
        }

        [MenuItem(_MenuPath)]
        private static void Toggle()
        {
            if (_Enabled)
            {
                Disable();
            }
            else
            {
                Enable();
            }

            EditorPrefs.SetBool(_PrefKey, _Enabled);
        }

        [MenuItem(_MenuPath, true)]
        private static bool ValidateToggle()
        {
            Menu.SetChecked(_MenuPath, _Enabled);
            return true;
        }

        private static void Enable()
        {
            if (_Enabled)
            {
                return;
            }

            _Enabled = true;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.pauseStateChanged += OnPauseStateChanged;
            EditorApplication.quitting += Disable;
            AssemblyReloadEvents.beforeAssemblyReload += Disable;
            LegacyMouseBlocker.Enable();
        }

        private static void Disable()
        {
            if (_Enabled == false)
            {
                return;
            }

            _Enabled = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.pauseStateChanged -= OnPauseStateChanged;
            EditorApplication.quitting -= Disable;
            AssemblyReloadEvents.beforeAssemblyReload -= Disable;
            LegacyMouseBlocker.Disable();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            LegacyMouseBlocker.Release();
        }

        private static void OnPauseStateChanged(PauseState state)
        {
            LegacyMouseBlocker.Release();
        }

        private static void Tick()
        {
            // フォーカスのあるGame Viewの中央にカーソルを閉じ込める
            LegacyMouseBlocker.Tick(ShouldMute(), GetFocus());
        }

        private static bool ShouldMute()
        {
            return EditorApplication.isPlaying
                   && EditorApplication.isPaused == false
                   && Cursor.lockState == CursorLockMode.Locked
                   && InternalEditorUtility.isApplicationActive
                   && EditorWindow.focusedWindow != null
                   && EditorWindow.focusedWindow.GetType().Name == "GameView";
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();
    }
}
#endif
