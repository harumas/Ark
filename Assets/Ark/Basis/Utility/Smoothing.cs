using UnityEngine;

namespace Ark
{
    /// <summary>
    /// フレームレートに左右されずに、値を目標へなめらかに近づけるクラス
    /// </summary>
    /// <remarks>
    /// Lerp(現在値, 目標値, 速さ * deltaTime) はフレームレートによって近づき方が変わります。
    /// ここでは指数関数を使い、同じ時間が経てば同じ所まで近づくようにします。
    /// </remarks>
    public static class Smoothing
    {
        /// <summary>
        /// この時間で目標へ近づく割合（0〜1）を返します。QuaternionやColorなど、各型のLerpに渡して使います
        /// </summary>
        /// <param name="speed">近づく速さ（1/秒）。残りの差は 1/speed 秒ごとに約37%になります</param>
        /// <param name="deltaTime">経過時間（秒）</param>
        public static float Factor(float speed, float deltaTime)
        {
            return 1f - Mathf.Exp(-speed * deltaTime);
        }

        public static float Approach(float current, float target, float speed, float deltaTime)
        {
            return Mathf.Lerp(current, target, Factor(speed, deltaTime));
        }

        public static Vector2 Approach(Vector2 current, Vector2 target, float speed, float deltaTime)
        {
            return Vector2.Lerp(current, target, Factor(speed, deltaTime));
        }

        public static Vector3 Approach(Vector3 current, Vector3 target, float speed, float deltaTime)
        {
            return Vector3.Lerp(current, target, Factor(speed, deltaTime));
        }
    }
}
