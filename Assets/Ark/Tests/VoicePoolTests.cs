using Ark.Audio;
using NUnit.Framework;
using UnityEngine;

namespace Ark.Tests
{
    public sealed class VoicePoolTests
    {
        private GameObject _Owner;
        private ClipSet _Clips;

        [SetUp]
        public void SetUp()
        {
            _Owner = new GameObject("Owner");
            _Clips = new ClipSet
            {
                clips = new[] { AudioClip.Create("A", 4410, 1, 44100, false), AudioClip.Create("B", 4410, 1, 44100, false) },
                volume = 0.5f,
            };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_Owner);

            foreach (var clip in _Clips.clips)
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void 同じ音を続けて選ばない()
        {
            var last = _Clips.Pick();

            for (var i = 0; i < 30; i++)
            {
                var clip = _Clips.Pick();
                Assert.That(clip, Is.Not.SameAs(last));
                last = clip;
            }
        }

        [Test]
        public void 順番に使い回す()
        {
            var pool = new VoicePool(_Owner.transform, 2, null, 2f, 40f);
            var first = pool.Play(_Clips, Vector3.one, 0.5f);
            var second = pool.Play(_Clips, Vector3.zero);
            var third = pool.Play(_Clips, Vector3.up);

            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(third, Is.SameAs(first));
            Assert.That(third.transform.position, Is.EqualTo(Vector3.up));
            Assert.That(third.volume, Is.EqualTo(0.5f));
            Assert.That(third.spatialBlend, Is.EqualTo(1f));
        }

        [Test]
        public void 音が無ければ鳴らさない()
        {
            var pool = new VoicePool(_Owner.transform, 2, null);

            Assert.That(pool.Play(new ClipSet(), Vector3.zero), Is.Null);
            Assert.That(pool.Play(null, Vector3.zero), Is.Null);
        }
    }
}
