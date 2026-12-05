#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Ark.Input
{
    /// <summary>
    /// Windowsのビルドで、カーソルをロックしている間だけ<see cref="LegacyMouseBlocker"/>で従来型のマウスメッセージを止めるクラス
    /// </summary>
    /// <remarks>
    /// <para>
    /// 起動時に自動で有効になり、PlayerLoopのPreUpdateで毎フレーム状態を反映します。シーンに置く物はありません。
    /// </para>
    /// <para>
    /// 効果を比べる時は、起動引数に <c>-noMouseThrottle</c> を付けると無効のまま起動します。
    /// 実行中は<see cref="Enabled"/>で切り替えられます。
    /// </para>
    /// </remarks>
    public static class PlayerMouseThrottle
    {
        private const string _DisableArgument = "-noMouseThrottle";

        /// <summary>
        /// 有効か。falseにすると、止めていたメッセージをすぐに元に戻す
        /// </summary>
        public static bool Enabled
        {
            get => _Enabled;
            set
            {
                _Enabled = value;

                if (value)
                {
                    LegacyMouseBlocker.Enable();
                }
                else
                {
                    LegacyMouseBlocker.Disable();
                }
            }
        }

        private static bool _Enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            InsertIntoPlayerLoop();
            Application.focusChanged += OnFocusChanged;
            Application.quitting += LegacyMouseBlocker.Disable;

            Enabled = Array.IndexOf(Environment.GetCommandLineArgs(), _DisableArgument) < 0;
        }

        private static void InsertIntoPlayerLoop()
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var systems = root.subSystemList;

            for (var i = 0; i < systems.Length; i++)
            {
                if (systems[i].type != typeof(PreUpdate))
                {
                    continue;
                }

                var children = systems[i].subSystemList ?? Array.Empty<PlayerLoopSystem>();
                var inserted = new PlayerLoopSystem[children.Length + 1];
                children.CopyTo(inserted, 0);
                inserted[children.Length] = new PlayerLoopSystem
                {
                    type = typeof(PlayerMouseThrottle),
                    updateDelegate = Tick,
                };

                systems[i].subSystemList = inserted;
                PlayerLoop.SetPlayerLoop(root);
                return;
            }

            Debug.LogWarning("PlayerMouseThrottle: PlayerLoopにPreUpdateが見つからないため、無効のままにします");
        }

        private static void Tick()
        {
            if (_Enabled == false)
            {
                return;
            }

            // ウィンドウが分からない時はカーソルを閉じ込められないので、止めない
            var window = GetActiveWindow();
            var shouldMute = window != IntPtr.Zero && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
            LegacyMouseBlocker.Tick(shouldMute, window);
        }

        // 背景に回るとPlayerLoopが止まる事があるので、番人を待たずにすぐ戻す
        private static void OnFocusChanged(bool focused)
        {
            if (focused == false)
            {
                LegacyMouseBlocker.Release();
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();
    }
}
#endif
