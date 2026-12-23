using UnityEngine;

namespace Ark.Audio
{
    /// <summary>
    /// 立体音響の、距離による小さくなり方を設定するクラス
    /// </summary>
    /// <remarks>
    /// nearまでは元の大きさで、そこから距離に反比例して小さくなり、farで完全に消えます。
    /// UnityのLogarithmicはmaxDistanceを過ぎても小さい音が残り続けるため、独自の曲線を設定します。
    /// </remarks>
    public static class SoundRolloff
    {
        private const int _KeyCount = 16;

        /// <summary>
        /// AudioSourceを立体音響にし、距離減衰の曲線を設定します
        /// </summary>
        /// <param name="source">設定するAudioSource</param>
        /// <param name="near">元の大きさで聞こえる距離（m）</param>
        /// <param name="far">聞こえなくなる距離（m）</param>
        public static void Apply(AudioSource source, float near, float far)
        {
            near = Mathf.Max(0.1f, near);
            far = Mathf.Max(near + 0.1f, far);

            var keys = new Keyframe[_KeyCount + 1];
            keys[0] = new Keyframe(0f, 1f);

            for (var i = 0; i < _KeyCount; i++)
            {
                var distance = near * Mathf.Pow(far / near, i / (_KeyCount - 1f));
                var volume = (near / distance - near / far) / (1f - near / far);
                keys[i + 1] = new Keyframe(distance / far, volume);
            }

            // キーの間を直線でつなぐ
            for (var i = 0; i < _KeyCount; i++)
            {
                var slope = (keys[i + 1].value - keys[i].value) / (keys[i + 1].time - keys[i].time);
                keys[i].outTangent = slope;
                keys[i + 1].inTangent = slope;
            }

            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = near;
            source.maxDistance = far;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(keys));
        }
    }
}
