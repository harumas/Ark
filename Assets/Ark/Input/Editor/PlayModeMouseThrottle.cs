#if UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Ark.Input.Editor
{
    /// <summary>
    /// 高レポートレートのマウスで視点を振った時に、エディタが固まるのを防ぐクラス
    /// </summary>
    /// <remarks>
    /// <para>
    /// エディタは<c>WM_POINTERUPDATE</c>の処理に1件あたり1ms前後かかる事があり、1000Hzのマウスでは処理が追いつきません。
    /// そこで、再生中にカーソルがロックされている間だけ、Windowsに従来型のマウスメッセージを作らせないようにします
    /// （RawInputの<c>RIDEV_NOLEGACY</c>）。視点操作に使う<c>WM_INPUT</c>は止めないので、マウスのレートは落ちません。
    /// </para>
    /// <para>
    /// 従来型のメッセージがないと動かなくなる以下の処理は、代わりにこのクラスが行います。
    /// <list type="bullet">
    /// <item>カーソルの固定と非表示</item>
    /// <item>ボタンの入力（Windowsから直接読んでInput Systemに渡す）</item>
    /// </list>
    /// ホイール、旧Input Manager、OnGUIのマウスイベントには対応していません。
    /// </para>
    /// <para>
    /// 初期状態では無効で、無効の間は何も購読しません。メニューの <b>Ark > 再生中のマウス負荷を下げる</b> で有効にします。
    /// 設定はEditorPrefsに保存するため、同じPCの全てのプロジェクトで共有されます。
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    internal static class PlayModeMouseThrottle
    {
        private const string _MenuPath = "Ark/再生中のマウス負荷を下げる";
        private const string _PrefKey = "Ark.PlayModeMouseThrottle";

        private const ushort _UsagePageGeneric = 1;
        private const ushort _UsageMouse = 2;
        private const uint _NoLegacy = 0x30; // RIDEV_NOLEGACY
        private const int _SwapButton = 23; // SM_SWAPBUTTON
        private const int _WatchdogMs = 1000;
        private const int _WatchdogIntervalMs = 250;

        private static readonly RawInputDevice[] _Devices = new RawInputDevice[64];
        private static readonly uint _DeviceSize = (uint)Marshal.SizeOf<RawInputDevice>();
        private static readonly object _Lock = new();

        private static System.Threading.Timer _Watchdog;
        private static long _LastTick;
        private static bool _Enabled;

        // 従来型のマウスメッセージを止めているか。番人のスレッドからも読み書きする
        private static volatile bool _Muted;

        // ShowCursorの表示カウンタを下げているか。カウンタはスレッドごとなので、メインスレッドからだけ触る
        private static bool _Hidden;

        // 止めている間に押されているボタン。下位から 左、右、中、戻る、進む
        private static int _Buttons;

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
            InputSystem.onBeforeUpdate += SyncButtons;
            InputSystem.onEvent += PatchButtons;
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
            InputSystem.onBeforeUpdate -= SyncButtons;
            InputSystem.onEvent -= PatchButtons;
            Release();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            Release();
        }

        private static void OnPauseStateChanged(PauseState state)
        {
            Release();
        }

        private static void Tick()
        {
            Volatile.Write(ref _LastTick, Stopwatch.GetTimestamp());

            if (ShouldMute() == false)
            {
                Release();
                return;
            }

            // ボタンを押している間に切り替えると、離した事がエディタに伝わらない。
            // Unityがフォーカス移動などで登録し直す事があるので、毎回確かめる
            if (ReadButtons() == 0)
            {
                SetMuted(true);
            }

            if (_Muted)
            {
                HoldCursor();
            }

            SetHidden(_Muted && Cursor.visible == false);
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

        private static void Release()
        {
            SetMuted(false);
            SetHidden(false);
            ApplyButtons(0);
        }

        private static void SetMuted(bool mute)
        {
            lock (_Lock)
            {
                // 自分が変えていない時は、登録に一切触らない
                if (mute == false && _Muted == false)
                {
                    return;
                }

                if (mute == false)
                {
                    // 登録の復元に失敗しても、カーソルだけは必ず自由にする
                    ClipCursor(IntPtr.Zero);
                }

                if (TryGetMouse(out var mouse) == false)
                {
                    _Muted = false;
                    return;
                }

                var current = (mouse.Flags & _NoLegacy) == _NoLegacy;

                if (current != mute)
                {
                    mouse.Flags = mute ? mouse.Flags | _NoLegacy : mouse.Flags & ~_NoLegacy;

                    if (RegisterRawInputDevices(ref mouse, 1, _DeviceSize) == false)
                    {
                        // 失敗した時は次のTickでやり直す
                        return;
                    }
                }

                _Muted = mute;

                if (mute && _Watchdog == null)
                {
                    _Watchdog = new System.Threading.Timer(Watch, null, _WatchdogMs, _WatchdogIntervalMs);
                }
                else if (mute == false)
                {
                    _Watchdog?.Dispose();
                    _Watchdog = null;
                }
            }
        }

        // ダイアログなどでupdateが止まった時、マウスが効かないままになるのを防ぐ番人
        private static void Watch(object state)
        {
            var elapsed = (Stopwatch.GetTimestamp() - Volatile.Read(ref _LastTick)) * 1000.0 / Stopwatch.Frequency;

            if (elapsed > _WatchdogMs)
            {
                SetMuted(false);
            }
        }

        private static bool TryGetMouse(out RawInputDevice mouse)
        {
            mouse = default;

            var capacity = (uint)_Devices.Length;
            var count = GetRegisteredRawInputDevices(_Devices, ref capacity, _DeviceSize);

            if (count == uint.MaxValue)
            {
                return false;
            }

            for (var i = 0; i < count; i++)
            {
                if (_Devices[i].UsagePage == _UsagePageGeneric && _Devices[i].Usage == _UsageMouse)
                {
                    mouse = _Devices[i];
                    return true;
                }
            }

            return false;
        }

        // カーソルをGame Viewの中央の1点に閉じ込める。WM_INPUTの移動量には影響しない
        private static void HoldCursor()
        {
            var view = GetFocus();

            if (view == IntPtr.Zero || GetClientRect(view, out var client) == false)
            {
                return;
            }

            var center = new Point32 { X = client.Right / 2, Y = client.Bottom / 2 };

            if (ClientToScreen(view, ref center) == false)
            {
                return;
            }

            var target = new Rect32 { Left = center.X, Top = center.Y, Right = center.X + 1, Bottom = center.Y + 1 };

            lock (_Lock)
            {
                // 番人が解除した直後に、閉じ込め直さないようにする
                if (_Muted == false)
                {
                    return;
                }

                // ウィンドウの切り替えなどでWindowsが解除する事があるので、違っていたら掛け直す
                if (GetClipCursor(out var current) == false || current.Equals(target) == false)
                {
                    ClipCursor(ref target);
                }
            }
        }

        // SetCursorで消すと、Unityが矢印に戻すたびに点滅する。表示カウンタなら形を変えられても隠れたままになる
        private static void SetHidden(bool hide)
        {
            if (_Hidden == hide)
            {
                return;
            }

            _Hidden = hide;
            ShowCursor(hide == false);
        }

        private static void SyncButtons()
        {
            if (_Muted)
            {
                ApplyButtons(ReadButtons());
            }
        }

        // マウスが動いていなくてもボタンの変化が伝わるように、変わった時はイベントを送る
        private static void ApplyButtons(int buttons)
        {
            if (_Buttons == buttons)
            {
                return;
            }

            _Buttons = buttons;
            var mouse = Mouse.current;

            if (mouse == null)
            {
                return;
            }

            using (StateEvent.From(mouse, out var eventPtr))
            {
                // 今の状態の写しなので、移動量を二重に足さないように消しておく
                mouse.delta.WriteValueIntoEvent(Vector2.zero, eventPtr);
                mouse.scroll.WriteValueIntoEvent(Vector2.zero, eventPtr);
                WriteButtons(mouse, eventPtr);
                InputSystem.QueueEvent(eventPtr);
            }
        }

        // 止めている間、Unity本体が送る移動のイベントではボタンが常に「離している」になるので、書き換える
        private static void PatchButtons(InputEventPtr eventPtr, InputDevice device)
        {
            if (_Muted && device is Mouse mouse && mouse == Mouse.current && eventPtr.IsA<StateEvent>())
            {
                WriteButtons(mouse, eventPtr);
            }
        }

        private static void WriteButtons(Mouse mouse, InputEventPtr eventPtr)
        {
            WriteButton(mouse.leftButton, 0, eventPtr);
            WriteButton(mouse.rightButton, 1, eventPtr);
            WriteButton(mouse.middleButton, 2, eventPtr);
            WriteButton(mouse.backButton, 3, eventPtr);
            WriteButton(mouse.forwardButton, 4, eventPtr);
        }

        private static void WriteButton(ButtonControl button, int bit, InputEventPtr eventPtr)
        {
            button.WriteValueIntoEvent((_Buttons & (1 << bit)) != 0 ? 1f : 0f, eventPtr);
        }

        private static int ReadButtons()
        {
            // GetAsyncKeyStateは物理的なボタンを返すので、左右を入れ替える設定なら合わせる
            var swapped = GetSystemMetrics(_SwapButton) != 0;

            return (IsDown(swapped ? 2 : 1) ? 1 : 0)
                   | (IsDown(swapped ? 1 : 2) ? 2 : 0)
                   | (IsDown(4) ? 4 : 0)
                   | (IsDown(5) ? 8 : 0)
                   | (IsDown(6) ? 16 : 0);
        }

        private static bool IsDown(int key)
        {
            return (GetAsyncKeyState(key) & 0x8000) != 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputDevice
        {
            public ushort UsagePage;
            public ushort Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect32
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public bool Equals(Rect32 other)
            {
                return Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point32
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRegisteredRawInputDevices([Out] RawInputDevice[] devices, ref uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices(ref RawInputDevice device, uint count, uint size);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr window, out Rect32 rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClientToScreen(IntPtr window, ref Point32 point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClipCursor(out Rect32 rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClipCursor(ref Rect32 rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClipCursor(IntPtr rect);

        [DllImport("user32.dll")]
        private static extern int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool show);
    }
}
#endif
