using System;
using UnityEngine;

namespace Ark.Audio
{
    /// <summary>
    /// 同じ用途の音をまとめ、続けて同じ音が鳴らないように選ぶクラス
    /// </summary>
    [Serializable]
    public class ClipSet
    {
        public AudioClip[] clips = Array.Empty<AudioClip>();
        [Range(0f, 1f)] public float volume = 1f;

        [NonSerialized] private int _LastIndex = -1;

        /// <summary>
        /// 直前と同じ音を避けて、ランダムに1つ選びます。音が無い場合はnullを返します
        /// </summary>
        public AudioClip Pick()
        {
            if (clips.Length == 0)
            {
                return null;
            }

            var index = UnityEngine.Random.Range(0, clips.Length);

            if (index == _LastIndex)
            {
                index = (index + 1) % clips.Length;
            }

            _LastIndex = index;

            return clips[index];
        }
    }
}
