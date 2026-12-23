using UnityEngine;
using UnityEngine.Audio;

namespace Ark.Audio
{
    /// <summary>
    /// 決まった数のAudioSourceを順番に使い回して、音を重ねて鳴らすクラス
    /// </summary>
    /// <remarks>
    /// 1つのAudioSourceで鳴らすと、鳴り終わっていない前の音の高さや位置まで変わってしまうのを防ぎます。
    /// 全て使用中の時は、一番古い音を止めて使います。
    /// </remarks>
    public sealed class VoicePool
    {
        private readonly AudioSource[] _Voices;
        private int _NextIndex;

        /// <summary>
        /// 2Dの音を鳴らすAudioSourceを、parentの子に作ります
        /// </summary>
        public VoicePool(Transform parent, int count, AudioMixerGroup output)
        {
            _Voices = new AudioSource[Mathf.Max(1, count)];

            for (var i = 0; i < _Voices.Length; i++)
            {
                var voice = new GameObject("Voice").AddComponent<AudioSource>();
                voice.transform.SetParent(parent, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.outputAudioMixerGroup = output;
                _Voices[i] = voice;
            }
        }

        /// <summary>
        /// 立体音響で鳴らすAudioSourceを、parentの子に作ります。距離減衰は<see cref="SoundRolloff"/>で設定します
        /// </summary>
        public VoicePool(Transform parent, int count, AudioMixerGroup output, float near, float far)
            : this(parent, count, output)
        {
            foreach (var voice in _Voices)
            {
                SoundRolloff.Apply(voice, near, far);
            }
        }

        /// <summary>
        /// clipsから1つ選び、positionで鳴らします。鳴らす音が無い場合はnullを返します
        /// </summary>
        /// <param name="clips">鳴らす音のまとまり</param>
        /// <param name="position">鳴らす位置（ワールド座標）</param>
        /// <param name="loudness">clipsの音量に掛ける倍率</param>
        /// <param name="pitchVariation">音の高さのばらつき（0.05で上下5%）</param>
        public AudioSource Play(ClipSet clips, Vector3 position, float loudness = 1f, float pitchVariation = 0f)
        {
            var clip = clips?.Pick();

            if (clip == null)
            {
                return null;
            }

            var voice = _Voices[_NextIndex];
            _NextIndex = (_NextIndex + 1) % _Voices.Length;

            voice.transform.position = position;
            voice.clip = clip;
            voice.volume = clips.volume * loudness;
            voice.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            voice.Play();

            return voice;
        }
    }
}
