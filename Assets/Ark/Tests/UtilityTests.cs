using System.Linq;
using NUnit.Framework;

namespace Ark.Tests
{
    public sealed class UtilityTests
    {
        [Test]
        public void フレームレートが違っても同じ所まで近づく()
        {
            var slow = 0f;
            var fast = 0f;

            for (var i = 0; i < 30; i++) slow = Smoothing.Approach(slow, 10f, 5f, 1f / 30f);
            for (var i = 0; i < 120; i++) fast = Smoothing.Approach(fast, 10f, 5f, 1f / 120f);

            Assert.That(slow, Is.EqualTo(fast).Within(0.001f));
            Assert.That(slow, Is.InRange(9.9f, 10f));
        }

        [Test]
        public void 同じシードなら同じ並びに混ざる()
        {
            var first = Enumerable.Range(0, 50).ToList();
            var second = Enumerable.Range(0, 50).ToList();
            first.Shuffle(7);
            second.Shuffle(7);

            // Forestで使っていた並べ方と同じ結果になること
            var expected = Enumerable.Range(0, 50).ToList();
            var random = new System.Random(7);
            for (var i = expected.Count - 1; i > 0; i--)
            {
                var other = random.Next(i + 1);
                (expected[i], expected[other]) = (expected[other], expected[i]);
            }

            Assert.That(first, Is.EqualTo(second));
            Assert.That(first, Is.EqualTo(expected));
            Assert.That(first, Is.Not.EqualTo(Enumerable.Range(0, 50)));
            Assert.That(first, Is.EquivalentTo(Enumerable.Range(0, 50)));
        }

        [Test]
        public void ハッシュは決まった値になる()
        {
            Assert.That(StableHash.Compute(""), Is.EqualTo(unchecked((int)0x811C9DC5)));
            Assert.That(StableHash.Compute("a"), Is.EqualTo(unchecked((int)0xE40C292C)));
        }
    }
}
