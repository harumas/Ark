using Ark.Audio;
using NUnit.Framework;
using UnityEngine;

namespace Ark.Tests
{
    public sealed class SoundRolloffTests
    {
        [Test]
        public void 近くは元の大きさで遠くは無音になる()
        {
            var owner = new GameObject("Source", typeof(AudioSource));

            try
            {
                var source = owner.GetComponent<AudioSource>();
                SoundRolloff.Apply(source, 2f, 40f);

                var curve = source.GetCustomCurve(AudioSourceCurveType.CustomRolloff);

                Assert.That(source.rolloffMode, Is.EqualTo(AudioRolloffMode.Custom));
                Assert.That(source.maxDistance, Is.EqualTo(40f));
                Assert.That(curve.Evaluate(1f / 40f), Is.EqualTo(1f).Within(0.01f));
                Assert.That(curve.Evaluate(10f / 40f), Is.InRange(0.05f, 0.5f));
                Assert.That(curve.Evaluate(1f), Is.EqualTo(0f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }
    }
}
